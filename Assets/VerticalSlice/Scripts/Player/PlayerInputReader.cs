using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VerticalSlice.Player
{
    /// <summary>
    /// Responsável exclusivamente por ler e interpretar os comandos do jogador usando o
    /// Unity Input System (<see cref="InputActionAsset"/>).
    /// Separa a captura de entrada da execução das mecânicas de combate e movimentação.
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        [Header("Configuração do Input System")]
        [Tooltip("Asset de ações de entrada configurável no Editor (VerticalSlice_InputActions).")]
        [SerializeField] private InputActionAsset inputActions;

        [Tooltip("Nome do Action Map principal de combate dentro do InputActionAsset.")]
        [SerializeField] private string combatActionMapName = "Combat";

        [Header("Nomes das Ações")]
        [Tooltip("Ação Vector2 de movimentação em 8 direções.")]
        [SerializeField] private string moveActionName = "Move";

        [Tooltip("Ação Vector2 de mira (posição do mouse ou analógico direito).")]
        [SerializeField] private string aimActionName = "Aim";

        [Tooltip("Ação de botão para ataque corpo a corpo (Melee).")]
        [SerializeField] private string meleeActionName = "MeleeAttack";

        [Tooltip("Ação de botão para ataque à distância (Ranged).")]
        [SerializeField] private string rangedActionName = "RangedAttack";

        [Tooltip("Ação de botão para esquiva (Dodge).")]
        [SerializeField] private string dodgeActionName = "Dodge";

        [Tooltip("Ação de botão para defesa precisa (Parry).")]
        [SerializeField] private string parryActionName = "Parry";

        [Tooltip("Ação de botão para reiniciar o confronto.")]
        [SerializeField] private string restartActionName = "Restart";

        [Header("Configuração de Mira")]
        [Tooltip("Câmera usada para converter a posição do ponteiro do mouse para coordenadas do mundo 2D. Se vazia, utiliza Camera.main.")]
        [SerializeField] private Camera aimCamera;

        [Tooltip("Quando verdadeiro, o jogador mira na direção do cursor do mouse quando o mouse está ativo.")]
        [SerializeField] private bool useMouseAim = true;

        [Tooltip("Limiar mínimo de magnitude do analógico ou movimento para atualizar a última direção de mira.")]
        [SerializeField, Range(0.05f, 0.5f)] private float aimDeadZone = 0.15f;

        /// <summary>Vetor bruto de movimentação lido no frame atual.</summary>
        public Vector2 MoveInput { get; private set; }

        /// <summary>Direção normalizada para onde o jogador está mirando/olhando.</summary>
        public Vector2 AimDirection { get; private set; } = Vector2.up;

        /// <summary>Última posição do mundo apontada pela mira.</summary>
        public Vector2 AimWorldPosition { get; private set; }

        /// <summary>Disparado quando o botão de ataque melee é pressionado.</summary>
        public event Action OnMeleePressed;

        /// <summary>Disparado quando o botão de ataque ranged é pressionado.</summary>
        public event Action OnRangedPressed;

        /// <summary>Disparado quando o botão de esquiva é pressionado.</summary>
        public event Action OnDodgePressed;

        /// <summary>Disparado quando o botão de parry é pressionado.</summary>
        public event Action OnParryPressed;

        /// <summary>Disparado quando o botão de reinicialização do confronto é pressionado.</summary>
        public event Action OnRestartPressed;

        private InputActionMap _combatMap;
        private InputAction _moveAction;
        private InputAction _aimAction;
        private InputAction _meleeAction;
        private InputAction _rangedAction;
        private InputAction _dodgeAction;
        private InputAction _parryAction;
        private InputAction _restartAction;

        private Vector2 _lastMouseScreenPos;
        private bool _usingGamepadAim;
        private bool _usingVirtualInput;
        private Vector2 _virtualMoveInput;
        private Vector2 _virtualAimDirection = Vector2.right;

        private void Awake()
        {
            ResolveActions();
        }

        private void OnEnable()
        {
            ResolveActions();
            SubscribeActions();
            _combatMap?.Enable();
        }

        private void OnDisable()
        {
            UnsubscribeActions();
            _combatMap?.Disable();
        }

        private void Update()
        {
            if (_usingVirtualInput)
            {
                MoveInput = _virtualMoveInput;
                if (_virtualAimDirection.sqrMagnitude > 0.0001f)
                {
                    AimDirection = _virtualAimDirection.normalized;
                }
                return;
            }

            if (_moveAction != null)
            {
                MoveInput = _moveAction.ReadValue<Vector2>();
            }

            UpdateAimDirection();
        }

        /// <summary>
        /// Permite atribuir o asset de Input via código ou ferramenta de setup de cena.
        /// </summary>
        public void SetInputActionAsset(InputActionAsset asset)
        {
            UnsubscribeActions();
            _combatMap?.Disable();
            inputActions = asset;
            ResolveActions();
            if (isActiveAndEnabled)
            {
                SubscribeActions();
                _combatMap?.Enable();
            }
        }

        /// <summary>
        /// Ativa ou desativa a injeção virtual de entradas (útil para testes automatizados em Play Mode).
        /// </summary>
        public void SetVirtualInputMode(bool enabled)
        {
            _usingVirtualInput = enabled;
            if (!enabled)
            {
                _virtualMoveInput = Vector2.zero;
            }
        }

        /// <summary>Define direção de movimento e mira simuladas quando o modo virtual está ativo.</summary>
        public void SetVirtualAxes(Vector2 move, Vector2 aim)
        {
            _virtualMoveInput = move;
            if (aim.sqrMagnitude > 0.0001f)
            {
                _virtualAimDirection = aim.normalized;
            }
        }

        /// <summary>Dispara o evento de ataque melee diretamente.</summary>
        public void SimulateMeleePress() => OnMeleePressed?.Invoke();

        /// <summary>Dispara o evento de ataque ranged diretamente.</summary>
        public void SimulateRangedPress() => OnRangedPressed?.Invoke();

        /// <summary>Dispara o evento de esquiva diretamente.</summary>
        public void SimulateDodgePress() => OnDodgePressed?.Invoke();

        /// <summary>Dispara o evento de parry diretamente.</summary>
        public void SimulateParryPress() => OnParryPressed?.Invoke();

        /// <summary>Dispara o evento de reinicialização diretamente.</summary>
        public void SimulateRestartPress() => OnRestartPressed?.Invoke();

        /// <summary>
        /// Localiza o Action Map e todas as ações necessárias dentro do <see cref="InputActionAsset"/>.
        /// </summary>
        private void ResolveActions()
        {
            if (inputActions == null) return;

            _combatMap = inputActions.FindActionMap(combatActionMapName, throwIfNotFound: false);
            if (_combatMap == null) return;

            _moveAction = _combatMap.FindAction(moveActionName, throwIfNotFound: false);
            _aimAction = _combatMap.FindAction(aimActionName, throwIfNotFound: false);
            _meleeAction = _combatMap.FindAction(meleeActionName, throwIfNotFound: false);
            _rangedAction = _combatMap.FindAction(rangedActionName, throwIfNotFound: false);
            _dodgeAction = _combatMap.FindAction(dodgeActionName, throwIfNotFound: false);
            _parryAction = _combatMap.FindAction(parryActionName, throwIfNotFound: false);
            _restartAction = _combatMap.FindAction(restartActionName, throwIfNotFound: false);
        }

        private void SubscribeActions()
        {
            if (_meleeAction != null) _meleeAction.performed += HandleMeleePerformed;
            if (_rangedAction != null) _rangedAction.performed += HandleRangedPerformed;
            if (_dodgeAction != null) _dodgeAction.performed += HandleDodgePerformed;
            if (_parryAction != null) _parryAction.performed += HandleParryPerformed;
            if (_restartAction != null) _restartAction.performed += HandleRestartPerformed;
        }

        private void UnsubscribeActions()
        {
            if (_meleeAction != null) _meleeAction.performed -= HandleMeleePerformed;
            if (_rangedAction != null) _rangedAction.performed -= HandleRangedPerformed;
            if (_dodgeAction != null) _dodgeAction.performed -= HandleDodgePerformed;
            if (_parryAction != null) _parryAction.performed -= HandleParryPerformed;
            if (_restartAction != null) _restartAction.performed -= HandleRestartPerformed;
        }

        /// <summary>
        /// Calcula a direção de mira priorizando sempre a posição do cursor do mouse no mundo 2D
        /// quando <see cref="useMouseAim"/> está ativo — mesmo enquanto o jogador se move com o teclado
        /// e mantém o cursor parado. Alterna automaticamente para o analógico direito caso um gamepad seja usado.
        /// </summary>
        private void UpdateAimDirection()
        {
            Camera cam = aimCamera != null ? aimCamera : Camera.main;

            // Detecta se o usuário moveu ou clicou com o mouse para retomar o modo de mira por mouse.
            if (useMouseAim && Mouse.current != null)
            {
                Vector2 mouseScreen = Mouse.current.position.ReadValue();
                bool mouseActive =
                    (mouseScreen - _lastMouseScreenPos).sqrMagnitude > 0.25f ||
                    Mouse.current.leftButton.isPressed ||
                    Mouse.current.rightButton.isPressed ||
                    Mouse.current.middleButton.isPressed;

                if (mouseActive)
                {
                    _usingGamepadAim = false;
                    _lastMouseScreenPos = mouseScreen;
                }
            }

            // Detecta uso ativo do analógico direito do gamepad.
            if (Gamepad.current != null)
            {
                Vector2 rightStick = Gamepad.current.rightStick.ReadValue();
                if (rightStick.magnitude >= aimDeadZone)
                {
                    _usingGamepadAim = true;
                    AimDirection = rightStick.normalized;
                    AimWorldPosition = (Vector2)transform.position + AimDirection;
                    return;
                }
            }

            // Prioridade absoluta ao mouse quando useMouseAim está ativo e não estamos no modo gamepad.
            // Recalcula continuamente a cada frame porque o jogador pode estar andando (WASD) com o cursor parado.
            if (useMouseAim && !_usingGamepadAim && Mouse.current != null && cam != null)
            {
                Vector2 mouseScreen = Mouse.current.position.ReadValue();
                _lastMouseScreenPos = mouseScreen;

                float depth = Mathf.Abs(cam.transform.position.z - transform.position.z);
                Vector3 worldPoint = cam.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, depth));
                AimWorldPosition = new Vector2(worldPoint.x, worldPoint.y);

                Vector2 delta = AimWorldPosition - (Vector2)transform.position;
                if (delta.sqrMagnitude > 0.0001f)
                {
                    AimDirection = delta.normalized;
                }
                return;
            }

            // Fallback usado apenas quando useMouseAim está desativado, sem mouse conectado ou em modo gamepad sem right stick.
            if (MoveInput.magnitude >= aimDeadZone)
            {
                AimDirection = MoveInput.normalized;
                AimWorldPosition = (Vector2)transform.position + AimDirection;
            }
        }

        private void HandleMeleePerformed(InputAction.CallbackContext ctx)
        {
            if (!_usingVirtualInput) UpdateAimDirection();
            OnMeleePressed?.Invoke();
        }

        private void HandleRangedPerformed(InputAction.CallbackContext ctx)
        {
            if (!_usingVirtualInput) UpdateAimDirection();
            OnRangedPressed?.Invoke();
        }
        private void HandleDodgePerformed(InputAction.CallbackContext ctx) => OnDodgePressed?.Invoke();
        private void HandleParryPerformed(InputAction.CallbackContext ctx) => OnParryPressed?.Invoke();
        private void HandleRestartPerformed(InputAction.CallbackContext ctx) => OnRestartPressed?.Invoke();
    }
}
