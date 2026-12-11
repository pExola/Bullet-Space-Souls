using System.Collections.Generic;
using UnityEngine;

namespace VerticalSlice.Boss
{
    /// <summary>
    /// Configuração independente de uma fase do Boss (Fase 1 e Fase 2).
    /// Controla conjunto de padrões, ritmo de decisões, janelas de vulnerabilidade,
    /// movimentação e ativação de perigos na arena.
    /// </summary>
    [CreateAssetMenu(fileName = "BossPhase_Config", menuName = "Vertical Slice/Boss/Phase Config")]
    public class BossPhaseConfig : ScriptableObject
    {
        [Header("Identificação da Fase")]
        [Tooltip("Número da fase (1 ou 2).")]
        [Min(1)] public int phaseNumber = 1;

        [Tooltip("Rótulo exibido na interface de combate para identificar a fase atual.")]
        public string phaseDisplayName = "FASE 1 — SENTINELA";

        [Tooltip("Percentual de vida normalizado (0 a 1) a partir do qual esta fase é ativada.")]
        [Range(0.05f, 1f)] public float healthThresholdNormalized = 1f;

        [Tooltip("Cor principal provisória do corpo do boss nesta fase.")]
        public Color bossBodyColor = new Color(0.82f, 0.24f, 0.28f, 1f);

        [Header("Padrões de Ataque da Fase")]
        [Tooltip("Lista de padrões disponíveis para o BossAttackSelector nesta fase.")]
        public List<BossAttackPatternData> attackPatterns = new List<BossAttackPatternData>();

        [Header("Ritmo e Movimentação")]
        [Tooltip("Velocidade de deslocamento do boss durante o estado Idle para reposicionamento.")]
        [Min(0f)] public float moveSpeed = 3.2f;

        [Tooltip("Distância preferencial que o boss tenta manter do jogador durante o Idle.")]
        [Min(1f)] public float preferredDistanceToPlayer = 6.5f;

        [Tooltip("Intervalo mínimo (X) e máximo (Y) em segundos no estado Idle antes de iniciar o próximo ataque.")]
        public Vector2 idleDurationRange = new Vector2(0.85f, 1.35f);

        [Tooltip("Multiplicador aplicado ao tempo de antecipação (1.0 = original, 0.85 = 15% mais rápido).")]
        [Range(0.5f, 1.5f)] public float telegraphDurationMultiplier = 1f;

        [Tooltip("Multiplicador aplicado ao tempo de recuperação após ataques.")]
        [Range(0.4f, 1.5f)] public float recoveryDurationMultiplier = 1f;

        [Header("Vulnerabilidade e Perigos da Arena")]
        [Tooltip("Quantidade de ataques concluídos antes de forçar uma janela de vulnerabilidade (0 = apenas ataques configurados ou parry).")]
        [Min(0)] public int attacksBeforeGuaranteedVulnerability = 2;

        [Tooltip("Duração base da janela de vulnerabilidade forçada após o ciclo de ataques.")]
        [Min(0.5f)] public float guaranteedVulnerabilityDuration = 2.6f;

        [Tooltip("Multiplicador aplicado às janelas de ponto fraco nesta fase.")]
        [Range(0.4f, 1.5f)] public float weakPointDurationMultiplier = 1f;

        [Tooltip("Se verdadeiro, ativa as zonas de perigo da arena (ArenaHazardZone) ao entrar nesta fase.")]
        public bool activateArenaHazards = false;
    }
}
