namespace VerticalSlice.Core
{
    /// <summary>
    /// Identifica a facção de uma entidade de combate para evitar fogo amigo
    /// sem depender de alterações globais na matriz de layers do projeto.
    /// </summary>
    public enum CombatTeam
    {
        /// <summary>Entidade neutra (pode ser atingida por qualquer facção, como alvos de teste).</summary>
        Neutral = 0,

        /// <summary>Facção do jogador e seus projéteis.</summary>
        Player = 1,

        /// <summary>Facção do boss e seus ataques/perigos.</summary>
        Boss = 2
    }
}
