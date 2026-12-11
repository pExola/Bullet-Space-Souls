using System;
using System.Collections.Generic;
using UnityEngine;

namespace VerticalSlice.Core
{
    /// <summary>
    /// Sistema reutilizável de gerenciamento de vida para Jogador, Boss e alvos de teste.
    /// Controla vida atual, vida máxima, imunidade pós-dano, imunidades externas (como esquiva),
    /// resistências por tipo de dano e eventos para integração com a interface.
    /// </summary>
    public class HealthSystem : MonoBehaviour, IDamageable
    {
        [Header("Identidade e Vida")]
        [Tooltip("Facção da entidade. Usada pelo DamageSystem para evitar fogo amigo.")]
        [SerializeField] private CombatTeam team = CombatTeam.Neutral;

        [Tooltip("Quantidade máxima de pontos de vida da entidade.")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;

        [Header("Imunidade Temporária")]
        [Tooltip("Tempo em segundos de imunidade automática após receber um golpe (0 = sem imunidade pós-dano).")]
        [SerializeField, Min(0f)] private float postHitInvulnerabilityDuration = 0.25f;

        [Header("Multiplicadores e Resistências")]
        [Tooltip("Multiplicador global aplicado a qualquer dano recebido por esta entidade (1 = dano normal).")]
        [SerializeField, Min(0f)] private float incomingDamageMultiplier = 1f;

        [Tooltip("Multiplicador específico para ataques corpo a corpo (1 = normal, 0.5 = 50% de resistência).")]
        [SerializeField, Min(0f)] private float meleeDamageMultiplier = 1f;

        [Tooltip("Multiplicador específico para ataques à distância (1 = normal, 0.5 = 50% de resistência).")]
        [SerializeField, Min(0f)] private float rangedDamageMultiplier = 1f;

        /// <summary>Vida atual da entidade.</summary>
        public float CurrentHealth { get; private set; }

        /// <summary>Vida máxima configurada.</summary>
        public float MaxHealth => maxHealth;

        /// <summary>Proporção de vida atual entre 0 e 1, ideal para barras de HUD.</summary>
        public float NormalizedHealth => maxHealth > 0f ? Mathf.Clamp01(CurrentHealth / maxHealth) : 0f;

        /// <summary>Verdadeiro enquanto a entidade possuir mais de 0 pontos de vida.</summary>
        public bool IsAlive => CurrentHealth > 0f;

        /// <summary>Facção de combate desta entidade.</summary>
        public CombatTeam Team => team;

        /// <summary>Transform raiz da entidade.</summary>
        public Transform TargetTransform => transform;

        /// <summary>
        /// Verdadeiro se houver imunidade pós-dano ativa, imunidade temporizada ou qualquer fonte externa
        /// (como a janela de invulnerabilidade da esquiva ou pós-parry).
        /// </summary>
        public bool IsInvulnerable =>
            _postHitInvulnerabilityTimer > 0f ||
            _timedInvulnerabilityTimer > 0f ||
            _externalInvulnerabilitySources.Count > 0;

        /// <summary>Disparado sempre que a vida atual muda. Parâmetros: (vidaAtual, vidaMaxima).</summary>
        public event Action<float, float> OnHealthChanged;

        /// <summary>Disparado quando dano efetivo é aplicado. Parâmetros: (infoDoGolpe, danoFinal).</summary>
        public event Action<DamageInfo, float> OnDamaged;

        /// <summary>Disparado uma única vez quando a vida chega a zero.</summary>
        public event Action OnDied;

        /// <summary>Disparado quando a vida é restaurada via <see cref="ResetHealth"/>.</summary>
        public event Action OnHealthReset;

        private float _postHitInvulnerabilityTimer;
        private float _timedInvulnerabilityTimer;
        private readonly HashSet<string> _externalInvulnerabilitySources = new HashSet<string>();

        private void Awake()
        {
            CurrentHealth = maxHealth;
        }

        private void Update()
        {
            if (_postHitInvulnerabilityTimer > 0f)
            {
                _postHitInvulnerabilityTimer = Mathf.Max(0f, _postHitInvulnerabilityTimer - Time.deltaTime);
            }

            if (_timedInvulnerabilityTimer > 0f)
            {
                _timedInvulnerabilityTimer = Mathf.Max(0f, _timedInvulnerabilityTimer - Time.deltaTime);
            }
        }

        /// <summary>
        /// Registra ou remove uma fonte nomeada de invulnerabilidade (ex.: "Dodge" ou "PhaseTransition").
        /// Usar identificadores evita que um sistema cancele acidentalmente a imunidade de outro.
        /// </summary>
        /// <param name="sourceId">Identificador único do sistema solicitante.</param>
        /// <param name="isActive">Verdadeiro para ativar a imunidade; falso para removê-la.</param>
        public void SetExternalInvulnerability(string sourceId, bool isActive)
        {
            if (string.IsNullOrEmpty(sourceId)) return;

            if (isActive)
            {
                _externalInvulnerabilitySources.Add(sourceId);
            }
            else
            {
                _externalInvulnerabilitySources.Remove(sourceId);
            }
        }

        /// <summary>
        /// Concede imunidade temporária por uma duração específica sem interferir nas fontes externas.
        /// </summary>
        /// <param name="duration">Duração em segundos da imunidade desejada.</param>
        public void GrantTimedInvulnerability(float duration)
        {
            if (duration > _timedInvulnerabilityTimer)
            {
                _timedInvulnerabilityTimer = duration;
            }
        }

        /// <summary>
        /// Configura dinamicamente a facção e a vida máxima (útil durante inicialização ou testes).
        /// </summary>
        public void Configure(CombatTeam newTeam, float newMaxHealth, float newPostHitInvuln)
        {
            team = newTeam;
            maxHealth = Mathf.Max(1f, newMaxHealth);
            postHitInvulnerabilityDuration = Mathf.Max(0f, newPostHitInvuln);
            ResetHealth();
        }

        /// <summary>
        /// Restaura a vida ao máximo e limpa temporizadores e imunidades externas,
        /// preparando a entidade para o reinício do confronto.
        /// </summary>
        public void ResetHealth()
        {
            CurrentHealth = maxHealth;
            _postHitInvulnerabilityTimer = 0f;
            _timedInvulnerabilityTimer = 0f;
            _externalInvulnerabilitySources.Clear();

            OnHealthReset?.Invoke();
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        /// <summary>
        /// Aplica o dano validado pelo <see cref="DamageSystem"/> respeitando multiplicadores locais.
        /// Não deve ser chamado diretamente pelos ataques — utilize sempre <see cref="DamageSystem.ApplyDamage"/>.
        /// </summary>
        public DamageResult ApplyDamage(DamageInfo info)
        {
            var result = new DamageResult
            {
                HitWeakPoint = info.IsWeakPointHit
            };

            if (!IsAlive)
            {
                return result;
            }

            if (IsInvulnerable && !info.BypassInvulnerability)
            {
                result.BlockedByInvulnerability = true;
                return result;
            }

            // Calcula multiplicadores de resistência específicos da entidade.
            float typeMultiplier = GetTypeMultiplier(info.Type);
            float finalDamage = Mathf.Max(0f, info.FinalAmount * incomingDamageMultiplier * typeMultiplier);

            if (finalDamage <= 0f)
            {
                return result;
            }

            CurrentHealth = Mathf.Max(0f, CurrentHealth - finalDamage);

            if (postHitInvulnerabilityDuration > 0f && IsAlive)
            {
                _postHitInvulnerabilityTimer = postHitInvulnerabilityDuration;
            }

            result.DamageApplied = true;
            result.FinalDamage = finalDamage;
            result.TargetDied = !IsAlive;

            OnDamaged?.Invoke(info, finalDamage);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (result.TargetDied)
            {
                OnDied?.Invoke();
            }

            return result;
        }

        /// <summary>
        /// Retorna o multiplicador configurado para o tipo de ataque recebido.
        /// </summary>
        private float GetTypeMultiplier(DamageType damageType)
        {
            return damageType switch
            {
                DamageType.PlayerMelee => meleeDamageMultiplier,
                DamageType.PlayerRanged => rangedDamageMultiplier,
                _ => 1f
            };
        }
    }
}
