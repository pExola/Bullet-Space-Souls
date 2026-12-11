using UnityEngine;
using VerticalSlice.Core;

namespace VerticalSlice.Boss
{
    /// <summary>
    /// Arquétipo geométrico e comportamental de um padrão de ataque do boss.
    /// </summary>
    public enum BossAttackArchetype
    {
        /// <summary>Ataque 1 — Linear/direcional que obriga posicionamento lateral.</summary>
        DirectionalLine = 0,

        /// <summary>Ataque 2 — Área ampla (circular ou ao redor do alvo/boss) exigindo busca por espaços seguros.</summary>
        AreaZone = 1,

        /// <summary>Ataque 3 — Golpe frontal/investida aparável que oferece escolha entre Parry ou Dodge.</summary>
        ParryableStrike = 2
    }

    /// <summary>
    /// ScriptableObject que define todos os parâmetros de um padrão de ataque individual do Boss.
    /// Permite criar, ajustar e balancear padrões diretamente no Inspector sem alterar a máquina de estados.
    /// </summary>
    [CreateAssetMenu(fileName = "BossAttack_NewPattern", menuName = "Vertical Slice/Boss/Attack Pattern Data")]
    public class BossAttackPatternData : ScriptableObject
    {
        [Header("Identificação")]
        [Tooltip("Nome legível do ataque (exibido em logs e na documentação de design).")]
        public string attackName = "Novo Ataque";

        [Tooltip("Arquétipo de execução e geometria do ataque.")]
        public BossAttackArchetype archetype = BossAttackArchetype.DirectionalLine;

        [Tooltip("Categoria de dano enviada ao DamageSystem.")]
        public DamageType damageType = DamageType.BossDirectional;

        [Tooltip("Peso relativo na escolha aleatória ponderada dentro da fase.")]
        [Min(0.1f)] public float selectionWeight = 1f;

        [Header("Antecipação e Execução")]
        [Tooltip("Tempo de antecipação (telegraph) em segundos antes do golpe causar dano.")]
        [Min(0.25f)] public float telegraphDuration = 0.9f;

        [Tooltip("Se verdadeiro, acompanha a posição do jogador durante o início do telegraph.")]
        public bool trackPlayerDuringTelegraph = true;

        [Tooltip("Segundos finais do telegraph em que a direção/posição trava, garantindo leitura justa para esquiva.")]
        [Min(0.1f)] public float aimLockBeforeExecution = 0.28f;

        [Tooltip("Duração em segundos em que a área de ataque permanece ativa causando dano.")]
        [Min(0.08f)] public float executionDuration = 0.25f;

        [Tooltip("Velocidade de execução (ex.: velocidade de investida em unidades/s para golpes com deslocamento).")]
        [Min(0f)] public float executionSpeed = 0f;

        [Tooltip("Distância opcional que o boss avança durante a execução (ex.: ataque aparável com investida).")]
        [Min(0f)] public float dashForwardDistance = 0f;

        [Tooltip("Quantidade de pulsos/repetições dentro deste mesmo padrão (ex.: 2 na Fase 2 para ataque duplo).")]
        [Range(1, 4)] public int pulseCount = 1;

        [Tooltip("Intervalo em segundos entre pulsos quando pulseCount > 1.")]
        [Min(0.05f)] public float intervalBetweenPulses = 0.35f;

        [Tooltip("Tempo de recuperação em segundos após o encerramento do ataque.")]
        [Min(0.1f)] public float recoveryDuration = 0.65f;

        [Header("Alcance e Dano")]
        [Tooltip("Comprimento do feixe (DirectionalLine), raio da explosão (AreaZone) ou alcance frontal (ParryableStrike).")]
        [Min(1f)] public float rangeOrRadius = 11f;

        [Tooltip("Largura da faixa para ataques lineares/direcionais ou largura do golpe aparável.")]
        [Min(0.5f)] public float attackWidth = 2.6f;

        [Tooltip("Se verdadeiro em ataques AreaZone, posiciona a área sobre o jogador em vez de ao redor do boss.")]
        public bool targetPlayerPositionForArea = false;

        [Tooltip("Dano base aplicado ao jogador caso seja atingido.")]
        [Min(1f)] public float damage = 18f;

        [Header("Parry e Consequências")]
        [Tooltip("Define se este padrão pode ser aparado pelo Parry do jogador.")]
        public bool isParryable = false;

        [Tooltip("Duração padrão de stagger no boss caso este golpe seja aparado (sobrescreve ou combina com o parry).")]
        [Min(0.5f)] public float staggerDurationOnParry = 2.4f;

        [Tooltip("Se verdadeiro, expõe o ponto fraco do boss automaticamente ao sofrer parry neste golpe.")]
        public bool exposeWeakPointOnParry = true;

        [Tooltip("Duração da janela de ponto fraco aberta após um parry bem-sucedido.")]
        [Min(0.5f)] public float weakPointDurationOnParry = 2.4f;

        [Header("Vulnerabilidade Pós-Ataque")]
        [Tooltip("Se verdadeiro, o boss entra em estado Vulnerable expondo o ponto fraco após concluir este ataque.")]
        public bool exposeWeakPointAfterCompletion = false;

        [Tooltip("Duração em segundos da janela de vulnerabilidade após este ataque.")]
        [Min(0.5f)] public float weakPointDurationAfterCompletion = 2.2f;

        [Header("Indicador Visual de Perigo")]
        [Tooltip("Cor do indicador durante a fase de antecipação (dourado para aparáveis, vermelho/laranja para não aparáveis).")]
        public Color telegraphColor = new Color(1f, 0.25f, 0.2f, 0.4f);

        [Tooltip("Cor vibrante exibida durante o momento ativo de dano.")]
        public Color activeDamageColor = new Color(1f, 0.12f, 0.12f, 0.88f);
    }
}
