using System;
using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.Player
{
    /// <summary>
    /// Sistema de esquiva (Dodge) do jogador.
    /// Separa explicitamente a duração total do movimento da duração da janela de invulnerabilidade (i-frames),
    /// impede esquivas consecutivas ignorando o cooldown e permite controle de interrupções no Inspector.
    /// </summary>
    public class PlayerDodge : MonoBehaviour
    {
        private const string InvulnerabilitySourceId = "PlayerDodge";

        [Header("Movimento da Esquiva")]
        [Tooltip("Distância alvo percorrida durante a esquiva em unidades Unity (usada quando deriveSpeedFromDistance está ativo).")]
        [SerializeField, Min(0.5f)] private float dodgeDistance = 4.2f;

        [Tooltip("Duração total do deslocamento da esquiva em segundos.")]
        [SerializeField, Min(0.05f)] private float dodgeDuration = 0.24f;

        [Tooltip("Se verdadeiro, calcula a velocidade automaticamente como (dodgeDistance / dodgeDuration). Se falso, usa dodgeSpeed.")]
        [SerializeField] private bool deriveSpeedFromDistance = true;

        [Tooltip("Velocidade manual da esquiva em unidades/s (usada apenas se deriveSpeedFromDistance estiver desmarcado).")]
        [SerializeField, Min(1f)] private float dodgeSpeed = 17.5f;

        [Header("Invulnerabilidade (Separada da Duração)")]
        [Tooltip("Atraso em segundos após o início da esquiva para ativar os i-frames (0 = imediato).")]
        [SerializeField, Min(0f)] private float invulnerabilityStartDelay = 0f;

        [Tooltip("Duração em segundos da janela de invulnerabilidade. Independente de dodgeDuration.")]
        [SerializeField, Min(0f)] private float invulnerabilityDuration = 0.18f;

        [Header("Cooldown e Interrupções")]
        [Tooltip("Tempo de recarga em segundos contado a partir do término da esquiva.")]
        [SerializeField, Min(0.05f)] private float dodgeCooldown = 0.85f;

        [Tooltip("Permite cancelar ataques melee ou recuperação ranged para esquivar imediatamente.")]
        [SerializeField] private bool canCancelAttacks = true;

        [Tooltip("Permite cancelar uma tentativa de parry para esquivar.")]
        [SerializeField] private bool canCancelParry = false;

        [Header("Dependências")]
        [Tooltip("Componente de vida que receberá a sinalização de invulnerabilidade.")]
        [SerializeField] private HealthSystem healthSystem;

        [Tooltip("Componente de movimentação cuja velocidade será sobrescrita durante o dodge.")]
        [SerializeField] private PlayerMovement playerMovement;

        /// <summary>Verdadeiro enquanto o jogador está executando o deslocamento da esquiva.</summary>
        public bool IsDodging { get; private set; }

        /// <summary>Verdadeiro exclusivamente durante a janela de invulnerabilidade da esquiva.</summary>
        public bool IsInvulnerabilityWindowActive { get; private set; }

        /// <summary>Verdadeiro quando o jogador não está esquivando e o cooldown chegou a zero.</summary>
        public bool IsReady => !IsDodging && _cooldownTimer <= 0f;

        /// <summary>Tempo restante de cooldown em segundos.</summary>
        public float CooldownRemaining => _cooldownTimer;

        /// <summary>Duração configurada do cooldown.</summary>
        public float CooldownDuration => dodgeCooldown;

        /// <summary>Progresso normalizado de disponibilidade (1 = disponível).</summary>
        public float ReadinessNormalized => IsDodging
            ? 0f
            : (dodgeCooldown > 0f ? 1f - Mathf.Clamp01(_cooldownTimer / dodgeCooldown) : 1f);

        /// <summary>Indica se a esquiva pode interromper ataques do jogador.</summary>
        public bool CanCancelAttacks => canCancelAttacks;

        /// <summary>Indica se a esquiva pode interromper uma janela de parry.</summary>
        public bool CanCancelParry => canCancelParry;

        /// <summary>Velocidade efetiva utilizada durante o deslocamento da esquiva.</summary>
        public float EffectiveDodgeSpeed => deriveSpeedFromDistance && dodgeDuration > 0.001f
            ? dodgeDistance / dodgeDuration
            : dodgeSpeed;

        /// <summary>Disparado ao iniciar a esquiva. Parâmetro: direção normalizada da esquiva.</summary>
        public event Action<Vector2> OnDodgeStarted;

        /// <summary>Disparado quando a esquiva termina.</summary>
        public event Action OnDodgeEnded;

        private float _elapsedDodgeTime;
        private float _cooldownTimer;
        private Vector2 _dodgeDirection = Vector2.up;

        private void Awake()
        {
            if (healthSystem == null) healthSystem = GetComponent<HealthSystem>();
            if (playerMovement == null) playerMovement = GetComponent<PlayerMovement>();
        }

        private void Update()
        {
            if (!IsDodging)
            {
                if (_cooldownTimer > 0f)
                {
                    _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.deltaTime);
                }
                return;
            }

            _elapsedDodgeTime += Time.deltaTime;

            // Atualiza a janela de invulnerabilidade de forma independente da duração do movimento.
            bool shouldBeInvulnerable =
                invulnerabilityDuration > 0f &&
                _elapsedDodgeTime >= invulnerabilityStartDelay &&
                _elapsedDodgeTime < (invulnerabilityStartDelay + invulnerabilityDuration);

            SetInvulnerabilityState(shouldBeInvulnerable);

            // Mantém a velocidade constante durante toda a duração do deslocamento.
            if (playerMovement != null)
            {
                playerMovement.SetVelocityOverride(true, _dodgeDirection * EffectiveDodgeSpeed);
            }

            if (_elapsedDodgeTime >= dodgeDuration)
            {
                EndDodge();
            }
        }

        /// <summary>
        /// Tenta iniciar uma esquiva na direção especificada.
        /// Impede novas esquivas enquanto já estiver esquivando ou com cooldown ativo.
        /// </summary>
        /// <param name="direction">Direção desejada (normalmente o vetor de movimento ou a mira).</param>
        /// <returns>Verdadeiro se a esquiva começou.</returns>
        public bool TryStartDodge(Vector2 direction)
        {
            if (!IsReady)
            {
                return false;
            }

            _dodgeDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.up;
            _elapsedDodgeTime = 0f;
            IsDodging = true;

            bool immediateInvuln = invulnerabilityDuration > 0f && invulnerabilityStartDelay <= 0f;
            SetInvulnerabilityState(immediateInvuln);

            if (playerMovement != null)
            {
                playerMovement.SetVelocityOverride(true, _dodgeDirection * EffectiveDodgeSpeed);
            }

            OnDodgeStarted?.Invoke(_dodgeDirection);
            return true;
        }

        /// <summary>Interrompe a esquiva imediatamente (ex.: reinício de cena ou morte).</summary>
        public void CancelDodge()
        {
            if (!IsDodging && !IsInvulnerabilityWindowActive) return;

            IsDodging = false;
            SetInvulnerabilityState(false);

            if (playerMovement != null)
            {
                playerMovement.SetVelocityOverride(false);
            }
        }

        /// <summary>Reseta cooldown e estados ao reiniciar o confronto.</summary>
        public void ResetState()
        {
            CancelDodge();
            _cooldownTimer = 0f;
            _elapsedDodgeTime = 0f;
        }

        private void EndDodge()
        {
            IsDodging = false;
            SetInvulnerabilityState(false);
            _cooldownTimer = dodgeCooldown;

            if (playerMovement != null)
            {
                playerMovement.SetVelocityOverride(false);
            }

            OnDodgeEnded?.Invoke();
        }

        private void SetInvulnerabilityState(bool active)
        {
            if (IsInvulnerabilityWindowActive == active) return;

            IsInvulnerabilityWindowActive = active;
            if (healthSystem != null)
            {
                healthSystem.SetExternalInvulnerability(InvulnerabilitySourceId, active);
            }
        }
    }
}
