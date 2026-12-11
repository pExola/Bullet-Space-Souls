using UnityEngine;

namespace VerticalSlice.Player
{
    /// <summary>
    /// Controla a movimentação top-down em 8 direções do jogador usando <see cref="Rigidbody2D"/>
    /// com gravidade zerada localmente, normalização diagonal, aceleração opcional e orientação visual.
    /// Funciona de forma desacoplada dos sistemas de ataque.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Velocidade e Aceleração")]
        [Tooltip("Velocidade máxima de deslocamento em unidades Unity por segundo (m/s).")]
        [SerializeField, Min(0.5f)] private float moveSpeed = 7.5f;

        [Tooltip("Quando ativado, aplica aceleração e desaceleração suaves em vez de troca instantânea de velocidade.")]
        [SerializeField] private bool useAcceleration = true;

        [Tooltip("Taxa de aceleração até atingir a velocidade máxima (unidades/s²).")]
        [SerializeField, Min(1f)] private float acceleration = 55f;

        [Tooltip("Taxa de desaceleração ao soltar o direcional (unidades/s²).")]
        [SerializeField, Min(1f)] private float deceleration = 65f;

        [Header("Orientação Visual")]
        [Tooltip("Transform do indicador de direção/mira que rotaciona para apontar para onde o jogador olha.")]
        [SerializeField] private Transform orientationPivot;

        [Tooltip("Se verdadeiro, orienta o pivô pela mira; se falso, orienta pela última direção de movimento.")]
        [SerializeField] private bool orientTowardsAim = true;

        /// <summary>Velocidade atual aplicada ao Rigidbody2D.</summary>
        public Vector2 CurrentVelocity => _rb != null ? _rb.linearVelocity : Vector2.zero;

        /// <summary>Última direção de movimento normalizada válida (usada como fallback em esquivas e mira).</summary>
        public Vector2 LastMoveDirection { get; private set; } = Vector2.up;

        /// <summary>Direção atual para onde o personagem está orientado.</summary>
        public Vector2 FacingDirection { get; private set; } = Vector2.up;

        /// <summary>Verdadeiro quando o jogador possui comando direcional ativo.</summary>
        public bool IsMoving => _desiredMoveInput.sqrMagnitude > 0.01f;

        private Rigidbody2D _rb;
        private Vector2 _desiredMoveInput;
        private Vector2 _desiredAimDirection = Vector2.up;
        private float _speedMultiplier = 1f;
        private bool _movementLocked;
        private bool _velocityOverridden;
        private Vector2 _overrideVelocity;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            ConfigureRigidbodyForTopDown();
        }

        private void FixedUpdate()
        {
            if (_rb == null) return;

            // Durante uma esquiva (Dodge), a velocidade sobrescrita tem prioridade absoluta.
            if (_velocityOverridden)
            {
                _rb.linearVelocity = _overrideVelocity;
                return;
            }

            if (_movementLocked)
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            // Normaliza a entrada diagonal para garantir que mover em 45° não seja ~41% mais rápido.
            Vector2 normalizedInput = _desiredMoveInput.sqrMagnitude > 1f
                ? _desiredMoveInput.normalized
                : _desiredMoveInput;

            Vector2 targetVelocity = normalizedInput * (moveSpeed * _speedMultiplier);

            if (useAcceleration)
            {
                float rate = normalizedInput.sqrMagnitude > 0.001f ? acceleration : deceleration;
                _rb.linearVelocity = Vector2.MoveTowards(_rb.linearVelocity, targetVelocity, rate * Time.fixedDeltaTime);
            }
            else
            {
                _rb.linearVelocity = targetVelocity;
            }
        }

        /// <summary>
        /// Atualiza o vetor de movimento e a direção de mira vindos do controlador de estado/input.
        /// </summary>
        /// <param name="rawMoveInput">Vetor direcional bruto do jogador.</param>
        /// <param name="aimDirection">Direção normalizada da mira.</param>
        public void SetInputs(Vector2 rawMoveInput, Vector2 aimDirection)
        {
            _desiredMoveInput = rawMoveInput;

            if (rawMoveInput.sqrMagnitude > 0.01f)
            {
                LastMoveDirection = rawMoveInput.normalized;
            }

            if (aimDirection.sqrMagnitude > 0.001f)
            {
                _desiredAimDirection = aimDirection.normalized;
            }

            UpdateOrientation();
        }

        /// <summary>
        /// Aplica um multiplicador temporário de velocidade (ex.: reduzir velocidade durante ataque ou parry).
        /// </summary>
        public void SetSpeedMultiplier(float multiplier)
        {
            _speedMultiplier = Mathf.Clamp(multiplier, 0f, 3f);
        }

        /// <summary>Bloqueia ou libera a movimentação comum do jogador (ex.: morte ou stun).</summary>
        public void SetMovementLocked(bool locked)
        {
            _movementLocked = locked;
            if (locked && _rb != null && !_velocityOverridden)
            {
                _rb.linearVelocity = Vector2.zero;
            }
        }

        /// <summary>
        /// Sobrescreve diretamente a velocidade física (utilizado pelo <see cref="PlayerDodge"/>).
        /// </summary>
        public void SetVelocityOverride(bool active, Vector2 velocity = default)
        {
            _velocityOverridden = active;
            _overrideVelocity = velocity;
            if (active && _rb != null)
            {
                _rb.linearVelocity = velocity;
            }
        }

        /// <summary>Interrompe imediatamente qualquer velocidade residual do corpo físico.</summary>
        public void StopImmediately()
        {
            _desiredMoveInput = Vector2.zero;
            _velocityOverridden = false;
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }
        }

        /// <summary>Configura o pivô visual de orientação via código ou setup de cena.</summary>
        public void SetOrientationPivot(Transform pivot)
        {
            orientationPivot = pivot;
        }

        /// <summary>
        /// Garante que o Rigidbody2D esteja configurado para Top-Down 2D sem alterar a gravidade global do projeto.
        /// </summary>
        private void ConfigureRigidbodyForTopDown()
        {
            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.gravityScale = 0f;
            _rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        /// <summary>
        /// Rotaciona o indicador visual do personagem para refletir a direção de mira ou deslocamento.
        /// </summary>
        private void UpdateOrientation()
        {
            FacingDirection = orientTowardsAim ? _desiredAimDirection : LastMoveDirection;

            if (orientationPivot != null && FacingDirection.sqrMagnitude > 0.001f)
            {
                float angle = Mathf.Atan2(FacingDirection.y, FacingDirection.x) * Mathf.Rad2Deg - 90f;
                orientationPivot.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }
}
