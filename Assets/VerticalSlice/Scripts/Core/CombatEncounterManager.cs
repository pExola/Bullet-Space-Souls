using System;
using UnityEngine;
using VerticalSlice.Arena;
using VerticalSlice.Boss;
using VerticalSlice.CameraSystem;
using VerticalSlice.Player;

namespace VerticalSlice.Core
{
    /// <summary>
    /// Estado macro do confronto contra o boss.
    /// </summary>
    public enum EncounterState
    {
        /// <summary>Combate em andamento.</summary>
        Active = 0,

        /// <summary>Boss derrotado — vitória do jogador.</summary>
        Victory = 1,

        /// <summary>Jogador derrotado — derrota.</summary>
        Defeat = 2
    }

    /// <summary>
    /// Orquestra o ciclo de vida do confronto (início, vitória, derrota e reinicialização limpa),
    /// conectando Jogador, Boss, Câmera, Arena e Interface sem acoplar os subsistemas entre si.
    /// </summary>
    public class CombatEncounterManager : MonoBehaviour
    {
        [Header("Referências Principais do Confronto")]
        [Tooltip("Controlador principal do jogador.")]
        [SerializeField] private PlayerStateController player;

        [Tooltip("Controlador principal do boss.")]
        [SerializeField] private BossController boss;

        [Tooltip("Limites da arena usados para determinar os pontos de spawn ao reiniciar.")]
        [SerializeField] private ArenaBounds arenaBounds;

        [Tooltip("Controlador da câmera top-down para encaixe suave no reinício.")]
        [SerializeField] private TopDownCameraController cameraController;

        /// <summary>Estado atual do confronto.</summary>
        public EncounterState CurrentState { get; private set; } = EncounterState.Active;

        /// <summary>Disparado quando o confronto termina em vitória.</summary>
        public event Action OnVictory;

        /// <summary>Disparado quando o confronto termina em derrota.</summary>
        public event Action OnDefeat;

        /// <summary>Disparado sempre que o confronto é reiniciado.</summary>
        public event Action OnEncounterRestarted;

        private void OnEnable()
        {
            if (player != null)
            {
                player.OnRestartRequested += RestartEncounter;
                if (player.Health != null) player.Health.OnDied += HandlePlayerDied;
            }

            if (boss != null && boss.Health != null)
            {
                boss.Health.OnDied += HandleBossDied;
            }
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.OnRestartRequested -= RestartEncounter;
                if (player.Health != null) player.Health.OnDied -= HandlePlayerDied;
            }

            if (boss != null && boss.Health != null)
            {
                boss.Health.OnDied -= HandleBossDied;
            }
        }

        private void Start()
        {
            // Garante assinatura segura caso Awake de algum componente tenha rodado depois de OnEnable.
            RebindDeathEvents();
            CurrentState = EncounterState.Active;
        }

        /// <summary>
        /// Reinicia instantaneamente o confronto restaurando jogador, boss, fases, perigos da arena,
        /// removendo projéteis residuais e reencaixando a câmera sem recarregar a cena.
        /// </summary>
        public void RestartEncounter()
        {
            CurrentState = EncounterState.Active;

            // Remove quaisquer projéteis ainda em voo para evitar dano fantasma após o reinício.
            PlayerProjectile[] activeProjectiles = FindObjectsByType<PlayerProjectile>(FindObjectsSortMode.None);
            for (int i = 0; i < activeProjectiles.Length; i++)
            {
                if (activeProjectiles[i] != null)
                {
                    Destroy(activeProjectiles[i].gameObject);
                }
            }

            Vector3 playerSpawn = arenaBounds != null ? arenaBounds.PlayerSpawnWorldPosition : new Vector3(0f, -6.5f, 0f);
            Vector3 bossSpawn = arenaBounds != null ? arenaBounds.BossSpawnWorldPosition : new Vector3(0f, 4.5f, 0f);

            player?.ResetPlayer(playerSpawn);
            boss?.ResetBoss(bossSpawn);
            cameraController?.SnapToTarget();

            OnEncounterRestarted?.Invoke();
        }

        private void RebindDeathEvents()
        {
            if (player != null && player.Health != null)
            {
                player.Health.OnDied -= HandlePlayerDied;
                player.Health.OnDied += HandlePlayerDied;
            }

            if (boss != null && boss.Health != null)
            {
                boss.Health.OnDied -= HandleBossDied;
                boss.Health.OnDied += HandleBossDied;
            }
        }

        private void HandlePlayerDied()
        {
            if (CurrentState != EncounterState.Active) return;

            CurrentState = EncounterState.Defeat;
            player?.SetCombatControlsEnabled(false);
            boss?.SetAIActive(false);
            OnDefeat?.Invoke();
        }

        private void HandleBossDied()
        {
            if (CurrentState != EncounterState.Active) return;

            CurrentState = EncounterState.Victory;
            player?.SetCombatControlsEnabled(false);
            boss?.SetAIActive(false);
            OnVictory?.Invoke();
        }
    }
}
