using System.Collections.Generic;
using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.Arena
{
    /// <summary>
    /// Região perigosa da arena ativada durante a Fase 2 do boss para alterar dinamicamente
    /// o posicionamento seguro disponível ao jogador.
    /// Possui antecipação visual legível antes de começar a causar dano periódico.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ArenaHazardZone : MonoBehaviour
    {
        [Header("Dano e Temporização")]
        [Tooltip("Tempo de aviso visual (telegraph) antes da zona passar a causar dano.")]
        [SerializeField, Min(0.2f)] private float warmupTelegraphDuration = 1.4f;

        [Tooltip("Dano aplicado por pulso enquanto o jogador permanecer dentro da zona ativa.")]
        [SerializeField, Min(1f)] private float tickDamage = 8f;

        [Tooltip("Intervalo em segundos entre cada pulso de dano da zona ativa.")]
        [SerializeField, Min(0.2f)] private float tickInterval = 0.85f;

        [Header("Visual Provisório")]
        [Tooltip("SpriteRenderer da zona de perigo.")]
        [SerializeField] private SpriteRenderer zoneRenderer;

        [Tooltip("Cor translúcida exibida durante a antecipação (warmup).")]
        [SerializeField] private Color warmupColor = new Color(1f, 0.55f, 0.1f, 0.28f);

        [Tooltip("Cor forte exibida quando a zona está efetivamente ativa causando dano.")]
        [SerializeField] private Color activeColor = new Color(0.95f, 0.15f, 0.25f, 0.48f);

        /// <summary>Verdadeiro quando a zona terminou o aviso e está causando dano.</summary>
        public bool IsHazardActive => _isEnabled && _warmupTimer <= 0f;

        private Collider2D _collider;
        private bool _isEnabled;
        private float _warmupTimer;
        private float _tickTimer;
        private readonly List<Collider2D> _overlapResults = new List<Collider2D>(8);

        private void Awake()
        {
            _collider = GetComponent<Collider2D>();
            _collider.isTrigger = true;

            if (zoneRenderer == null)
            {
                zoneRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            DeactivateHazard();
        }

        private void Update()
        {
            if (!_isEnabled) return;

            if (_warmupTimer > 0f)
            {
                _warmupTimer -= Time.deltaTime;
                if (zoneRenderer != null)
                {
                    // Pulso suave de opacidade para comunicar que a área está prestes a ativar.
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                    Color c = warmupColor;
                    c.a = Mathf.Lerp(warmupColor.a * 0.6f, warmupColor.a * 1.4f, pulse);
                    zoneRenderer.color = c;
                }

                if (_warmupTimer <= 0f && zoneRenderer != null)
                {
                    zoneRenderer.color = activeColor;
                }
                return;
            }

            _tickTimer -= Time.deltaTime;
            if (_tickTimer <= 0f)
            {
                _tickTimer = tickInterval;
                ApplyDamageToEntitiesInside();
            }
        }

        /// <summary>
        /// Inicia a ativação da zona de perigo com seu tempo de antecipação visual.
        /// </summary>
        public void ActivateHazard()
        {
            _isEnabled = true;
            _warmupTimer = warmupTelegraphDuration;
            _tickTimer = 0f;

            if (_collider != null) _collider.enabled = true;
            if (zoneRenderer != null)
            {
                zoneRenderer.enabled = true;
                zoneRenderer.color = warmupColor;
            }
        }

        /// <summary>Desliga e oculta completamente a zona de perigo (Fase 1, Vitória ou Reinício).</summary>
        public void DeactivateHazard()
        {
            _isEnabled = false;
            _warmupTimer = 0f;
            _tickTimer = 0f;

            if (_collider != null) _collider.enabled = false;
            if (zoneRenderer != null) zoneRenderer.enabled = false;
        }

        private void ApplyDamageToEntitiesInside()
        {
            if (_collider == null) return;

            var filter = new ContactFilter2D
            {
                useTriggers = true,
                useLayerMask = false
            };

            _overlapResults.Clear();
            _collider.Overlap(filter, _overlapResults);

            for (int i = 0; i < _overlapResults.Count; i++)
            {
                Collider2D col = _overlapResults[i];
                if (col == null) continue;

                if (col.TryGetComponent<IDamageable>(out var damageable) && damageable.Team == CombatTeam.Player)
                {
                    DamageInfo info = DamageInfo.Create(
                        source: gameObject,
                        sourceTeam: CombatTeam.Boss,
                        baseAmount: tickDamage,
                        type: DamageType.ArenaHazard,
                        hitPoint: damageable.TargetTransform.position,
                        hitDirection: Vector2.zero,
                        isParryable: false);

                    DamageSystem.ApplyDamage(damageable, info);
                }
            }
        }
    }
}
