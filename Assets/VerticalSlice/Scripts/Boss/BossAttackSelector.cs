using System.Collections.Generic;
using UnityEngine;

namespace VerticalSlice.Boss
{
    /// <summary>
    /// Responsável exclusivamente por selecionar qual padrão de ataque (<see cref="BossAttackPatternData"/>)
    /// o Boss deve executar em seguida, desacoplando a tomada de decisão da execução do ataque
    /// e da máquina de estados.
    /// </summary>
    public class BossAttackSelector : MonoBehaviour
    {
        [Header("Regras de Seleção")]
        [Tooltip("Quando verdadeiro, evita selecionar exatamente o mesmo padrão duas vezes seguidas se houver alternativas.")]
        [SerializeField] private bool avoidImmediateRepeat = true;

        [Tooltip("Quando verdadeiro, garante que o primeiro ataque após reset siga a ordem cíclica antes de aleatorizar, facilitando testes.")]
        [SerializeField] private bool cycleInitialPatternsOnce = true;

        private BossAttackPatternData _lastSelectedPattern;
        private int _initialCycleIndex;

        /// <summary>
        /// Seleciona o próximo padrão de ataque válido da fase atual.
        /// </summary>
        /// <param name="phaseConfig">Configuração da fase ativa do boss.</param>
        /// <param name="bossPosition">Posição atual do boss (disponível para futuras heurísticas de distância).</param>
        /// <param name="playerPosition">Posição atual do jogador.</param>
        /// <returns>ScriptableObject do padrão escolhido, ou null se a fase não tiver ataques configurados.</returns>
        public BossAttackPatternData SelectNextAttack(BossPhaseConfig phaseConfig, Vector2 bossPosition, Vector2 playerPosition)
        {
            if (phaseConfig == null || phaseConfig.attackPatterns == null || phaseConfig.attackPatterns.Count == 0)
            {
                return null;
            }

            // Filtra referências nulas para evitar falhas se um slot estiver vazio no Inspector.
            var validPatterns = new List<BossAttackPatternData>();
            for (int i = 0; i < phaseConfig.attackPatterns.Count; i++)
            {
                if (phaseConfig.attackPatterns[i] != null)
                {
                    validPatterns.Add(phaseConfig.attackPatterns[i]);
                }
            }

            if (validPatterns.Count == 0) return null;
            if (validPatterns.Count == 1)
            {
                _lastSelectedPattern = validPatterns[0];
                return _lastSelectedPattern;
            }

            // Na primeira rotação de cada fase, apresenta todos os padrões em ordem para leitura imediata.
            if (cycleInitialPatternsOnce && _initialCycleIndex < validPatterns.Count)
            {
                _lastSelectedPattern = validPatterns[_initialCycleIndex];
                _initialCycleIndex++;
                return _lastSelectedPattern;
            }

            // Seleção aleatória ponderada por selectionWeight evitando repetição imediata.
            float totalWeight = 0f;
            var candidates = new List<BossAttackPatternData>();

            for (int i = 0; i < validPatterns.Count; i++)
            {
                BossAttackPatternData candidate = validPatterns[i];
                if (avoidImmediateRepeat && candidate == _lastSelectedPattern)
                {
                    continue;
                }

                candidates.Add(candidate);
                totalWeight += Mathf.Max(0.01f, candidate.selectionWeight);
            }

            if (candidates.Count == 0)
            {
                candidates.AddRange(validPatterns);
                for (int i = 0; i < candidates.Count; i++)
                {
                    totalWeight += Mathf.Max(0.01f, candidates[i].selectionWeight);
                }
            }

            float roll = Random.Range(0f, totalWeight);
            float cumulative = 0f;
            BossAttackPatternData chosen = candidates[candidates.Count - 1];

            for (int i = 0; i < candidates.Count; i++)
            {
                cumulative += Mathf.Max(0.01f, candidates[i].selectionWeight);
                if (roll <= cumulative)
                {
                    chosen = candidates[i];
                    break;
                }
            }

            _lastSelectedPattern = chosen;
            return chosen;
        }

        /// <summary>Reinicia o histórico de seleção (ao trocar de fase ou reiniciar o confronto).</summary>
        public void ResetSelectionHistory()
        {
            _lastSelectedPattern = null;
            _initialCycleIndex = 0;
        }
    }
}
