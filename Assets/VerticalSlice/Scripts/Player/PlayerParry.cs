using System;
using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.Player
{
    /// <summary>
    /// Sistema de defesa por precisão temporal (Parry) do jogador.
    /// Implementa <see cref="IDamageInterceptor"/> para interceptar ataques marcados como aparáveis
    /// no <see cref="DamageSystem"/>, provocar stagger/interrupção no atacante e diferenciar
    /// claramente sucesso, falha temporal e golpes não aparáveis.
    /// </summary>
    public class PlayerParry : MonoBehaviour, IDamageInterceptor
    {
        [Header("Janela de Precisão e Cooldown")]
        [Tooltip("Duração em segundos em que o parry aceita aparar golpes aparáveis.")]
        [SerializeField, Min(0.05f)] private float parryWindowDuration = 0.28f;

        [Tooltip("Tempo de recuperação após um parry malsucedido (punição por errar o timing).")]
        [SerializeField, Min(0f)] private float failedRecoveryDuration = 0.25f;

        [Tooltip("Cooldown completo em segundos após um parry malsucedido.")]
        [SerializeField, Min(0.1f)] private float failedParryCooldown = 1.15f;

        [Tooltip("Cooldown reduzido em segundos após um parry bem-sucedido.")]
        [SerializeField, Min(0f)] private float successParryCooldown = 0.25f;

        [Header("Consequências do Parry Bem-Sucedido")]
        [Tooltip("Duração de stagger (interrupção) enviada ao boss/atacante quando o golpe é aparado.")]
        [SerializeField, Min(0.2f)] private float bossStaggerDuration = 2.2f;

        [Tooltip("Breve proteção em segundos após aparar para evitar dano residual no mesmo golpe (não é invulnerabilidade permanente).")]
        [SerializeField, Min(0f)] private float postParryBriefProtection = 0.25f;

        [Tooltip("Multiplicador de velocidade de movimento enquanto a postura de parry está ativa.")]
        [SerializeField, Range(0f, 1f)] private float moveSpeedMultiplierDuringParry = 0.2f;

        [Header("Dependências e Feedback Visual Provisório")]
        [Tooltip("HealthSystem do jogador usado apenas para conceder a breve proteção pós-parry bem-sucedido.")]
        [SerializeField] private HealthSystem healthSystem;

        [Tooltip("SpriteRenderer circular provisório em volta do jogador para comunicar janela ativa, sucesso e falha.")]
        [SerializeField] private SpriteRenderer parryVisualRenderer;

        [Tooltip("Cor do anel/escudo durante a janela ativa de parry.")]
        [SerializeField] private Color activeWindowColor = new Color(1f, 0.85f, 0.2f, 0.55f);

        [Tooltip("Cor vibrante exibida brevemente em um parry bem-sucedido.")]
        [SerializeField] private Color successFlashColor = new Color(0.25f, 1f, 0.55f, 0.85f);

        [Tooltip("Cor opaca exibida brevemente quando a janela expira sem aparar (parry malsucedido).")]
        [SerializeField] private Color failedFlashColor = new Color(0.9f, 0.25f, 0.25f, 0.35f);

        [Tooltip("Duração do feedback visual de sucesso ou falha após o encerramento da janela.")]
        [SerializeField, Min(0.05f)] private float resultFlashDuration = 0.22f;

        /// <summary>Verdadeiro apenas durante a janela ativa capaz de aparar ataques.</summary>
        public bool IsParryWindowActive { get; private set; }

        /// <summary>Verdadeiro durante a janela ativa ou recuperação de falha.</summary>
        public bool IsBusy => IsParryWindowActive || _failedRecoveryTimer > 0f;

        /// <summary>Verdadeiro quando o parry está fora de execução e com cooldown zerado.</summary>
        public bool IsReady => !IsBusy && _cooldownTimer <= 0f;

        /// <summary>Tempo restante de cooldown em segundos.</summary>
        public float CooldownRemaining => _cooldownTimer;

        /// <summary>Duração de referência do último cooldown aplicado.</summary>
        public float CurrentCooldownDuration => _lastAppliedCooldown > 0f ? _lastAppliedCooldown : failedParryCooldown;

        /// <summary>Progresso normalizado de disponibilidade para a HUD (1 = disponível).</summary>
        public float ReadinessNormalized => IsBusy
            ? 0f
            : (CurrentCooldownDuration > 0f ? 1f - Mathf.Clamp01(_cooldownTimer / CurrentCooldownDuration) : 1f);

        /// <summary>Multiplicador de velocidade de movimento durante a postura de parry.</summary>
        public float MoveSpeedMultiplierDuringParry => moveSpeedMultiplierDuringParry;

        /// <summary>Disparado ao abrir a janela de parry.</summary>
        public event Action OnParryStarted;

        /// <summary>Disparado quando um ataque aparável é interceptado com sucesso.</summary>
        public event Action<DamageInfo> OnParrySucceeded;

        /// <summary>Disparado quando a janela expira sem aparar ou quando um golpe não aparável atinge o jogador.</summary>
        public event Action OnParryFailed;

        private float _windowTimer;
        private float _failedRecoveryTimer;
        private float _cooldownTimer;
        private float _lastAppliedCooldown;
        private float _flashTimer;

        private void Awake()
        {
            if (healthSystem == null) healthSystem = GetComponent<HealthSystem>();
            SetVisual(false, activeWindowColor);
        }

        private void Update()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.deltaTime);
            }

            if (_failedRecoveryTimer > 0f)
            {
                _failedRecoveryTimer = Mathf.Max(0f, _failedRecoveryTimer - Time.deltaTime);
            }

            if (IsParryWindowActive)
            {
                _windowTimer -= Time.deltaTime;
                if (_windowTimer <= 0f)
                {
                    TriggerParryFailure();
                }
            }
            else if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f)
                {
                    SetVisual(false, activeWindowColor);
                }
            }
        }

        /// <summary>
        /// Tenta ativar a janela temporal de parry.
        /// </summary>
        /// <returns>Verdadeiro se a janela de parry foi iniciada.</returns>
        public bool TryStartParry()
        {
            if (!IsReady)
            {
                return false;
            }

            IsParryWindowActive = true;
            _windowTimer = parryWindowDuration;
            _flashTimer = 0f;

            SetVisual(true, activeWindowColor);
            OnParryStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// Chamado automaticamente pelo <see cref="DamageSystem"/> antes da aplicação de dano ao jogador.
        /// Apenas ataques explicitamente configurados com <see cref="DamageInfo.IsParryable"/> verdadeiro
        /// podem ser aparados.
        /// </summary>
        public bool TryInterceptDamage(DamageInfo info, out DamageResult result)
        {
            result = default;

            if (!IsParryWindowActive)
            {
                return false;
            }

            // Ataques NÃO aparáveis furam a postura de parry, encerram a janela como falha e causam dano normalmente.
            if (!info.IsParryable)
            {
                TriggerParryFailure();
                return false;
            }

            // Verifica se o atacante ainda aceita parry (se houver referência IParryable).
            if (info.ParrySource != null && !info.ParrySource.CanBeParried)
            {
                TriggerParryFailure();
                return false;
            }

            // Parry bem-sucedido!
            IsParryWindowActive = false;
            _windowTimer = 0f;
            _failedRecoveryTimer = 0f;
            _lastAppliedCooldown = successParryCooldown;
            _cooldownTimer = successParryCooldown;

            if (healthSystem != null && postParryBriefProtection > 0f)
            {
                healthSystem.GrantTimedInvulnerability(postParryBriefProtection);
            }

            // Notifica o atacante para interromper o ataque e entrar em Stagger.
            info.ParrySource?.OnParried(gameObject, bossStaggerDuration);

            SetVisual(true, successFlashColor);
            _flashTimer = resultFlashDuration;

            result = new DamageResult
            {
                DamageApplied = false,
                FinalDamage = 0f,
                WasParried = true
            };

            OnParrySucceeded?.Invoke(info);
            return true;
        }

        /// <summary>Cancela imediatamente a postura de parry (ex.: morte ou reinício).</summary>
        public void CancelParry()
        {
            IsParryWindowActive = false;
            _windowTimer = 0f;
            _failedRecoveryTimer = 0f;
            _flashTimer = 0f;
            SetVisual(false, activeWindowColor);
        }

        /// <summary>Restaura todos os temporizadores ao reiniciar o confronto.</summary>
        public void ResetState()
        {
            CancelParry();
            _cooldownTimer = 0f;
        }

        /// <summary>Atribui o SpriteRenderer provisório via código/setup de cena.</summary>
        public void SetParryVisual(SpriteRenderer renderer)
        {
            parryVisualRenderer = renderer;
            SetVisual(false, activeWindowColor);
        }

        /// <summary>
        /// Processa o resultado de parry malsucedido: fecha a janela, aplica recuperação,
        /// aplica cooldown completo e exibe feedback visual de falha.
        /// </summary>
        private void TriggerParryFailure()
        {
            IsParryWindowActive = false;
            _windowTimer = 0f;
            _failedRecoveryTimer = failedRecoveryDuration;
            _lastAppliedCooldown = failedParryCooldown;
            _cooldownTimer = failedParryCooldown;

            SetVisual(true, failedFlashColor);
            _flashTimer = resultFlashDuration;

            OnParryFailed?.Invoke();
        }

        private void SetVisual(bool visible, Color color)
        {
            if (parryVisualRenderer == null) return;
            parryVisualRenderer.enabled = visible;
            parryVisualRenderer.color = color;
        }
    }
}
