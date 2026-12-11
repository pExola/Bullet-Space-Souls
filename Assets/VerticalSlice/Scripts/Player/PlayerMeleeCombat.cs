using System;
using System.Collections.Generic;
using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.Player
{
    /// <summary>
    /// Sistema de ataque corpo a corpo (Melee) do jogador.
    /// Gerencia hitbox configurável por tamanho, alcance e duração, prevenção de múltiplos acertos
    /// no mesmo golpe, intervalo entre ataques, tempo de recuperação e feedback visual provisório.
    /// </summary>
    public class PlayerMeleeCombat : MonoBehaviour
    {
        [Header("Dano e Hitbox")]
        [Tooltip("Dano base causado por cada golpe melee.")]
        [SerializeField, Min(1f)] private float damage = 20f;

        [Tooltip("Distância frontal entre o centro do jogador e o centro da hitbox de ataque.")]
        [SerializeField, Min(0.2f)] private float attackRange = 1.45f;

        [Tooltip("Dimensões (largura x profundidade) da área da hitbox corpo a corpo em unidades Unity.")]
        [SerializeField] private Vector2 hitboxSize = new Vector2(2.1f, 1.3f);

        [Tooltip("Camadas físicas consideradas na detecção da hitbox melee.")]
        [SerializeField] private LayerMask targetLayers = ~0;

        [Header("Tempos de Combate")]
        [Tooltip("Duração em segundos em que a hitbox permanece ativa detectando acertos.")]
        [SerializeField, Min(0.02f)] private float hitboxDuration = 0.14f;

        [Tooltip("Tempo de recuperação após a hitbox desligar antes de liberar totalmente outras ações.")]
        [SerializeField, Min(0f)] private float recoveryDuration = 0.14f;

        [Tooltip("Intervalo mínimo total em segundos entre o início de um ataque melee e o próximo.")]
        [SerializeField, Min(0.05f)] private float attackCooldown = 0.42f;

        [Tooltip("Multiplicador de velocidade de movimento enquanto executa um ataque melee.")]
        [SerializeField, Range(0f, 1f)] private float moveSpeedMultiplierDuringAttack = 0.45f;

        [Header("Feedback Visual Provisório")]
        [Tooltip("Transform da representação geométrica provisória da hitbox (ex.: um quadrado filho).")]
        [SerializeField] private Transform hitboxVisualTransform;

        [Tooltip("SpriteRenderer da hitbox provisória para exibir o golpe e piscar ao acertar.")]
        [SerializeField] private SpriteRenderer hitboxVisualRenderer;

        [Tooltip("Cor da hitbox ativa durante o golpe.")]
        [SerializeField] private Color activeSwingColor = new Color(1f, 0.92f, 0.35f, 0.65f);

        [Tooltip("Cor breve quando o golpe conecta em um alvo.")]
        [SerializeField] private Color hitConfirmColor = new Color(1f, 0.45f, 0.15f, 0.9f);

        /// <summary>Verdadeiro enquanto a hitbox está ativa causando dano.</summary>
        public bool IsHitboxActive { get; private set; }

        /// <summary>Verdadeiro durante a janela ativa ou recuperação do golpe.</summary>
        public bool IsAttacking => _attackPhaseTimer > 0f;

        /// <summary>Tempo restante para o próximo ataque melee ficar disponível.</summary>
        public float CooldownRemaining => _cooldownTimer;

        /// <summary>Multiplicador de movimento recomendado enquanto este ataque estiver ativo.</summary>
        public float MoveSpeedMultiplierDuringAttack => moveSpeedMultiplierDuringAttack;

        /// <summary>Disparado ao iniciar um ataque melee.</summary>
        public event Action OnMeleeStarted;

        /// <summary>Disparado quando o ataque melee acerta um alvo válido. Parâmetros: (alvo, resultado).</summary>
        public event Action<IDamageable, DamageResult> OnMeleeHit;

        private float _hitboxTimer;
        private float _attackPhaseTimer;
        private float _cooldownTimer;
        private Vector2 _lockedAttackDirection = Vector2.up;

        // Garante que um mesmo golpe não aplique dano múltiplas vezes ao mesmo alvo ou ao mesmo HealthSystem.
        private readonly HashSet<IDamageable> _hitTargetsThisSwing = new HashSet<IDamageable>();
        private readonly HashSet<GameObject> _hitRootObjectsThisSwing = new HashSet<GameObject>();
        private readonly List<Collider2D> _overlapResults = new List<Collider2D>(16);

        private void Awake()
        {
            SetVisualActive(false);
        }

        private void Update()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.deltaTime);
            }

            if (_attackPhaseTimer > 0f)
            {
                _attackPhaseTimer = Mathf.Max(0f, _attackPhaseTimer - Time.deltaTime);
            }

            if (!IsHitboxActive) return;

            _hitboxTimer -= Time.deltaTime;
            UpdateHitboxVisualTransform();
            PerformHitboxDetection();

            if (_hitboxTimer <= 0f)
            {
                EndHitboxWindow();
            }
        }

        /// <summary>
        /// Tenta iniciar um ataque corpo a corpo na direção informada.
        /// </summary>
        /// <param name="direction">Direção normalizada do golpe.</param>
        /// <returns>Verdadeiro se o golpe foi iniciado; falso se estiver em cooldown ou ativo.</returns>
        public bool TryAttack(Vector2 direction)
        {
            if (_cooldownTimer > 0f || IsAttacking)
            {
                return false;
            }

            _lockedAttackDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.up;
            _hitTargetsThisSwing.Clear();
            _hitRootObjectsThisSwing.Clear();

            IsHitboxActive = true;
            _hitboxTimer = hitboxDuration;
            _attackPhaseTimer = hitboxDuration + recoveryDuration;
            _cooldownTimer = Mathf.Max(attackCooldown, hitboxDuration + recoveryDuration);

            if (hitboxVisualRenderer != null)
            {
                hitboxVisualRenderer.color = activeSwingColor;
            }

            UpdateHitboxVisualTransform();
            SetVisualActive(true);

            // Executa uma detecção imediata no frame de ativação para resposta instantânea.
            PerformHitboxDetection();

            OnMeleeStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// Interrompe imediatamente o golpe em andamento (ex.: cancelamento por esquiva ou morte).
        /// </summary>
        public void CancelAttack()
        {
            IsHitboxActive = false;
            _hitboxTimer = 0f;
            _attackPhaseTimer = 0f;
            _hitTargetsThisSwing.Clear();
            _hitRootObjectsThisSwing.Clear();
            SetVisualActive(false);
        }

        /// <summary>Reseta temporizadores e estado visual ao reiniciar o confronto.</summary>
        public void ResetState()
        {
            CancelAttack();
            _cooldownTimer = 0f;
        }

        /// <summary>Associa o visual provisório da hitbox via código/setup.</summary>
        public void SetHitboxVisual(Transform visualTransform, SpriteRenderer visualRenderer)
        {
            hitboxVisualTransform = visualTransform;
            hitboxVisualRenderer = visualRenderer;
            SetVisualActive(false);
        }

        /// <summary>
        /// Executa a verificação espacial 2D da hitbox retangular rotacionada na direção do ataque.
        /// Prioriza pontos fracos quando presentes no mesmo frame para recompensar posicionamento preciso.
        /// </summary>
        private void PerformHitboxDetection()
        {
            Vector2 center = GetHitboxWorldCenter();
            float angleDeg = GetHitboxAngleDegrees();

            var filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = targetLayers,
                useTriggers = true
            };

            _overlapResults.Clear();
            Physics2D.OverlapBox(center, hitboxSize, angleDeg, filter, _overlapResults);

            // Prioriza colisores que representem pontos fracos (sub-alvos específicos) antes do corpo principal.
            for (int pass = 0; pass < 2; pass++)
            {
                bool checkingPrioritySubTarget = pass == 0;

                for (int i = 0; i < _overlapResults.Count; i++)
                {
                    Collider2D col = _overlapResults[i];
                    if (col == null || col.transform.IsChildOf(transform) || col.gameObject == gameObject)
                    {
                        continue;
                    }

                    IDamageable damageable = col.GetComponent<IDamageable>();
                    if (damageable == null)
                    {
                        continue;
                    }

                    bool isSubTarget = col.GetComponent<HealthSystem>() == null;
                    if (isSubTarget != checkingPrioritySubTarget)
                    {
                        continue;
                    }

                    GameObject rootOwner = col.attachedRigidbody != null ? col.attachedRigidbody.gameObject : col.transform.root.gameObject;

                    if (_hitTargetsThisSwing.Contains(damageable) || _hitRootObjectsThisSwing.Contains(rootOwner))
                    {
                        continue;
                    }

                    DamageInfo info = DamageInfo.Create(
                        source: gameObject,
                        sourceTeam: CombatTeam.Player,
                        baseAmount: damage,
                        type: DamageType.PlayerMelee,
                        hitPoint: col.ClosestPoint(center),
                        hitDirection: _lockedAttackDirection,
                        isParryable: false);

                    DamageResult result = DamageSystem.ApplyDamage(damageable, info);

                    if (result.DamageApplied || result.BlockedByInvulnerability)
                    {
                        _hitTargetsThisSwing.Add(damageable);
                        _hitRootObjectsThisSwing.Add(rootOwner);

                        if (result.DamageApplied && hitboxVisualRenderer != null)
                        {
                            hitboxVisualRenderer.color = hitConfirmColor;
                        }

                        OnMeleeHit?.Invoke(damageable, result);
                    }
                }
            }
        }

        private void EndHitboxWindow()
        {
            IsHitboxActive = false;
            SetVisualActive(false);
        }

        private Vector2 GetHitboxWorldCenter()
        {
            return (Vector2)transform.position + _lockedAttackDirection * attackRange;
        }

        private float GetHitboxAngleDegrees()
        {
            // Alinha o eixo Y (profundidade) da hitbox com a direção do golpe.
            return Mathf.Atan2(_lockedAttackDirection.y, _lockedAttackDirection.x) * Mathf.Rad2Deg - 90f;
        }

        private void UpdateHitboxVisualTransform()
        {
            if (hitboxVisualTransform == null) return;

            Vector2 center = GetHitboxWorldCenter();
            hitboxVisualTransform.position = new Vector3(center.x, center.y, transform.position.z);
            hitboxVisualTransform.rotation = Quaternion.Euler(0f, 0f, GetHitboxAngleDegrees());
            hitboxVisualTransform.localScale = new Vector3(hitboxSize.x, hitboxSize.y, 1f);
        }

        private void SetVisualActive(bool active)
        {
            if (hitboxVisualTransform != null)
            {
                hitboxVisualTransform.gameObject.SetActive(active);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector2 dir = Application.isPlaying ? _lockedAttackDirection : Vector2.up;
            Vector2 center = (Vector2)transform.position + dir * attackRange;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;

            Gizmos.color = IsHitboxActive ? Color.red : new Color(1f, 0.9f, 0.2f, 0.5f);
            Matrix4x4 prevMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, angle), Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(hitboxSize.x, hitboxSize.y, 0.1f));
            Gizmos.matrix = prevMatrix;
        }
    }
}
