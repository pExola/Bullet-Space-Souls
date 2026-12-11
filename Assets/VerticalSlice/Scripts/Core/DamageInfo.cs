using UnityEngine;

namespace VerticalSlice.Core
{
    /// <summary>
    /// Estrutura imutável que descreve uma instância de dano em trânsito
    /// entre um atacante e um alvo através do <see cref="DamageSystem"/>.
    /// </summary>
    public struct DamageInfo
    {
        /// <summary>GameObject responsável por originar o dano.</summary>
        public GameObject Source;

        /// <summary>Facção de quem originou o dano.</summary>
        public CombatTeam SourceTeam;

        /// <summary>Valor base de dano antes da aplicação de multiplicadores.</summary>
        public float BaseAmount;

        /// <summary>Multiplicador acumulado (ex.: bônus de ponto fraco ou crítico).</summary>
        public float Multiplier;

        /// <summary>Categoria do ataque para regras específicas de combate.</summary>
        public DamageType Type;

        /// <summary>Ponto no mundo onde o impacto ocorreu.</summary>
        public Vector2 HitPoint;

        /// <summary>Direção normalizada do golpe (útil para feedback ou empurrão).</summary>
        public Vector2 HitDirection;

        /// <summary>Define se este golpe específico pode ser aparado pelo sistema de Parry.</summary>
        public bool IsParryable;

        /// <summary>Referência opcional ao controlador do golpe para receber notificação de Parry bem-sucedido.</summary>
        public IParryable ParrySource;

        /// <summary>Quando verdadeiro, ignora janelas comuns de invulnerabilidade.</summary>
        public bool BypassInvulnerability;

        /// <summary>Indica se o impacto atingiu diretamente um ponto fraco.</summary>
        public bool IsWeakPointHit;

        /// <summary>Valor final calculado após aplicar o multiplicador, nunca negativo.</summary>
        public float FinalAmount => Mathf.Max(0f, BaseAmount * (Multiplier <= 0f ? 1f : Multiplier));

        /// <summary>
        /// Cria uma estrutura <see cref="DamageInfo"/> com multiplicador padrão 1.
        /// </summary>
        public static DamageInfo Create(
            GameObject source,
            CombatTeam sourceTeam,
            float baseAmount,
            DamageType type,
            Vector2 hitPoint,
            Vector2 hitDirection,
            bool isParryable = false,
            IParryable parrySource = null,
            float multiplier = 1f)
        {
            return new DamageInfo
            {
                Source = source,
                SourceTeam = sourceTeam,
                BaseAmount = baseAmount,
                Multiplier = multiplier <= 0f ? 1f : multiplier,
                Type = type,
                HitPoint = hitPoint,
                HitDirection = hitDirection.sqrMagnitude > 0.0001f ? hitDirection.normalized : Vector2.right,
                IsParryable = isParryable,
                ParrySource = parrySource,
                BypassInvulnerability = false,
                IsWeakPointHit = false
            };
        }
    }

    /// <summary>
    /// Resultado retornado pelo <see cref="DamageSystem"/> após processar uma tentativa de dano.
    /// Permite que armas, projéteis e ataques do boss reajam de forma consistente ao desfecho.
    /// </summary>
    public struct DamageResult
    {
        /// <summary>Verdadeiro se o dano foi efetivamente descontado da vida do alvo.</summary>
        public bool DamageApplied;

        /// <summary>Valor final efetivamente subtraído da vida do alvo.</summary>
        public float FinalDamage;

        /// <summary>Verdadeiro se o golpe foi anulado por invulnerabilidade (ex.: esquiva).</summary>
        public bool BlockedByInvulnerability;

        /// <summary>Verdadeiro se o golpe foi aparado pelo jogador.</summary>
        public bool WasParried;

        /// <summary>Verdadeiro se o golpe acertou um ponto fraco.</summary>
        public bool HitWeakPoint;

        /// <summary>Verdadeiro se o golpe causou a morte do alvo.</summary>
        public bool TargetDied;
    }
}
