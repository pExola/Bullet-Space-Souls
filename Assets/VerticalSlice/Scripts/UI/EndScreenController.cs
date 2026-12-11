using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.UI
{
    /// <summary>
    /// Gerencia as telas de Vitória e Derrota e conecta os botões de reinicialização
    /// diretamente ao <see cref="CombatEncounterManager"/>.
    /// </summary>
    public class EndScreenController : MonoBehaviour
    {
        [Header("Referência do Gerenciador")]
        [Tooltip("Gerenciador de confronto cujos eventos controlam a exibição das telas finais.")]
        [SerializeField] private CombatEncounterManager encounterManager;

        [Header("Telas Finais")]
        [Tooltip("Painel exibido quando o boss é derrotado.")]
        [SerializeField] private GameObject victoryPanel;

        [Tooltip("Painel exibido quando o jogador é derrotado.")]
        [SerializeField] private GameObject defeatPanel;

        [Header("Botões de Reinicialização")]
        [Tooltip("Botão para reiniciar o confronto a partir da tela de vitória.")]
        [SerializeField] private UnityEngine.UI.Button victoryRestartButton;

        [Tooltip("Botão para reiniciar o confronto a partir da tela de derrota.")]
        [SerializeField] private UnityEngine.UI.Button defeatRestartButton;

        private void Awake()
        {
            if (victoryRestartButton != null)
            {
                victoryRestartButton.onClick.AddListener(HandleRestartButtonClicked);
            }

            if (defeatRestartButton != null)
            {
                defeatRestartButton.onClick.AddListener(HandleRestartButtonClicked);
            }
        }

        private void OnEnable()
        {
            if (encounterManager != null)
            {
                encounterManager.OnVictory += ShowVictoryScreen;
                encounterManager.OnDefeat += ShowDefeatScreen;
                encounterManager.OnEncounterRestarted += HideAllScreens;
            }
        }

        private void OnDisable()
        {
            if (encounterManager != null)
            {
                encounterManager.OnVictory -= ShowVictoryScreen;
                encounterManager.OnDefeat -= ShowDefeatScreen;
                encounterManager.OnEncounterRestarted -= HideAllScreens;
            }
        }

        private void Start()
        {
            HideAllScreens();
        }

        /// <summary>Exibe a tela de vitória e oculta a de derrota.</summary>
        public void ShowVictoryScreen()
        {
            if (victoryPanel != null) victoryPanel.SetActive(true);
            if (defeatPanel != null) defeatPanel.SetActive(false);
        }

        /// <summary>Exibe a tela de derrota e oculta a de vitória.</summary>
        public void ShowDefeatScreen()
        {
            if (defeatPanel != null) defeatPanel.SetActive(true);
            if (victoryPanel != null) victoryPanel.SetActive(false);
        }

        /// <summary>Oculta ambas as telas finais.</summary>
        public void HideAllScreens()
        {
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (defeatPanel != null) defeatPanel.SetActive(false);
        }

        private void HandleRestartButtonClicked()
        {
            encounterManager?.RestartEncounter();
        }
    }
}
