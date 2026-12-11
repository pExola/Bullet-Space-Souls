using UnityEngine;

namespace VerticalSlice.Core
{
    /// <summary>
    /// Contrato implementado por atacantes (como o Boss ou padrões de ataque específicos)
    /// que podem reagir quando um golpe aparável é interceptado pelo Parry do jogador.
    /// </summary>
    public interface IParryable
    {
        /// <summary>Indica se o ataque atual ainda está em uma janela válida para sofrer parry.</summary>
        bool CanBeParried { get; }

        /// <summary>
        /// Notifica o atacante de que seu golpe foi aparado com sucesso.
        /// </summary>
        /// <param name="parrier">GameObject do jogador que executou o parry.</param>
        /// <param name="staggerDuration">Duração sugerida de interrupção/stagger configurada no parry.</param>
        void OnParried(GameObject parrier, float staggerDuration);
    }
}
