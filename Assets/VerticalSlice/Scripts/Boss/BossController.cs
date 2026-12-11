using System;
using System.Collections.Generic;
using UnityEngine;
using VerticalSlice.Arena;
using VerticalSlice.Core;

namespace VerticalSlice.Boss
{
    /// <summary>
    /// Controlador central e único dono da máquina de estados do Boss.
    /// Coordena os estados (<see cref="BossState"/>), a progressão entre as duas fases (<see cref="BossPhaseConfig"/>),
    /// a integração com <see cref="BossAttackSelector"/>, <see cref="BossAttackExecutor"/>, <see cref="BossWeakPoint"/>,
    /// perigos da arena (<see cref="ArenaHazardZone"/>) e <see cref="HealthSystem"/>.
    /// </summary>
    [RequireComponent(typeof(HealthSystem))]
    [RequireComponent(typeof(BossAttackSelector))]
    [RequireComponent(typeof(BossAttackExecutor))]
    public class BossController : MonoBehaviour
    {
        [Header("Identificação e Fases")]
        [Tooltip("Nome do boss exibido na barra de vida da interface.")]
        [SerializeField] private string bossDisplayName = "ARCONTE DO VAZIO";

        [Tooltip("Configuração completa da Fase 1.")]
        [SerializeField] private BossPhaseConfig phase1Config;

        [Tooltip("Configuração completa da Fase 2 (com novos comportamentos, ritmo e perigos).")]
        [SerializeField] private BossPhaseConfig phase2Config;

        [Header("Dependências de Cena")]
        [Tooltip("Transform do jogador alvo da IA.")]
        [SerializeField] private Transform playerTarget;

        [Tooltip("Componente do Ponto Fraco filho do boss.")]
        [SerializeField] private BossWeakPoint weakPoint;

        [Tooltip("Limites da arena para manter o posicionamento do boss sempre dentro da área jogável.")]
        [SerializeField] private ArenaBounds arenaBounds;

        [Tooltip("Zonas de perigo da arena que são ativadas automaticamente ao entrar na Fase 2.")]
        [SerializeField] private List<ArenaHazardZone> phase2ArenaHazards = new List<ArenaHazardZone>();

        [Header("Feedback Visual Provisório")]
        [Tooltip("SpriteRenderer principal do corpo do boss.")]
        [SerializeField] private SpriteRenderer bodyRenderer;

        [Tooltip("Cor exibida enquanto o boss está em estado Vulnerable.")]
        [SerializeField] private Color vulnerableBodyColor = new Color(0.85f, 0.35f, 0.78f, 1f);

        [Tooltip("Cor exibida enquanto o boss está atordoado (Stagger) após um parry.")]
        [SerializeField] private Color staggerBodyColor = new Color(1f, 0.88f, 0.25f, 1f);

        [Tooltip("Cor breve de flash ao receber dano.")]
        [SerializeField] private Color hitFlashColor = Color.white;

        [Tooltip("Cor exibida quando o boss está morto.")]
        [SerializeField] private Color deadBodyColor = new Color(0.32f, 0.32f, 0.36f, 0.65f);

        [Tooltip("Raio de folga em relação às paredes da arena durante movimentação no estado Idle.")]
        [SerializeField, Min(0.5f)] private float wallMargin = 1.45f;

        /// <summary>Estado atual controlado exclusivamente por esta classe.</summary>
        public BossState CurrentState { get; private set; } = BossState.Idle;

        /// <summary>Configuração da fase ativa no momento.</summary>
        public BossPhaseConfig CurrentPhase { get; private set; }

        /// <summary>Número da fase atual (1 ou 2).</summary>
        public int CurrentPhaseNumber => CurrentPhase != null ? CurrentPhase.phaseNumber : 1;

        /// <summary>Nome de exibição do boss.</summary>
        public string BossDisplayName => bossDisplayName;

        /// <summary>Limiar normalizado (0 a 1) da transição para a Fase 2 (usado pela HUD para desenhar o marcador).</summary>
        public float Phase2HealthThreshold => phase2Config != null ? phase2Config.healthThresholdNormalized : 0.5f;

        /// <summary>Acesso direto aos subsistemas do boss.</summary>
        public HealthSystem Health { get; private set; }
        public BossWeakPoint WeakPoint => weakPoint;
        public BossAttackExecutor AttackExecutor { get; private set; }
        public BossAttackSelector AttackSelector { get; private set; }

        /// <summary>Disparado a cada transição válida da máquina de estados. Parâmetros: (anterior, novo).</summary>
        public event Action<BossState, BossState> OnStateChanged;

        /// <summary>Disparado quando o boss entra em uma fase (inicial ou transição para Fase 2).</summary>
        public event Action<BossPhaseConfig> OnPhaseChanged;

        /// <summary>Disparado quando o boss sofre um parry bem-sucedido.</summary>
        public event Action<BossAttackPatternData> OnBossParried;

        private float _stateTimer;
        private float _hitFlashTimer;
        private int _attacksSinceLastVulnerability;
        private bool _aiActive = true;
        private BossAttackPatternData _lastCompletedPattern;

        private void Awake()
        {
            Health = GetComponent<HealthSystem>();
            AttackSelector = GetComponent<BossAttackSelector>();
            AttackExecutor = GetComponent<BossAttackExecutor>();

            if (weakPoint == null)
            {
                weakPoint = GetComponentInChildren<BossWeakPoint>(true);
            }

            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        private void OnEnable()
        {
            if (Health != null)
            {
                Health.OnDamaged += HandleDamaged;
                Health.OnHealthChanged += HandleHealthChanged;
                Health.OnDied += HandleDied;
            }

            if (AttackExecutor != null)
            {
                AttackExecutor.OnExecutionPhaseEntered += HandleAttackExecutionEntered;
                AttackExecutor.OnAttackCompleted += HandleAttackCompleted;
                AttackExecutor.OnAttackParried += HandleAttackParried;
            }
        }

        private void OnDisable()
        {
            if (Health != null)
            {
                Health.OnDamaged -= HandleDamaged;
                Health.OnHealthChanged -= HandleHealthChanged;
                Health.OnDied -= HandleDied;
            }

            if (AttackExecutor != null)
            {
                AttackExecutor.OnExecutionPhaseEntered -= HandleAttackExecutionEntered;
                AttackExecutor.OnAttackCompleted -= HandleAttackCompleted;
                AttackExecutor.OnAttackParried -= HandleAttackParried;
            }
        }

        private void Start()
        {
            InitializePhase(phase1Config, isInitialSetup: true);
            TransitionToState(BossState.Idle, GetRandomIdleDuration());
        }

        private void Update()
        {
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - Time.deltaTime);
            }

            UpdateVisualColor();

            if (!_aiActive || CurrentState == BossState.Dead)
            {
                return;
            }

            TickStateMachine();
        }

        /// <summary>Ativa ou pausa a tomada de decisão da IA (ex.: quando o jogador é derrotado).</summary>
        public void SetAIActive(bool active)
        {
            _aiActive = active;
            if (!active)
            {
                AttackExecutor?.CancelCurrentAttack();
            }
        }

        /// <summary>
        /// Restaura o boss completamente para o início do confronto (posição, vida, Fase 1, sem perigos ativos).
        /// </summary>
        public void ResetBoss(Vector3 spawnPosition)
        {
            transform.position = spawnPosition;
            _aiActive = true;
            _hitFlashTimer = 0f;
            _attacksSinceLastVulnerability = 0;
            _lastCompletedPattern = null;

            AttackExecutor?.CancelCurrentAttack();
            AttackSelector?.ResetSelectionHistory();
            weakPoint?.Hide();
            SetArenaHazardsActive(false);

            Health?.ResetHealth();
            InitializePhase(phase1Config, isInitialSetup: true);
            TransitionToState(BossState.Idle, GetRandomIdleDuration());
            Physics2D.SyncTransforms();
            UpdateVisualColor();
        }

        /// <summary>
        /// Executa a lógica contínua do estado atual. Apenas o BossController realiza transições.
        /// </summary>
        private void TickStateMachine()
        {
            switch (CurrentState)
            {
                case BossState.Idle:
                    MoveDuringIdle();
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        StartNextAttack();
                    }
                    break;

                case BossState.Telegraph:
                case BossState.Attacking:
                    // Gerenciado pelo BossAttackExecutor; transições ocorrem nos callbacks OnExecutionPhaseEntered,
                    // OnAttackCompleted e OnAttackParried.
                    break;

                case BossState.Recovery:
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        EvaluatePostRecoveryTransition();
                    }
                    break;

                case BossState.Vulnerable:
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f || (weakPoint != null && !weakPoint.IsExposed))
                    {
                        weakPoint?.Hide();
                        TransitionToState(BossState.Idle, GetRandomIdleDuration());
                    }
                    break;

                case BossState.Stagger:
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        weakPoint?.Hide();
                        TransitionToState(BossState.Idle, GetRandomIdleDuration() * 0.75f);
                    }
                    break;
            }
        }

        /// <summary>
        /// Centraliza TODAS as trocas de estado do boss garantindo invariantes de saída/entrada.
        /// </summary>
        private void TransitionToState(BossState newState, float duration = 0f)
        {
            BossState previous = CurrentState;
            CurrentState = newState;
            _stateTimer = Mathf.Max(0f, duration);

            // Garante que ataques ou ponto fraco não fiquem pendurados em estados incompatíveis.
            if (newState != BossState.Telegraph && newState != BossState.Attacking)
            {
                if (AttackExecutor != null && AttackExecutor.IsExecuting)
                {
                    AttackExecutor.CancelCurrentAttack();
                }
            }

            if (newState != BossState.Vulnerable && newState != BossState.Stagger)
            {
                weakPoint?.Hide();
            }

            if (previous != newState)
            {
                OnStateChanged?.Invoke(previous, newState);
            }
        }

        private void StartNextAttack()
        {
            if (CurrentPhase == null || playerTarget == null)
            {
                _stateTimer = 0.5f;
                return;
            }

            BossAttackPatternData nextPattern = AttackSelector.SelectNextAttack(
                CurrentPhase,
                transform.position,
                playerTarget.position);

            if (nextPattern == null)
            {
                _stateTimer = 0.5f;
                return;
            }

            TransitionToState(BossState.Telegraph);
            AttackExecutor.BeginAttack(nextPattern, playerTarget, CurrentPhase.telegraphDurationMultiplier);
        }

        private void HandleAttackExecutionEntered(BossAttackPatternData pattern)
        {
            if (CurrentState == BossState.Dead) return;
            TransitionToState(BossState.Attacking);
        }

        private void HandleAttackCompleted(BossAttackPatternData pattern)
        {
            if (CurrentState == BossState.Dead) return;

            _lastCompletedPattern = pattern;
            _attacksSinceLastVulnerability++;

            float recoveryMult = CurrentPhase != null ? CurrentPhase.recoveryDurationMultiplier : 1f;
            float recoveryTime = Mathf.Max(0.1f, pattern.recoveryDuration * recoveryMult);
            TransitionToState(BossState.Recovery, recoveryTime);
        }

        private void HandleAttackParried(BossAttackPatternData pattern, float staggerDuration)
        {
            if (CurrentState == BossState.Dead) return;

            // Interrompe imediatamente o padrão e recompensa o parry com Stagger + Ponto Fraco exposto.
            _attacksSinceLastVulnerability = 0;
            TransitionToState(BossState.Stagger, staggerDuration);

            if (weakPoint != null && pattern != null && pattern.exposeWeakPointOnParry)
            {
                float weakMult = CurrentPhase != null ? CurrentPhase.weakPointDurationMultiplier : 1f;
                float wpDuration = Mathf.Max(staggerDuration, pattern.weakPointDurationOnParry * weakMult);
                weakPoint.Expose(wpDuration, GetDirectionToPlayer());
            }

            OnBossParried?.Invoke(pattern);
        }

        private void EvaluatePostRecoveryTransition()
        {
            bool shouldExposeFromPattern = _lastCompletedPattern != null && _lastCompletedPattern.exposeWeakPointAfterCompletion;
            bool shouldExposeFromCycle =
                CurrentPhase != null &&
                CurrentPhase.attacksBeforeGuaranteedVulnerability > 0 &&
                _attacksSinceLastVulnerability >= CurrentPhase.attacksBeforeGuaranteedVulnerability;

            if ((shouldExposeFromPattern || shouldExposeFromCycle) && weakPoint != null)
            {
                _attacksSinceLastVulnerability = 0;
                float weakMult = CurrentPhase != null ? CurrentPhase.weakPointDurationMultiplier : 1f;
                float baseDuration = shouldExposeFromPattern
                    ? _lastCompletedPattern.weakPointDurationAfterCompletion
                    : CurrentPhase.guaranteedVulnerabilityDuration;
                float finalDuration = Mathf.Max(0.8f, baseDuration * weakMult);

                TransitionToState(BossState.Vulnerable, finalDuration);
                weakPoint.Expose(finalDuration, GetDirectionToPlayer());
            }
            else
            {
                TransitionToState(BossState.Idle, GetRandomIdleDuration());
            }
        }

        private void MoveDuringIdle()
        {
            if (CurrentPhase == null || playerTarget == null || CurrentPhase.moveSpeed <= 0.01f) return;

            Vector2 bossPos = transform.position;
            Vector2 toPlayer = (Vector2)playerTarget.position - bossPos;
            float dist = toPlayer.magnitude;

            if (dist < 0.01f) return;

            Vector2 dir = toPlayer / dist;
            Vector2 moveDir = Vector2.zero;

            // Mantém pressão aproximando-se se estiver longe ou fazendo strafe lateral quando na distância ideal.
            if (dist > CurrentPhase.preferredDistanceToPlayer + 1.2f)
            {
                moveDir = dir;
            }
            else if (dist < CurrentPhase.preferredDistanceToPlayer - 1.5f)
            {
                moveDir = -dir * 0.5f;
            }
            else
            {
                // Movimento lateral leve (strafe) para dinamismo na leitura espacial.
                Vector2 perp = new Vector2(-dir.y, dir.x);
                moveDir = perp * 0.65f;
            }

            Vector2 nextPos = bossPos + moveDir * (CurrentPhase.moveSpeed * Time.deltaTime);
            if (arenaBounds != null)
            {
                nextPos = arenaBounds.ClampPositionToArena(nextPos, wallMargin);
            }

            transform.position = new Vector3(nextPos.x, nextPos.y, transform.position.z);
            Physics2D.SyncTransforms();
        }

        private void HandleDamaged(DamageInfo info, float finalDamage)
        {
            _hitFlashTimer = 0.1f;
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (CurrentState == BossState.Dead || max <= 0f) return;

            float normalized = current / max;
            if (phase2Config != null &&
                CurrentPhase != phase2Config &&
                normalized <= phase2Config.healthThresholdNormalized &&
                normalized > 0f)
            {
                InitializePhase(phase2Config, isInitialSetup: false);
            }
        }

        private void HandleDied()
        {
            _aiActive = false;
            AttackExecutor?.CancelCurrentAttack();
            weakPoint?.Hide();
            SetArenaHazardsActive(false);
            TransitionToState(BossState.Dead);
            UpdateVisualColor();
        }

        /// <summary>
        /// Ativa uma fase do boss, atualizando padrões, ritmo e perigos ambientais da arena.
        /// </summary>
        private void InitializePhase(BossPhaseConfig newPhase, bool isInitialSetup)
        {
            if (newPhase == null) return;

            CurrentPhase = newPhase;
            AttackSelector?.ResetSelectionHistory();
            SetArenaHazardsActive(newPhase.activateArenaHazards);

            if (!isInitialSetup && CurrentState != BossState.Dead)
            {
                // Ao entrar na Fase 2 em combate, oferece uma curta pausa dramática para o jogador ler a mudança.
                _attacksSinceLastVulnerability = 0;
                AttackExecutor?.CancelCurrentAttack();
                weakPoint?.Hide();
                TransitionToState(BossState.Idle, 0.75f);
            }

            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        private void SetArenaHazardsActive(bool active)
        {
            if (phase2ArenaHazards == null) return;

            for (int i = 0; i < phase2ArenaHazards.Count; i++)
            {
                if (phase2ArenaHazards[i] == null) continue;

                if (active) phase2ArenaHazards[i].ActivateHazard();
                else phase2ArenaHazards[i].DeactivateHazard();
            }
        }

        private float GetRandomIdleDuration()
        {
            if (CurrentPhase == null) return 1f;
            float min = Mathf.Min(CurrentPhase.idleDurationRange.x, CurrentPhase.idleDurationRange.y);
            float max = Mathf.Max(CurrentPhase.idleDurationRange.x, CurrentPhase.idleDurationRange.y);
            return UnityEngine.Random.Range(Mathf.Max(0.15f, min), Mathf.Max(0.2f, max));
        }

        private Vector2 GetDirectionToPlayer()
        {
            if (playerTarget == null) return Vector2.down;
            Vector2 delta = (Vector2)playerTarget.position - (Vector2)transform.position;
            return delta.sqrMagnitude > 0.001f ? delta.normalized : Vector2.down;
        }

        private void UpdateVisualColor()
        {
            if (bodyRenderer == null) return;

            if (CurrentState == BossState.Dead)
            {
                bodyRenderer.color = deadBodyColor;
                return;
            }

            if (_hitFlashTimer > 0f)
            {
                bodyRenderer.color = hitFlashColor;
                return;
            }

            if (CurrentState == BossState.Stagger)
            {
                bodyRenderer.color = staggerBodyColor;
                return;
            }

            if (CurrentState == BossState.Vulnerable)
            {
                bodyRenderer.color = vulnerableBodyColor;
                return;
            }

            bodyRenderer.color = CurrentPhase != null ? CurrentPhase.bossBodyColor : new Color(0.82f, 0.24f, 0.28f, 1f);
        }
    }
}
