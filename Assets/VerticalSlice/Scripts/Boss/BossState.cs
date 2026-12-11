namespace VerticalSlice.Boss
{
    /// <summary>
    /// Estados da máquina de estados finita do Boss, controlada exclusivamente pelo <see cref="BossController"/>.
    /// </summary>
    public enum BossState
    {
        /// <summary>Aguardando intervalo entre padrões e reposicionando-se suavemente.</summary>
        Idle = 0,

        /// <summary>Preparando e comunicando visualmente um ataque através de indicadores geométricos.</summary>
        Telegraph = 1,

        /// <summary>Executando efetivamente a janela ativa do padrão de ataque.</summary>
        Attacking = 2,

        /// <summary>Recuperando-se após a execução do ataque.</summary>
        Recovery = 3,

        /// <summary>Expondo o ponto fraco (Weak Point) para punição do jogador.</summary>
        Vulnerable = 4,

        /// <summary>Interrompido temporariamente após sofrer um Parry bem-sucedido.</summary>
        Stagger = 5,

        /// <summary>Boss derrotado — interrompe toda a IA e ataques.</summary>
        Dead = 6
    }
}
