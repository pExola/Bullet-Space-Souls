using System;
using UnityEngine;

namespace VerticalSlice.Core
{
    /// <summary>
    /// Interface opcional implementada por sistemas defensivos capazes de interceptar golpes
    /// antes que o dano chegue ao <see cref="HealthSystem"/> (como o Parry do jogador).
    /// </summary>
    public interface IDamageInterceptor
    {
        /// <summary>
        /// Avalia se o golpe recebido foi interceptado (ex.: aparado com sucesso).
        /// </summary>
        /// <param name="info">Informações do ataque em trânsito.</param>
        /// <param name="result">Resultado preenchido caso o golpe seja interceptado.</param>
        /// <returns>Verdadeiro se o golpe foi bloqueado/aparado e não deve prosseguir para o alvo.</returns>
        bool TryInterceptDamage(DamageInfo info, out DamageResult result);
    }

    /// <summary>
    /// Ponto central de validação e aplicação de dano entre jogador, projéteis, boss e perigos da arena.
    /// Garante regras consistentes para facções, parry, invulnerabilidade e pontos fracos.
    /// </summary>
    public static class DamageSystem
    {
        /// <summary>
        /// Evento global opcional disparado sempre que qualquer golpe é processado com sucesso ou aparado.
        /// Útil para feedback de interface, depuração e telemetria de combate.
        /// </summary>
        public static event Action<IDamageable, DamageInfo, DamageResult> OnDamageProcessed;

        /// <summary>
        /// Valida e aplica um golpe contra um alvo <see cref="IDamageable"/>.
        /// Fluxo de validação:
        /// 1. Ignora alvos nulos, mortos ou da mesma facção (exceto Neutral).
        /// 2. Consulta interceptadores defensivos no alvo (ex.: PlayerParry).
        /// 3. Verifica invulnerabilidade (ex.: Dodge i-frames ou pós-dano).
        /// 4. Entrega o dano para o alvo (ou ponto fraco) aplicar multiplicadores e subtrair vida.
        /// </summary>
        /// <param name="target">Entidade ou ponto fraco atingido.</param>
        /// <param name="info">Dados completos do golpe.</param>
        /// <returns>Estrutura <see cref="DamageResult"/> descrevendo o desfecho do impacto.</returns>
        public static DamageResult ApplyDamage(IDamageable target, DamageInfo info)
        {
            if (target == null || !target.IsAlive)
            {
                return default;
            }

            // Impede dano entre entidades da mesma facção (mantendo Neutral livre para alvos de teste).
            if (info.SourceTeam != CombatTeam.Neutral && target.Team == info.SourceTeam)
            {
                return default;
            }

            // Verifica interceptadores defensivos no GameObject do alvo (ex.: Parry do jogador)
            // antes de checar invulnerabilidade comum, garantindo que um parry bem sincronizado tenha prioridade.
            if (target.TargetTransform != null &&
                target.TargetTransform.TryGetComponent<IDamageInterceptor>(out var interceptor))
            {
                if (interceptor.TryInterceptDamage(info, out var interceptedResult))
                {
                    OnDamageProcessed?.Invoke(target, info, interceptedResult);
                    return interceptedResult;
                }
            }

            // Verifica imunidade temporária caso o ataque não ignore invulnerabilidade.
            if (target.IsInvulnerable && !info.BypassInvulnerability)
            {
                var blockedResult = new DamageResult
                {
                    BlockedByInvulnerability = true,
                    HitWeakPoint = info.IsWeakPointHit
                };
                OnDamageProcessed?.Invoke(target, info, blockedResult);
                return blockedResult;
            }

            DamageResult finalResult = target.ApplyDamage(info);
            OnDamageProcessed?.Invoke(target, info, finalResult);
            return finalResult;
        }
    }
}
