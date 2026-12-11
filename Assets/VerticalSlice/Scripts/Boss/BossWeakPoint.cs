using System;
using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.Boss
{
    /// <summary>
    /// Sistema de Ponto Fraco (Weak Point) do Boss, inspirado nos Destruction Points de Nano Apostle
    /// e nas janelas de vulnerabilidade de Titan Souls.
    /// Fica oculto/desativado durante o combate comum e só se expõe em janelas controladas pelo <see cref="BossController"/>.
    /// Implementa <see cref="IDamageable"/> para interceptar acertos ranged e melee, aplicar multiplicadores
    /// e encaminhar o dano amplificado para o <see cref="HealthSystem"/> do Boss.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class BossWeakPoint : MonoBehaviour, IDamageable
    {
        [Header("Referências")]
        [Tooltip("HealthSystem principal do Boss que receberá o dano amplificado.")]
        [SerializeField] private HealthSystem bossHealth;

        [Tooltip("SpriteRenderer geométrico provisório que comunica visualmente o ponto fraco exposto.")]
        [SerializeField] private SpriteRenderer weakPointRenderer;

        [Header("Regras de Dano e Multiplicadores")]
        [Tooltip("Multiplicador base aplicado a qualquer golpe que acerte este ponto fraco.")]
        [SerializeField, Min(1f)] private float damageMultiplier = 2.2f;

        [Tooltip("Multiplicador adicional para ataques à distância (recompensa precisão com projéteis).")]
        [SerializeField, Min(1f)] private float rangedBonusMultiplier = 1.15f;

        [Tooltip("Define se ataques corpo a corpo (melee) também podem explorar o ponto fraco.")]
        [SerializeField] private bool allowMeleeHits = true;

        [Tooltip("Número máximo de acertos antes do ponto fraco fechar antecipadamente (0 = permanece aberto durante toda a janela).")]
        [SerializeField, Min(0)] private int maxHitsPerWindow = 0;

        [Header("Posicionamento e Feedback Visual")]
        [Tooltip("Distância radial em relação ao centro do boss onde o ponto fraco aparece ao abrir.")]
        [SerializeField, Min(0f)] private float orbitDistance = 1.65f;

        [Tooltip("Cor principal pulsante do ponto fraco exposto.")]
        [SerializeField] private Color exposedColor = new Color(1f, 0.2f, 0.85f, 1f);

        [Tooltip("Cor breve de confirmação ao acertar o ponto fraco.")]
        [SerializeField] private Color hitFlashColor = Color.white;

        [Tooltip("Velocidade de pulsação de escala para facilitar a leitura visual durante o combate.")]
        [SerializeField, Min(0.5f)] private float pulseSpeed = 7f;

        [Tooltip("Amplitude de pulsação da escala base.")]
        [SerializeField, Range(0f, 0.5f)] private float pulseAmplitude = 0.16f;

        /// <summary>Verdadeiro enquanto o ponto fraco está exposto e vulnerável a acertos.</summary>
        public bool IsExposed { get; private set; }

        /// <summary>Tempo restante da janela atual de vulnerabilidade em segundos.</summary>
        public float RemainingDuration => _exposureTimer;

        /// <inheritdoc />
        public CombatTeam Team => bossHealth != null ? bossHealth.Team : CombatTeam.Boss;

        /// <inheritdoc />
        public bool IsAlive => bossHealth != null && bossHealth.IsAlive;

        /// <inheritdoc />
        public bool IsInvulnerable => !IsExposed || (bossHealth != null && bossHealth.IsInvulnerable);

        /// <inheritdoc />
        public Transform TargetTransform => transform;

        /// <summary>Disparado quando o ponto fraco é exposto. Parâmetro: duração total da janela.</summary>
        public event Action<float> OnExposed;

        /// <summary>Disparado quando o ponto fraco fecha/desativa.</summary>
        public event Action OnHidden;

        /// <summary>Disparado quando o jogador acerta o ponto fraco. Parâmetro: dano final aplicado.</summary>
        public event Action<float> OnWeakPointHit;

        private CircleCollider2D _collider;
        private Vector3 _baseScale = Vector3.one;
        private float _exposureTimer;
        private float _hitFlashTimer;
        private int _hitsThisWindow;

        private void Awake()
        {
            _collider = GetComponent<CircleCollider2D>();
            _collider.isTrigger = true;
            _baseScale = transform.localScale;

            if (bossHealth == null)
            {
                bossHealth = GetComponentInParent<HealthSystem>();
            }

            if (weakPointRenderer == null)
            {
                weakPointRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            Hide();
        }

        private void Update()
        {
            if (!IsExposed) return;

            _exposureTimer -= Time.deltaTime;
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - Time.deltaTime);
            }

            // Pulso geométrico para reforçar a leitura visual da oportunidade de punição.
            float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmplitude;
            transform.localScale = _baseScale * pulse;

            if (weakPointRenderer != null)
            {
                weakPointRenderer.color = _hitFlashTimer > 0f ? hitFlashColor : exposedColor;
            }

            if (_exposureTimer <= 0f)
            {
                Hide();
            }
        }

        /// <summary>
        /// Expõe o ponto fraco por uma duração determinada, posicionando-o no flanco indicado.
        /// </summary>
        /// <param name="duration">Duração em segundos em que o ponto fraco permanece ativo.</param>
        /// <param name="directionFromBoss">Direção relativa a partir do centro do boss (ex.: em direção ao jogador ou perpendicular).</param>
        public void Expose(float duration, Vector2 directionFromBoss)
        {
            if (bossHealth == null || !bossHealth.IsAlive) return;

            IsExposed = true;
            _exposureTimer = Mathf.Max(0.2f, duration);
            _hitsThisWindow = 0;
            _hitFlashTimer = 0f;

            Vector2 dir = directionFromBoss.sqrMagnitude > 0.001f ? directionFromBoss.normalized : Vector2.down;
            transform.localPosition = new Vector3(dir.x * orbitDistance, dir.y * orbitDistance, 0f);
            transform.localScale = _baseScale;

            if (_collider != null) _collider.enabled = true;
            // Sincroniza imediatamente o collider 2D para que acertos no mesmo frame da exposição sejam detectados.
            Physics2D.SyncTransforms();
            if (weakPointRenderer != null)
            {
                weakPointRenderer.enabled = true;
                weakPointRenderer.color = exposedColor;
            }

            OnExposed?.Invoke(_exposureTimer);
        }

        /// <summary>Desativa e oculta imediatamente o ponto fraco.</summary>
        public void Hide()
        {
            bool wasExposed = IsExposed;
            IsExposed = false;
            _exposureTimer = 0f;
            _hitFlashTimer = 0f;
            transform.localScale = _baseScale;

            if (_collider != null) _collider.enabled = false;
            if (weakPointRenderer != null) weakPointRenderer.enabled = false;

            if (wasExposed)
            {
                OnHidden?.Invoke();
            }
        }

        /// <summary>
        /// Recebe golpes validados pelo <see cref="DamageSystem"/>, aplica o multiplicador de ponto fraco
        /// e repassa o dano amplificado para o <see cref="HealthSystem"/> do Boss.
        /// </summary>
        public DamageResult ApplyDamage(DamageInfo info)
        {
            if (!IsExposed || bossHealth == null || !bossHealth.IsAlive)
            {
                return default;
            }

            if (info.Type == DamageType.PlayerMelee && !allowMeleeHits)
            {
                return default;
            }

            // Amplifica o dano com o multiplicador do ponto fraco e bônus opcional de precisão ranged.
            float totalMultiplier = info.Multiplier * damageMultiplier;
            if (info.Type == DamageType.PlayerRanged)
            {
                totalMultiplier *= rangedBonusMultiplier;
            }

            DamageInfo amplified = info;
            amplified.Multiplier = totalMultiplier;
            amplified.IsWeakPointHit = true;

            DamageResult result = bossHealth.ApplyDamage(amplified);
            if (result.DamageApplied)
            {
                _hitFlashTimer = 0.12f;
                _hitsThisWindow++;
                OnWeakPointHit?.Invoke(result.FinalDamage);

                if (maxHitsPerWindow > 0 && _hitsThisWindow >= maxHitsPerWindow)
                {
                    Hide();
                }
            }

            return result;
        }
    }
}
