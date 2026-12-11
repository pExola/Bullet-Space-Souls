namespace VerticalSlice.Core
{
    /// <summary>
    /// Classifica a natureza de um ataque para aplicação de regras de multiplicadores,
    /// resistências, pontos fracos e telemetria visual.
    /// </summary>
    public enum DamageType
    {
        /// <summary>Ataque corpo a corpo do jogador.</summary>
        PlayerMelee = 0,

        /// <summary>Projétil disparado pelo ataque à distância do jogador.</summary>
        PlayerRanged = 1,

        /// <summary>Ataque linear ou direcional executado pelo boss.</summary>
        BossDirectional = 2,

        /// <summary>Ataque em área executado pelo boss.</summary>
        BossArea = 3,

        /// <summary>Ataque do boss desenhado para oferecer janela de parry.</summary>
        BossParryable = 4,

        /// <summary>Perigo ambiental presente na arena (ex.: Fase 2).</summary>
        ArenaHazard = 5
    }
}
