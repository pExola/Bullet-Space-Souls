using UnityEngine;

namespace VerticalSlice.Arena
{
    /// <summary>
    /// Define as dimensões físicas e lógicas da arena fechada e expõe limites separados
    /// para movimentação de entidades e para enquadramento da câmera.
    /// Permite ajustar o tamanho da arena diretamente no Inspector.
    /// </summary>
    public class ArenaBounds : MonoBehaviour
    {
        [Header("Dimensões Físicas da Arena")]
        [Tooltip("Largura (X) e altura (Y) internas jogáveis da arena em unidades Unity.")]
        [SerializeField] private Vector2 arenaSize = new Vector2(32f, 22f);

        [Tooltip("Espessura visual e física das paredes delimitadoras da arena.")]
        [SerializeField, Min(0.2f)] private float wallThickness = 1.2f;

        [Header("Limites Independentes da Câmera")]
        [Tooltip("Se verdadeiro, usa cameraBoundsSize independente; se falso, deriva automaticamente de arenaSize + cameraBoundsPadding.")]
        [SerializeField] private bool useIndependentCameraBounds = true;

        [Tooltip("Largura (X) e altura (Y) máximas permitidas para o enquadramento da câmera (nunca mostrando fora da arena).")]
        [SerializeField] private Vector2 cameraBoundsSize = new Vector2(32f, 22f);

        [Tooltip("Ajuste extra aplicado ao limite da câmera quando useIndependentCameraBounds está desmarcado.")]
        [SerializeField] private Vector2 cameraBoundsPadding = Vector2.zero;

        [Header("Pontos de Spawn")]
        [Tooltip("Posição local inicial do jogador ao iniciar ou reiniciar o confronto.")]
        [SerializeField] private Vector2 playerSpawnOffset = new Vector2(0f, -6.5f);

        [Tooltip("Posição local inicial do boss ao iniciar ou reiniciar o confronto.")]
        [SerializeField] private Vector2 bossSpawnOffset = new Vector2(0f, 4.5f);

        [Header("Referências da Geometria Provisória")]
        [Tooltip("Transform do piso principal da arena.")]
        [SerializeField] private Transform floorTransform;

        [Tooltip("Transform da parede Norte (superior).")]
        [SerializeField] private Transform wallNorth;

        [Tooltip("Transform da parede Sul (inferior).")]
        [SerializeField] private Transform wallSouth;

        [Tooltip("Transform da parede Leste (direita).")]
        [SerializeField] private Transform wallEast;

        [Tooltip("Transform da parede Oeste (esquerda).")]
        [SerializeField] private Transform wallWest;

        /// <summary>Dimensões internas jogáveis da arena (largura x altura).</summary>
        public Vector2 ArenaSize => arenaSize;

        /// <summary>Centro da arena em coordenadas de mundo.</summary>
        public Vector2 Center => transform.position;

        /// <summary>Posição mundial inicial do jogador.</summary>
        public Vector3 PlayerSpawnWorldPosition => transform.position + (Vector3)playerSpawnOffset;

        /// <summary>Posição mundial inicial do boss.</summary>
        public Vector3 BossSpawnWorldPosition => transform.position + (Vector3)bossSpawnOffset;

        /// <summary>Retângulo mundial da área física jogável.</summary>
        public Rect PlayableWorldRect
        {
            get
            {
                Vector2 half = arenaSize * 0.5f;
                return new Rect(Center.x - half.x, Center.y - half.y, arenaSize.x, arenaSize.y);
            }
        }

        /// <summary>
        /// Retângulo mundial dos limites da câmera. Independente do limite físico para permitir
        /// afinação fina de enquadramento sem jamais exibir regiões externas ao espaço de combate.
        /// </summary>
        public Rect CameraWorldRect
        {
            get
            {
                Vector2 size = useIndependentCameraBounds
                    ? cameraBoundsSize
                    : arenaSize + cameraBoundsPadding;
                size.x = Mathf.Max(2f, size.x);
                size.y = Mathf.Max(2f, size.y);
                Vector2 half = size * 0.5f;
                return new Rect(Center.x - half.x, Center.y - half.y, size.x, size.y);
            }
        }

        private void OnValidate()
        {
            arenaSize.x = Mathf.Max(8f, arenaSize.x);
            arenaSize.y = Mathf.Max(8f, arenaSize.y);
            cameraBoundsSize.x = Mathf.Max(8f, cameraBoundsSize.x);
            cameraBoundsSize.y = Mathf.Max(8f, cameraBoundsSize.y);

            ApplyBoundsToGeometry();
        }

        /// <summary>
        /// Garante que uma posição no mundo permaneça dentro da área jogável com margem de segurança.
        /// </summary>
        /// <param name="worldPosition">Posição desejada.</param>
        /// <param name="margin">Raio ou folga da entidade em relação às paredes.</param>
        public Vector2 ClampPositionToArena(Vector2 worldPosition, float margin = 0.5f)
        {
            Rect rect = PlayableWorldRect;
            float minX = rect.xMin + margin;
            float maxX = rect.xMax - margin;
            float minY = rect.yMin + margin;
            float maxY = rect.yMax - margin;

            return new Vector2(
                minX <= maxX ? Mathf.Clamp(worldPosition.x, minX, maxX) : Center.x,
                minY <= maxY ? Mathf.Clamp(worldPosition.y, minY, maxY) : Center.y);
        }

        /// <summary>
        /// Reposiciona e redimensiona automaticamente o piso e as quatro paredes conforme <see cref="arenaSize"/>.
        /// Pode ser disparado pelo menu de contexto no Inspector ou automaticamente ao alterar valores.
        /// </summary>
        [ContextMenu("Aplicar Dimensões da Arena")]
        public void ApplyBoundsToGeometry()
        {
            float halfW = arenaSize.x * 0.5f;
            float halfH = arenaSize.y * 0.5f;
            float halfT = wallThickness * 0.5f;

            if (floorTransform != null)
            {
                floorTransform.localPosition = Vector3.zero;
                floorTransform.localScale = new Vector3(arenaSize.x, arenaSize.y, 1f);
            }

            if (wallNorth != null)
            {
                wallNorth.localPosition = new Vector3(0f, halfH + halfT, 0f);
                wallNorth.localScale = new Vector3(arenaSize.x + wallThickness * 2f, wallThickness, 1f);
            }

            if (wallSouth != null)
            {
                wallSouth.localPosition = new Vector3(0f, -(halfH + halfT), 0f);
                wallSouth.localScale = new Vector3(arenaSize.x + wallThickness * 2f, wallThickness, 1f);
            }

            if (wallEast != null)
            {
                wallEast.localPosition = new Vector3(halfW + halfT, 0f, 0f);
                wallEast.localScale = new Vector3(wallThickness, arenaSize.y, 1f);
            }

            if (wallWest != null)
            {
                wallWest.localPosition = new Vector3(-(halfW + halfT), 0f, 0f);
                wallWest.localScale = new Vector3(wallThickness, arenaSize.y, 1f);
            }
        }

        private void OnDrawGizmos()
        {
            // Desenha área física jogável em ciano.
            Rect playable = PlayableWorldRect;
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.8f);
            Gizmos.DrawWireCube(playable.center, new Vector3(playable.width, playable.height, 0.1f));

            // Desenha limites da câmera em amarelo.
            Rect camRect = CameraWorldRect;
            Gizmos.color = new Color(1f, 0.9f, 0.25f, 0.7f);
            Gizmos.DrawWireCube(camRect.center, new Vector3(camRect.width, camRect.height, 0.1f));
        }
    }
}
