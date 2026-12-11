using UnityEngine;

namespace VerticalSlice.Core
{
    /// <summary>
    /// Contrato implementado por qualquer entidade ou sub-região (como um ponto fraco)
    /// capaz de receber dano através do <see cref="DamageSystem"/>.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>Facção à qual este alvo pertence.</summary>
        CombatTeam Team { get; }

        /// <summary>Indica se a entidade ainda está viva e apta a receber dano.</summary>
        bool IsAlive { get; }

        /// <summary>Indica se a entidade está temporariamente imune a dano.</summary>
        bool IsInvulnerable { get; }

        /// <summary>Transform principal do alvo para posicionamento de feedback e cálculos espaciais.</summary>
        Transform TargetTransform { get; }

        /// <summary>
        /// Permite ao alvo aplicar modificadores próprios (como resistência ou multiplicador de ponto fraco)
        /// e descontar o dano já validado pelo <see cref="DamageSystem"/>.
        /// </summary>
        /// <param name="info">Dados do golpe recebidos pelo sistema central de dano.</param>
        /// <returns>Resultado consolidado da aplicação do dano.</returns>
        DamageResult ApplyDamage(DamageInfo info);
    }
}
