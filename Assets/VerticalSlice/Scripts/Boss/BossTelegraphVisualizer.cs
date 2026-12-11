using UnityEngine;

namespace VerticalSlice.Boss
{
    /// <summary>
    /// Gerencia os indicadores geométricos provisórios de antecipação (Telegraph) e área ativa
    /// dos ataques do Boss, garantindo leitura clara de alcance, direção, tempo de impacto e parry.
    /// </summary>
    public class BossTelegraphVisualizer : MonoBehaviour
    {
        [Header("Indicador Retangular (Direcional e Aparável)")]
        [Tooltip("Transform raiz do indicador retangular (fundo com tamanho total da área de perigo).")]
        [SerializeField] private Transform rectRoot;

        [Tooltip("SpriteRenderer de fundo que mostra o alcance final do golpe retangular.")]
        [SerializeField] private SpriteRenderer rectBackground;

        [Tooltip("Transform da barra interna que cresce de 0% a 100% durante a antecipação.")]
        [SerializeField] private Transform rectFillTransform;

        [Tooltip("SpriteRenderer da barra interna de preenchimento progressivo.")]
        [SerializeField] private SpriteRenderer rectFillRenderer;

        [Header("Indicador Circular (Ataque em Área)")]
        [Tooltip("Transform raiz do indicador circular (raio total do ataque em área).")]
        [SerializeField] private Transform circleRoot;

        [Tooltip("SpriteRenderer de fundo do círculo de perigo.")]
        [SerializeField] private SpriteRenderer circleBackground;

        [Tooltip("Transform do círculo interno que expande até atingir a borda no momento do impacto.")]
        [SerializeField] private Transform circleFillTransform;

        [Tooltip("SpriteRenderer do preenchimento progressivo circular.")]
        [SerializeField] private SpriteRenderer circleFillRenderer;

        private void Awake()
        {
            HideAll();
        }

        /// <summary>
        /// Exibe e atualiza um indicador retangular alinhado a uma origem e direção no mundo 2D.
        /// </summary>
        /// <param name="origin">Ponto inicial do feixe ou golpe.</param>
        /// <param name="direction">Direção normalizada do ataque.</param>
        /// <param name="length">Comprimento total do golpe.</param>
        /// <param name="width">Largura total do golpe.</param>
        /// <param name="progress">Progresso da antecipação entre 0 e 1.</param>
        /// <param name="color">Cor atual (telegraph ou área ativa de dano).</param>
        /// <param name="isActiveDamage">Quando verdadeiro, preenche 100% com opacidade intensa.</param>
        public void ShowRectangle(
            Vector2 origin,
            Vector2 direction,
            float length,
            float width,
            float progress,
            Color color,
            bool isActiveDamage)
        {
            SetCircleVisible(false);
            if (rectRoot == null) return;

            Vector2 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.down;
            Vector2 center = origin + dir * (length * 0.5f);
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;

            rectRoot.gameObject.SetActive(true);
            rectRoot.position = new Vector3(center.x, center.y, 0f);
            rectRoot.rotation = Quaternion.Euler(0f, 0f, angle);
            rectRoot.localScale = new Vector3(width, length, 1f);

            if (rectBackground != null)
            {
                Color bg = color;
                bg.a = isActiveDamage ? color.a : Mathf.Min(color.a * 0.45f, 0.25f);
                rectBackground.color = bg;
            }

            if (rectFillTransform != null && rectFillRenderer != null)
            {
                float fill = isActiveDamage ? 1f : Mathf.Clamp01(progress);
                rectFillTransform.localScale = new Vector3(1f, fill, 1f);
                rectFillTransform.localPosition = new Vector3(0f, -0.5f + fill * 0.5f, 0f);

                Color fg = color;
                fg.a = isActiveDamage ? Mathf.Clamp01(color.a) : Mathf.Lerp(0.35f, 0.85f, fill);
                rectFillRenderer.color = fg;
            }
        }

        /// <summary>
        /// Exibe e atualiza um indicador circular centrado em uma posição da arena.
        /// </summary>
        public void ShowCircle(
            Vector2 center,
            float radius,
            float progress,
            Color color,
            bool isActiveDamage)
        {
            SetRectVisible(false);
            if (circleRoot == null) return;

            float diameter = radius * 2f;
            circleRoot.gameObject.SetActive(true);
            circleRoot.position = new Vector3(center.x, center.y, 0f);
            circleRoot.rotation = Quaternion.identity;
            circleRoot.localScale = new Vector3(diameter, diameter, 1f);

            if (circleBackground != null)
            {
                Color bg = color;
                bg.a = isActiveDamage ? color.a : Mathf.Min(color.a * 0.45f, 0.25f);
                circleBackground.color = bg;
            }

            if (circleFillTransform != null && circleFillRenderer != null)
            {
                float fill = isActiveDamage ? 1f : Mathf.Clamp01(progress);
                circleFillTransform.localScale = new Vector3(fill, fill, 1f);

                Color fg = color;
                fg.a = isActiveDamage ? Mathf.Clamp01(color.a) : Mathf.Lerp(0.35f, 0.85f, fill);
                circleFillRenderer.color = fg;
            }
        }

        /// <summary>Oculta todos os indicadores geométricos de perigo.</summary>
        public void HideAll()
        {
            SetRectVisible(false);
            SetCircleVisible(false);
        }

        private void SetRectVisible(bool visible)
        {
            if (rectRoot != null) rectRoot.gameObject.SetActive(visible);
        }

        private void SetCircleVisible(bool visible)
        {
            if (circleRoot != null) circleRoot.gameObject.SetActive(visible);
        }
    }
}
