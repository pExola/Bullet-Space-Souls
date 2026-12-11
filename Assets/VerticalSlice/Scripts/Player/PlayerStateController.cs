using System;
using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.Player
{
    /// <summary>
    /// Estados de alto nível do jogador usados para coordenar prioridades entre movimentação e combate.
    /// </summary>
    public enum PlayerActionState
    {
        Idle = 0,
        Moving = 1,
        MeleeAttacking = 2,
        RangedAttacking = 3,
        Dodging = 4,
        Parrying = 5,
        Dead = 6
    }

    /// <summary>
    /// Orquestrador central do jogador.
    /// Conecta os comandos recebidos pelo <see cref="PlayerInputReader"/> aos subsistemas independentes
    /// (<see cref="PlayerMovement"/>, <see cref="PlayerMeleeCombat"/>, <see cref="PlayerRangedCombat"/>,
    /// <see cref="PlayerDodge"/>, <see cref="PlayerParry"/> e <see cref="HealthSystem"/>) e atualiza
    /// o feedback visual provisório de estado.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [RequireComponent(typeof(PlayerMovement))]
    [RequireComponent(typeof(PlayerMeleeCombat))]
    [RequireComponent(typeof(PlayerRangedCombat))]
    [RequireComponent(typeof(PlayerDodge))]
    [RequireComponent(typeof(PlayerParry))]
    [RequireComponent(typeof(HealthSystem))]
    public class PlayerStateController : MonoBehaviour
    {
        [Header("Referências Visuais Provisórias")]
        [Tooltip("SpriteRenderer principal do corpo do jogador para indicar estados (normal, dodge, dano, morto).")]
        [SerializeField] private SpriteRenderer bodyRenderer;

        [Tooltip("Cor padrão do jogador em combate.")]
        [SerializeField] private Color defaultColor = new Color(0.2f, 0.72f, 1f, 1f);

        [Tooltip("Cor do jogador durante a janela de invulnerabilidade (i-frames) da esquiva.")]
        [SerializeField] private Color dodgeInvulnerableColor = new Color(0.75f, 0.96f, 1f, 0.45f);

        [Tooltip("Cor do jogador no fim da esquiva quando os i-frames já terminaram.")]
        [SerializeField] private Color dodgeVulnerableColor = new Color(0.15f, 0.45f, 0.75f, 0.85f);

        [Tooltip("Cor breve quando o jogador sofre dano.")]
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.25f, 0.25f, 1f);

        [Tooltip("Cor do jogador quando derrotado.")]
        [SerializeField] private Color deadColor = new Color(0.35f, 0.35f, 0.4f, 0.7f);

        [Tooltip("Duração em segundos do flash de dano sofrido.")]
        [SerializeField, Min(0.02f)] private float hitFlashDuration = 0.14f;

        /// <summary>Estado atual do jogador.</summary>
        public PlayerActionState CurrentState { get; private set; } = PlayerActionState.Idle;

        /// <summary>Acesso direto aos subsistemas do jogador para integração com HUD e gerenciador de confronto.</summary>
        public PlayerInputReader InputReader { get; private set; }
        public PlayerMovement Movement { get; private set; }
        public PlayerMeleeCombat MeleeCombat { get; private set; }
        public PlayerRangedCombat RangedCombat { get; private set; }
        public PlayerDodge Dodge { get; private set; }
        public PlayerParry Parry { get; private set; }
        public HealthSystem Health { get; private set; }

        /// <summary>Disparado quando o jogador aciona o comando de reinicialização.</summary>
        public event Action OnRestartRequested;

        private float _hitFlashTimer;
        private bool _combatControlsEnabled = true;

        private void Awake()
        {
            InputReader = GetComponent<PlayerInputReader>();
            Movement = GetComponent<PlayerMovement>();
            MeleeCombat = GetComponent<PlayerMeleeCombat>();
            RangedCombat = GetComponent<PlayerRangedCombat>();
            Dodge = GetComponent<PlayerDodge>();
            Parry = GetComponent<PlayerParry>();
            Health = GetComponent<HealthSystem>();

            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        private void OnEnable()
        {
            if (InputReader != null)
            {
                InputReader.OnMeleePressed += HandleMeleeInput;
                InputReader.OnRangedPressed += HandleRangedInput;
                InputReader.OnDodgePressed += HandleDodgeInput;
                InputReader.OnParryPressed += HandleParryInput;
                InputReader.OnRestartPressed += HandleRestartInput;
            }

            if (Health != null)
            {
                Health.OnDamaged += HandleDamaged;
                Health.OnDied += HandleDied;
                Health.OnHealthReset += HandleHealthReset;
            }
        }

        private void OnDisable()
        {
            if (InputReader != null)
            {
                InputReader.OnMeleePressed -= HandleMeleeInput;
                InputReader.OnRangedPressed -= HandleRangedInput;
                InputReader.OnDodgePressed -= HandleDodgeInput;
                InputReader.OnParryPressed -= HandleParryInput;
                InputReader.OnRestartPressed -= HandleRestartInput;
            }

            if (Health != null)
            {
                Health.OnDamaged -= HandleDamaged;
                Health.OnDied -= HandleDied;
                Health.OnHealthReset -= HandleHealthReset;
            }
        }

        private void Update()
        {
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - Time.deltaTime);
            }

            UpdateStateAndMovement();
            UpdateVisualFeedback();
        }

        /// <summary>
        /// Permite ao gerenciador do confronto bloquear ou liberar comandos de combate
        /// (ex.: tela de vitória/derrota mantendo o botão de Restart ativo).
        /// </summary>
        public void SetCombatControlsEnabled(bool enabled)
        {
            _combatControlsEnabled = enabled;
            if (!enabled)
            {
                Movement?.SetMovementLocked(true);
                Movement?.StopImmediately();
            }
            else if (Health != null && Health.IsAlive)
            {
                Movement?.SetMovementLocked(false);
            }
        }

        /// <summary>
        /// Reposiciona o jogador e restaura todos os subsistemas para o estado inicial do confronto.
        /// </summary>
        public void ResetPlayer(Vector3 spawnPosition)
        {
            transform.position = spawnPosition;
            _combatControlsEnabled = true;
            _hitFlashTimer = 0f;

            MeleeCombat?.ResetState();
            RangedCombat?.ResetState();
            Dodge?.ResetState();
            Parry?.ResetState();
            Movement?.SetMovementLocked(false);
            Movement?.StopImmediately();
            Health?.ResetHealth();
            Physics2D.SyncTransforms();

            CurrentState = PlayerActionState.Idle;
            UpdateVisualFeedback();
        }

        /// <summary>Atribui o SpriteRenderer principal via código/setup de cena.</summary>
        public void SetBodyRenderer(SpriteRenderer renderer)
        {
            bodyRenderer = renderer;
            UpdateVisualFeedback();
        }

        private void HandleMeleeInput()
        {
            if (!CanAcceptCombatInput()) return;
            if (Dodge.IsDodging || Parry.IsBusy) return;

            MeleeCombat.TryAttack(InputReader.AimDirection);
        }

        private void HandleRangedInput()
        {
            if (!CanAcceptCombatInput()) return;
            if (Dodge.IsDodging || Parry.IsBusy || MeleeCombat.IsAttacking) return;

            RangedCombat.TryFire(InputReader.AimDirection);
        }

        private void HandleDodgeInput()
        {
            if (!CanAcceptCombatInput()) return;

            // Respeita as configurações de interrupção do sistema de Dodge.
            if (MeleeCombat.IsAttacking)
            {
                if (!Dodge.CanCancelAttacks) return;
                MeleeCombat.CancelAttack();
            }

            if (RangedCombat.IsFiring)
            {
                if (!Dodge.CanCancelAttacks) return;
                RangedCombat.CancelRecovery();
            }

            if (Parry.IsBusy)
            {
                if (!Dodge.CanCancelParry) return;
                Parry.CancelParry();
            }

            // Esquiva prioriza a direção atual de movimento; se o jogador estiver parado, usa a direção da mira.
            Vector2 dodgeDir = InputReader.MoveInput.sqrMagnitude > 0.01f
                ? InputReader.MoveInput.normalized
                : InputReader.AimDirection;

            Dodge.TryStartDodge(dodgeDir);
        }

        private void HandleParryInput()
        {
            if (!CanAcceptCombatInput()) return;
            if (Dodge.IsDodging || MeleeCombat.IsAttacking) return;

            Parry.TryStartParry();
        }

        private void HandleRestartInput()
        {
            OnRestartRequested?.Invoke();
        }

        private void HandleDamaged(DamageInfo info, float finalDamage)
        {
            _hitFlashTimer = hitFlashDuration;
        }

        private void HandleDied()
        {
            CurrentState = PlayerActionState.Dead;
            MeleeCombat?.CancelAttack();
            RangedCombat?.CancelRecovery();
            Dodge?.CancelDodge();
            Parry?.CancelParry();
            Movement?.SetMovementLocked(true);
            Movement?.StopImmediately();
            UpdateVisualFeedback();
        }

        private void HandleHealthReset()
        {
            CurrentState = PlayerActionState.Idle;
            Movement?.SetMovementLocked(false);
            UpdateVisualFeedback();
        }

        private bool CanAcceptCombatInput()
        {
            return _combatControlsEnabled && Health != null && Health.IsAlive;
        }

        /// <summary>
        /// Sincroniza o estado lógico atual do jogador e aplica o multiplicador de velocidade
        /// correspondente ao subsistema de movimentação.
        /// </summary>
        private void UpdateStateAndMovement()
        {
            if (Health == null || !Health.IsAlive)
            {
                CurrentState = PlayerActionState.Dead;
                return;
            }

            if (!_combatControlsEnabled)
            {
                CurrentState = PlayerActionState.Idle;
                return;
            }

            Movement.SetInputs(InputReader.MoveInput, InputReader.AimDirection);

            if (Dodge.IsDodging)
            {
                CurrentState = PlayerActionState.Dodging;
                Movement.SetSpeedMultiplier(1f);
            }
            else if (Parry.IsBusy)
            {
                CurrentState = PlayerActionState.Parrying;
                Movement.SetSpeedMultiplier(Parry.MoveSpeedMultiplierDuringParry);
            }
            else if (MeleeCombat.IsAttacking)
            {
                CurrentState = PlayerActionState.MeleeAttacking;
                Movement.SetSpeedMultiplier(MeleeCombat.MoveSpeedMultiplierDuringAttack);
            }
            else if (RangedCombat.IsFiring)
            {
                CurrentState = PlayerActionState.RangedAttacking;
                Movement.SetSpeedMultiplier(RangedCombat.MoveSpeedMultiplierDuringFire);
            }
            else
            {
                CurrentState = Movement.IsMoving ? PlayerActionState.Moving : PlayerActionState.Idle;
                Movement.SetSpeedMultiplier(1f);
            }
        }

        private void UpdateVisualFeedback()
        {
            if (bodyRenderer == null) return;

            if (CurrentState == PlayerActionState.Dead)
            {
                bodyRenderer.color = deadColor;
                return;
            }

            if (_hitFlashTimer > 0f)
            {
                bodyRenderer.color = hitFlashColor;
                return;
            }

            if (Dodge != null && Dodge.IsDodging)
            {
                bodyRenderer.color = Dodge.IsInvulnerabilityWindowActive
                    ? dodgeInvulnerableColor
                    : dodgeVulnerableColor;
                return;
            }

            bodyRenderer.color = defaultColor;
        }
    }
}
