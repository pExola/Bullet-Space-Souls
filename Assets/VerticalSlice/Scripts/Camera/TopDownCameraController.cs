using UnityEngine;
using VerticalSlice.Arena;

namespace VerticalSlice.CameraSystem
{
    /// <summary>
    /// Câmera 2D ortográfica com acompanhamento suave (SmoothDamp), Dead Zone configurável,
    /// offset horizontal/vertical, restrição rigorosa aos limites da arena e suporte preparado
    /// (desativado por padrão) para zoom dinâmico futuro.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class TopDownCameraController : MonoBehaviour
    {
        [Header("Alvo e Acompanhamento")]
        [Tooltip("Transform principal acompanhado pela câmera (normalmente o jogador).")]
        [SerializeField] private Transform target;

        [Tooltip("Tempo aproximado de suavização do SmoothDamp em segundos (menor = mais rígido, maior = mais suave).")]
        [SerializeField, Min(0.01f)] private float smoothTime = 0.18f;

        [Tooltip("Velocidade máxima de deslocamento da câmera em unidades/s.")]
        [SerializeField, Min(1f)] private float maxFollowSpeed = 35f;

        [Tooltip("Deslocamento horizontal (X) e vertical (Y) em relação ao alvo.")]
        [SerializeField] private Vector2 followOffset = Vector2.zero;

        [Tooltip("Largura e altura da Dead Zone em torno do centro atual da câmera onde pequenos movimentos do alvo não deslocam a câmera.")]
        [SerializeField] private Vector2 deadZoneSize = new Vector2(1.6f, 1.0f);

        [Header("Enquadramento e Zoom")]
        [Tooltip("Tamanho ortográfico inicial da câmera (metade da altura visível em unidades Unity).")]
        [SerializeField, Min(2f)] private float orthographicSize = 8.5f;

        [Tooltip("Velocidade de interpolação ao alterar o zoom ortográfico via código ou Inspector.")]
        [SerializeField, Min(0.5f)] private float zoomLerpSpeed = 5f;

        [Tooltip("Mantido DESATIVADO por padrão para enquadramento consistente. Quando ativado, ajusta o zoom com base na distância até secondaryFocusTarget.")]
        [SerializeField] private bool enableDynamicZoom = false;

        [Tooltip("Alvo secundário opcional (ex.: Boss) utilizado apenas se enableDynamicZoom estiver habilitado.")]
        [SerializeField] private Transform secondaryFocusTarget;

        [Tooltip("Zoom mínimo (mais próximo) permitido quando enableDynamicZoom estiver ativo.")]
        [SerializeField, Min(2f)] private float minDynamicZoom = 7.5f;

        [Tooltip("Zoom máximo (mais afastado) permitido quando enableDynamicZoom estiver ativo.")]
        [SerializeField, Min(3f)] private float maxDynamicZoom = 11.0f;

        [Header("Limites da Arena (Camera Bounds)")]
        [Tooltip("Quando verdadeiro, impede a câmera de exibir áreas externas aos limites configurados.")]
        [SerializeField] private bool clampToBounds = true;

        [Tooltip("Referência ao ArenaBounds da cena (cujos limites de câmera são independentes das paredes físicas).")]
        [SerializeField] private ArenaBounds arenaBounds;

        [Tooltip("Centro manual dos limites da câmera caso arenaBounds não esteja atribuído.")]
        [SerializeField] private Vector2 manualBoundsCenter = Vector2.zero;

        [Tooltip("Dimensões manuais (largura x altura) dos limites da câmera caso arenaBounds não esteja atribuído.")]
        [SerializeField] private Vector2 manualBoundsSize = new Vector2(32f, 22f);

        private Camera _camera;
        private Vector3 _currentVelocity;
        private float _cameraZ = -10f;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = orthographicSize;
            _cameraZ = transform.position.z;
        }

        private void Start()
        {
            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (_camera == null) return;

            UpdateZoom();

            if (target == null) return;

            Vector2 currentPos = transform.position;
            Vector2 desiredPos = ComputeDeadZoneTarget(currentPos, (Vector2)target.position + followOffset);

            if (clampToBounds)
            {
                desiredPos = ClampCameraPositionToBounds(desiredPos);
            }

            Vector3 targetVec3 = new Vector3(desiredPos.x, desiredPos.y, _cameraZ);
            Vector3 smoothed = Vector3.SmoothDamp(transform.position, targetVec3, ref _currentVelocity, smoothTime, maxFollowSpeed, Time.deltaTime);

            // Reaplica o clamp após o SmoothDamp para impedir qualquer overshoot fora da arena.
            if (clampToBounds)
            {
                Vector2 clamped = ClampCameraPositionToBounds(smoothed);
                smoothed.x = clamped.x;
                smoothed.y = clamped.y;
            }

            smoothed.z = _cameraZ;
            transform.position = smoothed;
        }

        /// <summary>Altera dinamicamente o alvo acompanhado pela câmera.</summary>
        public void SetTarget(Transform newTarget, bool snapImmediately = false)
        {
            target = newTarget;
            if (snapImmediately)
            {
                SnapToTarget();
            }
        }

        /// <summary>Altera o tamanho ortográfico configurado (opcionalmente de forma instantânea).</summary>
        public void SetOrthographicSize(float newSize, bool instant = false)
        {
            orthographicSize = Mathf.Max(2f, newSize);
            if (instant && _camera != null)
            {
                _camera.orthographicSize = orthographicSize;
            }
        }

        /// <summary>
        /// Posiciona imediatamente a câmera sobre o alvo respeitando os limites da arena (útil no início ou reinício).
        /// </summary>
        public void SnapToTarget()
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera != null)
            {
                _camera.orthographic = true;
                _camera.orthographicSize = orthographicSize;
            }

            _currentVelocity = Vector3.zero;
            if (target == null) return;

            Vector2 desired = (Vector2)target.position + followOffset;
            if (clampToBounds)
            {
                desired = ClampCameraPositionToBounds(desired);
            }

            transform.position = new Vector3(desired.x, desired.y, _cameraZ);
        }

        /// <summary>
        /// Calcula a nova posição desejada considerando a Dead Zone: a câmera só se move no eixo
        /// em que o alvo ultrapassar metade da largura/altura da Dead Zone.
        /// </summary>
        private Vector2 ComputeDeadZoneTarget(Vector2 currentCameraPos, Vector2 focusPoint)
        {
            float halfDeadX = Mathf.Max(0f, deadZoneSize.x * 0.5f);
            float halfDeadY = Mathf.Max(0f, deadZoneSize.y * 0.5f);

            float dx = focusPoint.x - currentCameraPos.x;
            float dy = focusPoint.y - currentCameraPos.y;

            float desiredX = currentCameraPos.x;
            float desiredY = currentCameraPos.y;

            if (Mathf.Abs(dx) > halfDeadX)
            {
                desiredX = focusPoint.x - Mathf.Sign(dx) * halfDeadX;
            }

            if (Mathf.Abs(dy) > halfDeadY)
            {
                desiredY = focusPoint.y - Mathf.Sign(dy) * halfDeadY;
            }

            return new Vector2(desiredX, desiredY);
        }

        /// <summary>
        /// Restringe o centro da câmera para que nenhuma das quatro bordas do viewport ultrapasse o retângulo de limites.
        /// Caso o viewport seja maior que o limite em um eixo, centraliza a câmera nesse eixo sem oscilar.
        /// </summary>
        private Vector2 ClampCameraPositionToBounds(Vector2 position)
        {
            Rect bounds = GetCameraBoundsRect();
            float halfHeight = _camera.orthographicSize;
            float halfWidth = halfHeight * _camera.aspect;

            float minX = bounds.xMin + halfWidth;
            float maxX = bounds.xMax - halfWidth;
            float minY = bounds.yMin + halfHeight;
            float maxY = bounds.yMax - halfHeight;

            float clampedX = minX <= maxX ? Mathf.Clamp(position.x, minX, maxX) : bounds.center.x;
            float clampedY = minY <= maxY ? Mathf.Clamp(position.y, minY, maxY) : bounds.center.y;

            return new Vector2(clampedX, clampedY);
        }

        private void UpdateZoom()
        {
            float targetSize = orthographicSize;

            if (enableDynamicZoom && target != null && secondaryFocusTarget != null)
            {
                float dist = Vector2.Distance(target.position, secondaryFocusTarget.position);
                targetSize = Mathf.Clamp(dist * 0.45f + 3f, minDynamicZoom, maxDynamicZoom);
            }

            // Garante que o zoom nunca ultrapasse a altura dos limites se o clamp estiver ativo.
            if (clampToBounds)
            {
                Rect bounds = GetCameraBoundsRect();
                float maxAllowedHeight = bounds.height * 0.5f;
                float maxAllowedByWidth = (bounds.width * 0.5f) / Mathf.Max(0.1f, _camera.aspect);
                float maxAllowedZoom = Mathf.Min(maxAllowedHeight, maxAllowedByWidth);
                if (maxAllowedZoom > 2f)
                {
                    targetSize = Mathf.Min(targetSize, maxAllowedZoom);
                }
            }

            _camera.orthographicSize = Mathf.Lerp(_camera.orthographicSize, targetSize, zoomLerpSpeed * Time.deltaTime);
        }

        private Rect GetCameraBoundsRect()
        {
            if (arenaBounds != null)
            {
                return arenaBounds.CameraWorldRect;
            }

            Vector2 half = manualBoundsSize * 0.5f;
            return new Rect(manualBoundsCenter.x - half.x, manualBoundsCenter.y - half.y, manualBoundsSize.x, manualBoundsSize.y);
        }

        private void OnDrawGizmosSelected()
        {
            // Desenha a Dead Zone em verde ao redor da posição atual da câmera.
            Gizmos.color = new Color(0.25f, 1f, 0.45f, 0.8f);
            Gizmos.DrawWireCube(new Vector3(transform.position.x, transform.position.y, 0f), new Vector3(deadZoneSize.x, deadZoneSize.y, 0.1f));
        }
    }
}
