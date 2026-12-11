using TMPro;
using UnityEngine;
using VerticalSlice.Boss;
using VerticalSlice.Core;
using VerticalSlice.Player;

namespace VerticalSlice.UI
{
    /// <summary>
    /// Controla toda a interface de combate em tempo real (HUD):
    /// barra de vida do jogador, barra de vida do boss com fase atual, indicadores de cooldown/disponibilidade
    /// de Ranged, Dodge e Parry, além de banners de feedback de Parry bem-sucedido e Vulnerabilidade do Boss.
    /// </summary>
    public class CombatHUDController : MonoBehaviour
    {
        [Header("Referências de Gameplay")]
        [Tooltip("Controlador principal do jogador.")]
        [SerializeField] private PlayerStateController player;

        [Tooltip("Controlador principal do boss.")]
        [SerializeField] private BossController boss;

        [Tooltip("Gerenciador de confronto para limpar banners ao reiniciar.")]
        [SerializeField] private CombatEncounterManager encounterManager;

        [Header("HUD — Vida do Jogador")]
        [Tooltip("Imagem de preenchimento (Filled Horizontal) da barra de vida do jogador.")]
        [SerializeField] private UnityEngine.UI.Image playerHealthFill;

        [Tooltip("Texto numérico da vida do jogador (ex.: 100 / 100).")]
        [SerializeField] private TMP_Text playerHealthText;

        [Header("HUD — Boss e Fase Atual")]
        [Tooltip("Imagem de preenchimento (Filled Horizontal) da barra de vida do boss.")]
        [SerializeField] private UnityEngine.UI.Image bossHealthFill;

        [Tooltip("Texto com o nome do boss.")]
        [SerializeField] private TMP_Text bossNameText;

        [Tooltip("Texto com a identificação da fase atual do boss.")]
        [SerializeField] private TMP_Text bossPhaseText;

        [Tooltip("Texto numérico opcional da vida do boss.")]
        [SerializeField] private TMP_Text bossHealthText;

        [Header("HUD — Ferramentas de Combate (Cooldowns)")]
        [Tooltip("Barra de disponibilidade do ataque à distância (Ranged).")]
        [SerializeField] private UnityEngine.UI.Image rangedFill;

        [Tooltip("Rótulo de status do ataque à distância.")]
        [SerializeField] private TMP_Text rangedStatusText;

        [Tooltip("Barra de disponibilidade da esquiva (Dodge).")]
        [SerializeField] private UnityEngine.UI.Image dodgeFill;

        [Tooltip("Rótulo de status da esquiva.")]
        [SerializeField] private TMP_Text dodgeStatusText;

        [Tooltip("Barra de disponibilidade do Parry.")]
        [SerializeField] private UnityEngine.UI.Image parryFill;

        [Tooltip("Rótulo de status do Parry.")]
        [SerializeField] private TMP_Text parryStatusText;

        [Header("HUD — Feedbacks de Combate")]
        [Tooltip("Objeto do banner de feedback exibido ao acertar um Parry.")]
        [SerializeField] private GameObject parrySuccessBanner;

        [Tooltip("Texto do banner de Parry bem-sucedido.")]
        [SerializeField] private TMP_Text parrySuccessText;

        [Tooltip("Duração em segundos em que o banner de Parry permanece visível.")]
        [SerializeField, Min(0.3f)] private float parryBannerDuration = 1.6f;

        [Tooltip("Objeto do banner exibido enquanto o Ponto Fraco do boss está vulnerável.")]
        [SerializeField] private GameObject vulnerabilityBanner;

        [Tooltip("Texto do banner de vulnerabilidade do boss.")]
        [SerializeField] private TMP_Text vulnerabilityText;

        [Header("Paleta de Estados dos Indicadores")]
        [Tooltip("Cor quando a habilidade está pronta para uso.")]
        [SerializeField] private Color readyColor = new Color(0.22f, 0.88f, 0.62f, 1f);

        [Tooltip("Cor enquanto a habilidade está em recarga (cooldown).")]
        [SerializeField] private Color cooldownColor = new Color(0.45f, 0.50f, 0.58f, 0.9f);

        [Tooltip("Cor enquanto a habilidade está ativa no instante atual.")]
        [SerializeField] private Color activeActionColor = new Color(1f, 0.85f, 0.25f, 1f);

        private float _parryBannerTimer;

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Start()
        {
            SubscribeEvents();
            RefreshStaticLabels();
            RefreshHealthBars();
            HideFeedbackBanners();
        }

        private void Update()
        {
            UpdateAbilityIndicators();
            UpdateParryBannerTimer();
            UpdateVulnerabilityBanner();
        }

        /// <summary>Força atualização imediata de todos os textos e barras (útil em testes de UI).</summary>
        public void ForceRefreshAll()
        {
            RefreshStaticLabels();
            RefreshHealthBars();
            UpdateAbilityIndicators();
            UpdateVulnerabilityBanner();
        }

        private void SubscribeEvents()
        {
            UnsubscribeEvents();

            if (player != null)
            {
                if (player.Health != null) player.Health.OnHealthChanged += HandlePlayerHealthChanged;
                if (player.Parry != null) player.Parry.OnParrySucceeded += HandleParrySucceeded;
            }

            if (boss != null)
            {
                if (boss.Health != null) boss.Health.OnHealthChanged += HandleBossHealthChanged;
                boss.OnPhaseChanged += HandleBossPhaseChanged;
            }

            if (encounterManager != null)
            {
                encounterManager.OnEncounterRestarted += HandleEncounterRestarted;
            }
        }

        private void UnsubscribeEvents()
        {
            if (player != null)
            {
                if (player.Health != null) player.Health.OnHealthChanged -= HandlePlayerHealthChanged;
                if (player.Parry != null) player.Parry.OnParrySucceeded -= HandleParrySucceeded;
            }

            if (boss != null)
            {
                if (boss.Health != null) boss.Health.OnHealthChanged -= HandleBossHealthChanged;
                boss.OnPhaseChanged -= HandleBossPhaseChanged;
            }

            if (encounterManager != null)
            {
                encounterManager.OnEncounterRestarted -= HandleEncounterRestarted;
            }
        }

        private void RefreshStaticLabels()
        {
            if (boss != null)
            {
                if (bossNameText != null) bossNameText.text = boss.BossDisplayName;
                if (bossPhaseText != null && boss.CurrentPhase != null)
                {
                    bossPhaseText.text = boss.CurrentPhase.phaseDisplayName;
                }
            }
        }

        private void RefreshHealthBars()
        {
            if (player != null && player.Health != null)
            {
                HandlePlayerHealthChanged(player.Health.CurrentHealth, player.Health.MaxHealth);
            }

            if (boss != null && boss.Health != null)
            {
                HandleBossHealthChanged(boss.Health.CurrentHealth, boss.Health.MaxHealth);
            }
        }

        private void HandlePlayerHealthChanged(float current, float max)
        {
            if (playerHealthFill != null)
            {
                playerHealthFill.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            }

            if (playerHealthText != null)
            {
                playerHealthText.text = $"HP  {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
        }

        private void HandleBossHealthChanged(float current, float max)
        {
            if (bossHealthFill != null)
            {
                bossHealthFill.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            }

            if (bossHealthText != null)
            {
                bossHealthText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
        }

        private void HandleBossPhaseChanged(BossPhaseConfig newPhase)
        {
            if (newPhase == null) return;

            if (bossPhaseText != null)
            {
                bossPhaseText.text = newPhase.phaseDisplayName;
                bossPhaseText.color = newPhase.phaseNumber >= 2
                    ? new Color(1f, 0.55f, 0.25f, 1f)
                    : new Color(0.85f, 0.9f, 0.98f, 1f);
            }
        }

        private void HandleParrySucceeded(DamageInfo info)
        {
            _parryBannerTimer = parryBannerDuration;
            if (parrySuccessBanner != null) parrySuccessBanner.SetActive(true);
            if (parrySuccessText != null) parrySuccessText.text = "PARRY PERFEITO!  BOSS ATORDOADO!";
        }

        private void HandleEncounterRestarted()
        {
            HideFeedbackBanners();
            RefreshStaticLabels();
            RefreshHealthBars();
        }

        private void UpdateAbilityIndicators()
        {
            if (player == null) return;

            // Ranged Cooldown
            if (player.RangedCombat != null)
            {
                UpdateSingleIndicator(
                    rangedFill,
                    rangedStatusText,
                    "RANGED [RMB/K]",
                    player.RangedCombat.ReadinessNormalized,
                    player.RangedCombat.IsReady,
                    player.RangedCombat.IsFiring,
                    player.RangedCombat.CooldownRemaining);
            }

            // Dodge Disponibilidade
            if (player.Dodge != null)
            {
                UpdateSingleIndicator(
                    dodgeFill,
                    dodgeStatusText,
                    "DODGE [SPACE]",
                    player.Dodge.ReadinessNormalized,
                    player.Dodge.IsReady,
                    player.Dodge.IsDodging,
                    player.Dodge.CooldownRemaining);
            }

            // Parry Disponibilidade
            if (player.Parry != null)
            {
                UpdateSingleIndicator(
                    parryFill,
                    parryStatusText,
                    "PARRY [Q/E]",
                    player.Parry.ReadinessNormalized,
                    player.Parry.IsReady,
                    player.Parry.IsParryWindowActive,
                    player.Parry.CooldownRemaining);
            }
        }

        private void UpdateSingleIndicator(
            UnityEngine.UI.Image fillImage,
            TMP_Text label,
            string title,
            float normalizedReadiness,
            bool isReady,
            bool isActive,
            float cooldownRemaining)
        {
            if (fillImage != null)
            {
                fillImage.fillAmount = isActive ? 1f : Mathf.Clamp01(normalizedReadiness);
                fillImage.color = isActive ? activeActionColor : (isReady ? readyColor : cooldownColor);
            }

            if (label != null)
            {
                if (isActive) label.text = $"{title}  •  ATIVO";
                else if (isReady) label.text = $"{title}  •  PRONTO";
                else label.text = $"{title}  •  {cooldownRemaining:0.0}s";
            }
        }

        private void UpdateParryBannerTimer()
        {
            if (_parryBannerTimer <= 0f) return;

            _parryBannerTimer -= Time.deltaTime;
            if (_parryBannerTimer <= 0f && parrySuccessBanner != null)
            {
                parrySuccessBanner.SetActive(false);
            }
        }

        private void UpdateVulnerabilityBanner()
        {
            if (vulnerabilityBanner == null || boss == null || boss.WeakPoint == null) return;

            bool exposed = boss.WeakPoint.IsExposed && boss.CurrentState != BossState.Dead;
            if (vulnerabilityBanner.activeSelf != exposed)
            {
                vulnerabilityBanner.SetActive(exposed);
            }

            if (exposed && vulnerabilityText != null)
            {
                vulnerabilityText.text = $"PONTO FRACO EXPOSTO!  ({boss.WeakPoint.RemainingDuration:0.0}s)";
            }
        }

        private void HideFeedbackBanners()
        {
            _parryBannerTimer = 0f;
            if (parrySuccessBanner != null) parrySuccessBanner.SetActive(false);
            if (vulnerabilityBanner != null) vulnerabilityBanner.SetActive(false);
        }
    }
}
