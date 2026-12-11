using System.Collections.Generic;
using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.Player
{
    /// <summary>
    /// Controla o deslocamento, tempo de vida, alcance máximo e detecção de impacto de um projétil 2D.
    /// Interage com alvos <see cref="IDamageable"/>, pontos fracos do boss e obstáculos sólidos da arena.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public class PlayerProjectile : MonoBehaviour
    {
        [Header("Referências Visuais")]
        [Tooltip("SpriteRenderer geométrico simples usado para representar o projétil.")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Valores Padrão (usados se nenhum ProjectileConfig for fornecido)")]
        [Tooltip("Velocidade padrão caso o projétil seja inicializado sem ScriptableObject.")]
        [SerializeField, Min(1f)] private float fallbackSpeed = 22f;

        [Tooltip("Dano padrão caso o projétil seja inicializado sem ScriptableObject.")]
        [SerializeField, Min(1f)] private float fallbackDamage = 14f;

        [Tooltip("Alcance máximo padrão em unidades Unity.")]
        [SerializeField, Min(1f)] private float fallbackMaxRange = 24f;

        [Tooltip("Tempo máximo de vida padrão em segundos.")]
        [SerializeField, Min(0.1f)] private float fallbackLifetime = 2f;

        private Rigidbody2D _rb;
        private CircleCollider2D _collider;
        private GameObject _owner;
        private CombatTeam _ownerTeam = CombatTeam.Player;
        private Vector2 _direction = Vector2.right;
        private Vector2 _spawnPosition;

        private float _speed;
        private float _damage;
        private float _weakPointExtraMultiplier = 1f;
        private float _maxRange;
        private float _remainingLifetime;
        private int _remainingPierces;
        private bool _isDestroyed;

        private readonly HashSet<GameObject> _alreadyHitObjects = new HashSet<GameObject>();

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<CircleCollider2D>();

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            // Configura o corpo físico para voo linear sem influência da gravidade global.
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.gravityScale = 0f;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _collider.isTrigger = true;
        }

        /// <summary>
        /// Inicializa o projétil com direção, dono e dados vindos de um <see cref="ProjectileConfig"/>.
        /// </summary>
        public void Initialize(GameObject owner, CombatTeam ownerTeam, Vector2 direction, ProjectileConfig config)
        {
            _owner = owner;
            _ownerTeam = ownerTeam;
            _direction = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
            _spawnPosition = transform.position;
            _alreadyHitObjects.Clear();
            _isDestroyed = false;

            if (config != null)
            {
                _speed = config.speed;
                _damage = config.damage;
                _weakPointExtraMultiplier = config.weakPointExtraMultiplier;
                _maxRange = config.maxRange;
                _remainingLifetime = config.maxLifetime;
                _remainingPierces = config.pierceCount;

                transform.localScale = new Vector3(config.visualScale.x, config.visualScale.y, 1f);
                if (_collider != null)
                {
                    // Compensa a escala local para manter o raio desejado no mundo.
                    float avgScale = Mathf.Max(0.01f, (config.visualScale.x + config.visualScale.y) * 0.5f);
                    _collider.radius = config.colliderRadius / avgScale;
                }

                if (spriteRenderer != null)
                {
                    spriteRenderer.color = config.projectileColor;
                }
            }
            else
            {
                _speed = fallbackSpeed;
                _damage = fallbackDamage;
                _weakPointExtraMultiplier = 1f;
                _maxRange = fallbackMaxRange;
                _remainingLifetime = fallbackLifetime;
                _remainingPierces = 0;
            }

            // Rotaciona o projétil para alinhar sua geometria à direção de disparo.
            float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg - 90f;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            if (_rb != null)
            {
                _rb.linearVelocity = _direction * _speed;
            }
        }

        private void Update()
        {
            if (_isDestroyed) return;

            _remainingLifetime -= Time.deltaTime;
            float traveledSqr = ((Vector2)transform.position - _spawnPosition).sqrMagnitude;

            if (_remainingLifetime <= 0f || traveledSqr >= _maxRange * _maxRange)
            {
                DestroyProjectile();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_isDestroyed || other == null) return;

            // Ignora colisões com o próprio atirador ou seus filhos.
            if (_owner != null && (other.gameObject == _owner || other.transform.IsChildOf(_owner.transform)))
            {
                return;
            }

            // Ignora outros projéteis.
            if (other.GetComponent<PlayerProjectile>() != null)
            {
                return;
            }

            // Verifica se acertou uma entidade ou ponto fraco que implementa IDamageable.
            if (other.TryGetComponent<IDamageable>(out var damageable))
            {
                // Ignora aliados da mesma facção.
                if (_ownerTeam != CombatTeam.Neutral && damageable.Team == _ownerTeam)
                {
                    return;
                }

                if (_alreadyHitObjects.Contains(other.gameObject))
                {
                    return;
                }

                // Se acertar um sub-alvo sem HealthSystem (como BossWeakPoint), aplica o bônus de precisão do projétil.
                bool isDedicatedSubTarget = other.GetComponent<HealthSystem>() == null;
                float mult = isDedicatedSubTarget ? _weakPointExtraMultiplier : 1f;

                DamageInfo info = DamageInfo.Create(
                    source: _owner != null ? _owner : gameObject,
                    sourceTeam: _ownerTeam,
                    baseAmount: _damage,
                    type: DamageType.PlayerRanged,
                    hitPoint: transform.position,
                    hitDirection: _direction,
                    isParryable: false,
                    parrySource: null,
                    multiplier: mult);

                DamageResult result = DamageSystem.ApplyDamage(damageable, info);

                if (result.DamageApplied || result.BlockedByInvulnerability)
                {
                    _alreadyHitObjects.Add(other.gameObject);

                    if (_remainingPierces > 0)
                    {
                        _remainingPierces--;
                    }
                    else
                    {
                        DestroyProjectile();
                    }
                }
                return;
            }

            // Colisão com paredes ou obstáculos sólidos (colliders não-trigger) destrói o projétil.
            if (!other.isTrigger)
            {
                DestroyProjectile();
            }
        }

        private void DestroyProjectile()
        {
            _isDestroyed = true;
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }
            Destroy(gameObject);
        }
    }
}
