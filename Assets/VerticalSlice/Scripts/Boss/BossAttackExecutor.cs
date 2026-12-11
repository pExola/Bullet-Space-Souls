using System;
using System.Collections.Generic;
using UnityEngine;
using VerticalSlice.Arena;
using VerticalSlice.Core;

namespace VerticalSlice.Boss
{
    /// <summary>
    /// Responsável exclusivamente por executar os padrões de ataque do Boss (<see cref="BossAttackPatternData"/>):
    /// atualiza o telegraph geométrico, trava a mira antes do impacto, aplica a detecção de colisão 2D,
    /// movimenta investidas respeitando os limites da arena e implementa <see cref="IParryable"/>.
    /// Não altera estados do boss diretamente — apenas notifica o <see cref="BossController"/> via eventos.
    /// </summary>
    public class BossAttackExecutor : MonoBehaviour, IParryable
    {
        [Header("Referências")]
        [Tooltip("Visualizador de indicadores geométricos de antecipação e dano.")]
        [SerializeField] private BossTelegraphVisualizer telegraphVisualizer;

        [Tooltip("Limites físicos da arena para impedir que investidas do boss atravessem paredes.")]
        [SerializeField] private ArenaBounds arenaBounds;

        [Tooltip("Raio físico aproximado do boss usado no clamp contra as paredes da arena.")]
        [SerializeField, Min(0.5f)] private float bossWallMargin = 1.4f;

        /// <summary>Padrão atualmente em execução (ou null se ocioso).</summary>
        public BossAttackPatternData ActivePattern { get; private set; }

        /// <summary>Verdadeiro durante a antecipação (Telegraph).</summary>
        public bool IsInTelegraph => _phase == ExecutionSubPhase.Telegraph;

        /// <summary>Verdadeiro durante a janela ativa de dano (Attacking).</summary>
        public bool IsInActiveAttack => _phase == ExecutionSubPhase.ActiveDamage;

        /// <summary>Verdadeiro se um padrão estiver sendo executado.</summary>
        public bool IsExecuting => _phase != ExecutionSubPhase.None;

        /// <summary>
        /// Implementação de <see cref="IParryable"/>: o ataque só aceita parry durante a janela ativa
        /// e se o <see cref="BossAttackPatternData"/> atual estiver configurado como aparável.
        /// </summary>
        public bool CanBeParried =>
            ActivePattern != null &&
            ActivePattern.isParryable &&
            _phase == ExecutionSubPhase.ActiveDamage &&
            !_wasParriedThisAttack;

        /// <summary>Disparado quando o ataque sai do Telegraph e entra na janela ativa de dano.</summary>
        public event Action<BossAttackPatternData> OnExecutionPhaseEntered;

        /// <summary>Disparado quando o padrão (incluindo todos os pulsos) termina normalmente.</summary>
        public event Action<BossAttackPatternData> OnAttackCompleted;

        /// <summary>Disparado quando o ataque atual é aparado com sucesso pelo jogador.</summary>
        public event Action<BossAttackPatternData, float> OnAttackParried;

        private enum ExecutionSubPhase
        {
            None = 0,
            Telegraph = 1,
            ActiveDamage = 2,
            BetweenPulses = 3
        }

        private ExecutionSubPhase _phase = ExecutionSubPhase.None;
        private Transform _targetPlayer;
        private float _telegraphDuration;
        private float _phaseTimer;
        private int _currentPulseIndex;
        private Vector2 _lockedDirection = Vector2.down;
        private Vector2 _lockedTargetPosition;
        private Vector2 _dashStartPosition;
        private Vector2 _dashEndPosition;
        private bool _wasParriedThisAttack;
        private bool _hitPlayerThisPulse;

        private readonly List<Collider2D> _overlapResults = new List<Collider2D>(12);

        private void Update()
        {
            if (_phase == ExecutionSubPhase.None || ActivePattern == null) return;

            switch (_phase)
            {
                case ExecutionSubPhase.Telegraph:
                    TickTelegraph();
                    break;
                case ExecutionSubPhase.ActiveDamage:
                    TickActiveDamage();
                    break;
                case ExecutionSubPhase.BetweenPulses:
                    TickBetweenPulses();
                    break;
            }
        }

        /// <summary>
        /// Inicia a execução de um padrão de ataque começando obrigatoriamente pela fase de Telegraph.
        /// </summary>
        public void BeginAttack(BossAttackPatternData pattern, Transform playerTarget, float telegraphSpeedMultiplier)
        {
            if (pattern == null) return;

            ActivePattern = pattern;
            _targetPlayer = playerTarget;
            _currentPulseIndex = 0;
            _wasParriedThisAttack = false;
            _telegraphDuration = Mathf.Max(0.25f, pattern.telegraphDuration * Mathf.Max(0.35f, telegraphSpeedMultiplier));

            StartPulseTelegraph();
        }

        /// <summary>
        /// Cancela imediatamente qualquer ataque em andamento e oculta indicadores de perigo.
        /// </summary>
        public void CancelCurrentAttack()
        {
            _phase = ExecutionSubPhase.None;
            ActivePattern = null;
            _wasParriedThisAttack = false;
            _hitPlayerThisPulse = false;
            telegraphVisualizer?.HideAll();
        }

        /// <summary>
        /// Recebe notificação do <see cref="DamageSystem"/> / <see cref="Player.PlayerParry"/>
        /// quando o jogador apara com sucesso um ataque aparável.
        /// </summary>
        public void OnParried(GameObject parrier, float suggestedStaggerDuration)
        {
            if (!CanBeParried) return;

            BossAttackPatternData parriedPattern = ActivePattern;
            _wasParriedThisAttack = true;
            _phase = ExecutionSubPhase.None;
            ActivePattern = null;
            telegraphVisualizer?.HideAll();

            float finalStagger = Mathf.Max(parriedPattern.staggerDurationOnParry, suggestedStaggerDuration);
            OnAttackParried?.Invoke(parriedPattern, finalStagger);
        }

        private void StartPulseTelegraph()
        {
            _phase = ExecutionSubPhase.Telegraph;
            _phaseTimer = 0f;
            _hitPlayerThisPulse = false;

            UpdateAimTowardsTarget();
            UpdateTelegraphVisual(progress: 0f, isActiveDamage: false);
        }

        private void TickTelegraph()
        {
            _phaseTimer += Time.deltaTime;
            float remaining = _telegraphDuration - _phaseTimer;

            // Acompanha o jogador no início do telegraph, mas trava a mira antes da execução
            // para garantir uma janela justa de leitura e esquiva.
            if (ActivePattern.trackPlayerDuringTelegraph && remaining > ActivePattern.aimLockBeforeExecution)
            {
                UpdateAimTowardsTarget();
            }

            float progress = Mathf.Clamp01(_phaseTimer / _telegraphDuration);
            UpdateTelegraphVisual(progress, isActiveDamage: false);

            if (_phaseTimer >= _telegraphDuration)
            {
                EnterActiveDamagePhase();
            }
        }

        private void EnterActiveDamagePhase()
        {
            _phase = ExecutionSubPhase.ActiveDamage;
            _phaseTimer = 0f;
            _hitPlayerThisPulse = false;

            _dashStartPosition = transform.position;
            if (ActivePattern.dashForwardDistance > 0.01f)
            {
                Vector2 rawEnd = _dashStartPosition + _lockedDirection * ActivePattern.dashForwardDistance;
                _dashEndPosition = arenaBounds != null
                    ? arenaBounds.ClampPositionToArena(rawEnd, bossWallMargin)
                    : rawEnd;
            }
            else
            {
                _dashEndPosition = _dashStartPosition;
            }

            UpdateTelegraphVisual(progress: 1f, isActiveDamage: true);
            OnExecutionPhaseEntered?.Invoke(ActivePattern);

            // Verifica acertos imediatamente no frame de início do ataque.
            EvaluateActiveHitbox();
        }

        private void TickActiveDamage()
        {
            _phaseTimer += Time.deltaTime;
            float duration = Mathf.Max(0.05f, ActivePattern.executionDuration);
            float t = Mathf.Clamp01(_phaseTimer / duration);

            // Executa deslocamento físico suave se o ataque incluir investida.
            if (ActivePattern.dashForwardDistance > 0.01f)
            {
                Vector2 nextPos = Vector2.Lerp(_dashStartPosition, _dashEndPosition, t);
                transform.position = new Vector3(nextPos.x, nextPos.y, transform.position.z);
                Physics2D.SyncTransforms();
            }

            UpdateTelegraphVisual(progress: 1f, isActiveDamage: true);
            EvaluateActiveHitbox();

            // O ataque pode ter sido interrompido por um Parry dentro de EvaluateActiveHitbox.
            if (_phase != ExecutionSubPhase.ActiveDamage || ActivePattern == null)
            {
                return;
            }

            if (_phaseTimer >= duration)
            {
                telegraphVisualizer?.HideAll();
                _currentPulseIndex++;

                if (_currentPulseIndex < ActivePattern.pulseCount)
                {
                    _phase = ExecutionSubPhase.BetweenPulses;
                    _phaseTimer = 0f;
                }
                else
                {
                    BossAttackPatternData completed = ActivePattern;
                    _phase = ExecutionSubPhase.None;
                    ActivePattern = null;
                    OnAttackCompleted?.Invoke(completed);
                }
            }
        }

        private void TickBetweenPulses()
        {
            _phaseTimer += Time.deltaTime;
            if (_phaseTimer >= ActivePattern.intervalBetweenPulses)
            {
                // Pulsos subsequentes são um pouco mais rápidos (65% do telegraph) para criar ritmo na Fase 2.
                _telegraphDuration = Mathf.Max(0.32f, ActivePattern.telegraphDuration * 0.65f);
                StartPulseTelegraph();
            }
        }

        private void UpdateAimTowardsTarget()
        {
            if (_targetPlayer == null) return;

            Vector2 bossPos = transform.position;
            Vector2 playerPos = _targetPlayer.position;
            Vector2 delta = playerPos - bossPos;

            if (delta.sqrMagnitude > 0.001f)
            {
                _lockedDirection = delta.normalized;
            }

            _lockedTargetPosition = ActivePattern.archetype == BossAttackArchetype.AreaZone && ActivePattern.targetPlayerPositionForArea
                ? (arenaBounds != null ? arenaBounds.ClampPositionToArena(playerPos, 1f) : playerPos)
                : bossPos;
        }

        private void UpdateTelegraphVisual(float progress, bool isActiveDamage)
        {
            if (telegraphVisualizer == null || ActivePattern == null) return;

            Color color = isActiveDamage ? ActivePattern.activeDamageColor : ActivePattern.telegraphColor;

            if (ActivePattern.archetype == BossAttackArchetype.AreaZone)
            {
                Vector2 center = ActivePattern.targetPlayerPositionForArea ? _lockedTargetPosition : (Vector2)transform.position;
                telegraphVisualizer.ShowCircle(center, ActivePattern.rangeOrRadius, progress, color, isActiveDamage);
            }
            else
            {
                telegraphVisualizer.ShowRectangle(
                    transform.position,
                    _lockedDirection,
                    ActivePattern.rangeOrRadius,
                    ActivePattern.attackWidth,
                    progress,
                    color,
                    isActiveDamage);
            }
        }

        /// <summary>
        /// Verifica se o jogador está dentro da geometria ativa do golpe e aplica o dano via <see cref="DamageSystem"/>.
        /// Garante no máximo 1 impacto por pulso de ataque.
        /// </summary>
        private void EvaluateActiveHitbox()
        {
            if (_hitPlayerThisPulse || ActivePattern == null) return;

            var filter = new ContactFilter2D
            {
                useTriggers = true,
                useLayerMask = false
            };

            _overlapResults.Clear();

            if (ActivePattern.archetype == BossAttackArchetype.AreaZone)
            {
                Vector2 center = ActivePattern.targetPlayerPositionForArea ? _lockedTargetPosition : (Vector2)transform.position;
                Physics2D.OverlapCircle(center, ActivePattern.rangeOrRadius, filter, _overlapResults);
            }
            else
            {
                Vector2 center = (Vector2)transform.position + _lockedDirection * (ActivePattern.rangeOrRadius * 0.5f);
                Vector2 size = new Vector2(ActivePattern.attackWidth, ActivePattern.rangeOrRadius);
                float angle = Mathf.Atan2(_lockedDirection.y, _lockedDirection.x) * Mathf.Rad2Deg - 90f;
                Physics2D.OverlapBox(center, size, angle, filter, _overlapResults);
            }

            for (int i = 0; i < _overlapResults.Count; i++)
            {
                Collider2D col = _overlapResults[i];
                if (col == null || col.gameObject == gameObject || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (col.TryGetComponent<IDamageable>(out var damageable) && damageable.Team == CombatTeam.Player)
                {
                    DamageInfo info = DamageInfo.Create(
                        source: gameObject,
                        sourceTeam: CombatTeam.Boss,
                        baseAmount: ActivePattern.damage,
                        type: ActivePattern.damageType,
                        hitPoint: damageable.TargetTransform.position,
                        hitDirection: _lockedDirection,
                        isParryable: ActivePattern.isParryable,
                        parrySource: ActivePattern.isParryable ? this : null);

                    DamageResult result = DamageSystem.ApplyDamage(damageable, info);

                    // Marca o pulso como resolvido caso tenha causado dano ou sido aparado.
                    // Se o jogador usou esquiva (i-frames), não encerra precocemente caso saia dos i-frames dentro da área,
                    // exceto se preferirmos evitar dano após esquivar bem — marcamos como resolvido ao esquivar também para sensação justa!
                    if (result.DamageApplied || result.WasParried || result.BlockedByInvulnerability)
                    {
                        _hitPlayerThisPulse = true;
                    }
                    break;
                }
            }
        }
    }
}
