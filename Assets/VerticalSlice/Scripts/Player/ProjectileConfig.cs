using UnityEngine;

namespace VerticalSlice.Player
{
    /// <summary>
    /// Configuração reutilizável (ScriptableObject) para projéteis do jogador.
    /// Permite criar diferentes variações de ataque à distância (rápido, perfurante, pesado)
    /// diretamente no Editor sem alterar o código do sistema de disparo.
    /// </summary>
    [CreateAssetMenu(fileName = "ProjectileConfig_Default", menuName = "Vertical Slice/Player/Projectile Config")]
    public class ProjectileConfig : ScriptableObject
    {
        [Header("Identificação")]
        [Tooltip("Nome descritivo deste tipo de projétil.")]
        public string projectileName = "Precision Bolt";

        [Header("Dano e Precisão")]
        [Tooltip("Dano base causado pelo projétil ao atingir um alvo comum.")]
        [Min(1f)] public float damage = 14f;

        [Tooltip("Multiplicador adicional exclusivo deste projétil quando acerta um ponto fraco do boss.")]
        [Min(1f)] public float weakPointExtraMultiplier = 1.25f;

        [Header("Balística")]
        [Tooltip("Velocidade linear de deslocamento do projétil em unidades Unity por segundo.")]
        [Min(1f)] public float speed = 22f;

        [Tooltip("Distância máxima percorrida antes de o projétil ser destruído.")]
        [Min(1f)] public float maxRange = 24f;

        [Tooltip("Tempo máximo de vida em segundos (proteção adicional contra projéteis presos).")]
        [Min(0.1f)] public float maxLifetime = 2.0f;

        [Tooltip("Quantidade de alvos que o projétil pode atravessar antes de desaparecer (0 = desaparece no primeiro acerto).")]
        [Min(0)] public int pierceCount = 0;

        [Header("Apresentação Greybox")]
        [Tooltip("Escala visual geométrica do projétil.")]
        public Vector2 visualScale = new Vector2(0.38f, 0.38f);

        [Tooltip("Raio do CircleCollider2D usado na detecção de impacto.")]
        [Min(0.05f)] public float colliderRadius = 0.22f;

        [Tooltip("Cor provisória do projétil para leitura clara na arena.")]
        public Color projectileColor = new Color(0.2f, 0.95f, 1f, 1f);
    }
}
