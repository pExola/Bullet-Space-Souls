using System;
using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.Player
{
    /// <summary>
    /// Sistema de ataque à distância (Ranged) do jogador baseado em projéteis.
    /// Desacoplado do sistema melee, permite trocar facilmente o tipo de projétil via <see cref="ProjectileConfig"/>.
    /// </summary>
    public class PlayerRangedCombat : MonoBehaviour
    {
        [Header("Projétil e Configuração")]
        [Tooltip("Prefab do projétil instanciado ao disparar (contém PlayerProjectile).")]
        [SerializeField] private PlayerProjectile projectilePrefab;

        [Tooltip("ScriptableObject que define velocidade, dano, alcance, tempo de vida e cor do projétil.")]
        [SerializeField] private ProjectileConfig activeProjectileConfig;

        [Tooltip("Ponto de origem opcional do disparo. Se vazio, usa a posição do jogador + spawnOffset.")]
        [SerializeField] private Transform firePoint;

        [Tooltip("Distância frontal aplicada à posição do jogador ao instanciar o projétil.")]
        [SerializeField, Min(0f)] private float spawnOffset = 0.75f;

        [Header("Cadência e Recuperação")]
        [Tooltip("Tempo de espera (cooldown) em segundos entre disparos.")]
        [SerializeField, Min(0.05f)] private float fireCooldown = 0.65f;

        [Tooltip("Breve tempo de recuperação após disparar.")]
        [SerializeField, Min(0f)] private float recoveryDuration = 0.12f;

        [Tooltip("Multiplicador de velocidade de movimento durante o breve instante de recuperação do disparo.")]
        [SerializeField, Range(0f, 1f)] private float moveSpeedMultiplierDuringFire = 0.75f;

        [Header("Feedback Visual Provisório")]
        [Tooltip("SpriteRenderer opcional de flash no ponto de disparo.")]
        [SerializeField] private SpriteRenderer muzzleFlashRenderer;

        [Tooltip("Duração em segundos do flash provisório de disparo.")]
        [SerializeField, Min(0.02f)] private float muzzleFlashDuration = 0.08f;

        /// <summary>Verdadeiro quando o cooldown terminou e o disparo está pronto.</summary>
        public bool IsReady => _cooldownTimer <= 0f;

        /// <summary>Verdadeiro durante a breve janela de recuperação do disparo.</summary>
        public bool IsFiring => _recoveryTimer > 0f;

        /// <summary>Tempo restante de cooldown em segundos.</summary>
        public float CooldownRemaining => _cooldownTimer;

        /// <summary>Duração total configurada do cooldown.</summary>
        public float CooldownDuration => fireCooldown;

        /// <summary>Progresso normalizado de prontidão (0 = acabou de disparar, 1 = pronto).</summary>
        public float ReadinessNormalized => fireCooldown > 0f ? 1f - Mathf.Clamp01(_cooldownTimer / fireCooldown) : 1f;

        /// <summary>Multiplicador de movimento durante a recuperação do disparo.</summary>
        public float MoveSpeedMultiplierDuringFire => moveSpeedMultiplierDuringFire;

        /// <summary>Configuração atual de projétil.</summary>
        public ProjectileConfig ActiveProjectileConfig => activeProjectileConfig;

        /// <summary>Disparado ao instanciar um novo projétil. Parâmetro: instância do projétil.</summary>
        public event Action<PlayerProjectile> OnProjectileFired;

        private float _cooldownTimer;
        private float _recoveryTimer;
        private float _muzzleFlashTimer;

        private void Awake()
        {
            if (muzzleFlashRenderer != null)
            {
                muzzleFlashRenderer.enabled = false;
            }
        }

        private void Update()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.deltaTime);
            }

            if (_recoveryTimer > 0f)
            {
                _recoveryTimer = Mathf.Max(0f, _recoveryTimer - Time.deltaTime);
            }

            if (_muzzleFlashTimer > 0f)
            {
                _muzzleFlashTimer -= Time.deltaTime;
                if (_muzzleFlashTimer <= 0f && muzzleFlashRenderer != null)
                {
                    muzzleFlashRenderer.enabled = false;
                }
            }
        }

        /// <summary>
        /// Tenta disparar um projétil na direção informada.
        /// </summary>
        /// <param name="direction">Direção normalizada do disparo.</param>
        /// <returns>Verdadeiro se o projétil foi criado e disparado.</returns>
        public bool TryFire(Vector2 direction)
        {
            if (!IsReady || projectilePrefab == null)
            {
                return false;
            }

            Vector2 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.up;
            Vector3 spawnPos = firePoint != null
                ? firePoint.position
                : transform.position + (Vector3)(dir * spawnOffset);
            spawnPos.z = transform.position.z;

            PlayerProjectile projectile = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            projectile.Initialize(gameObject, CombatTeam.Player, dir, activeProjectileConfig);

            _cooldownTimer = fireCooldown;
            _recoveryTimer = recoveryDuration;

            if (muzzleFlashRenderer != null)
            {
                muzzleFlashRenderer.enabled = true;
                _muzzleFlashTimer = muzzleFlashDuration;
            }

            OnProjectileFired?.Invoke(projectile);
            return true;
        }

        /// <summary>Interrompe a janela de recuperação caso outra ação prioritária (como Dodge) ocorra.</summary>
        public void CancelRecovery()
        {
            _recoveryTimer = 0f;
        }

        /// <summary>Permite trocar dinamicamente o tipo de projétil em tempo de execução.</summary>
        public void SetProjectileConfig(ProjectileConfig newConfig)
        {
            activeProjectileConfig = newConfig;
        }

        /// <summary>Configura referências essenciais via código/setup de cena.</summary>
        public void ConfigureReferences(PlayerProjectile prefab, ProjectileConfig config, Transform origin, SpriteRenderer flash)
        {
            projectilePrefab = prefab;
            activeProjectileConfig = config;
            firePoint = origin;
            muzzleFlashRenderer = flash;
            if (muzzleFlashRenderer != null)
            {
                muzzleFlashRenderer.enabled = false;
            }
        }

        /// <summary>Restaura o cooldown para pronto ao reiniciar o confronto.</summary>
        public void ResetState()
        {
            _cooldownTimer = 0f;
            _recoveryTimer = 0f;
            _muzzleFlashTimer = 0f;
            if (muzzleFlashRenderer != null)
            {
                muzzleFlashRenderer.enabled = false;
            }
        }
    }
}
