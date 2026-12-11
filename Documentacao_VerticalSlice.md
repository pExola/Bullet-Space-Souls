# Documentação Técnica — Vertical Slice de Combate contra Boss 2D

Manual completo de arquitetura, manutenção e experimentação de Game Design do protótipo **Bullet Space — Boss Fight Vertical Slice**, desenvolvido em **Unity 6000.7.0f1 (URP 2D)**.

- **Cena principal do Vertical Slice:** `Assets/VerticalSlice/Scenes/BossFight_VerticalSlice.unity`
- **Pasta isolada do protótipo:** `Assets/VerticalSlice/`
- **Cena original preservada (intocada):** `Assets/Scenes/SampleScene.unity`

---

## 16.1. Visão Geral

### Objetivo
Entregar um vertical slice jogável, modular e totalmente editável pelo Inspector de um combate **2D Top-Down híbrido (Melee + Ranged)** contra um **Boss de duas fases**, combinando princípios de design de *Eldest Souls* (combate corpo a corpo de ritmo firme e leitura clara), *Titan Souls* (vulnerabilidades letais e posicionamento preciso) e *Nano Apostle* (pontos fracos temporários / Destruction Points e parry recompensador).

Todo o protótipo utiliza **greybox nativo** (formas geométricas do pacote `com.unity.2d.sprite` com material `URP/2D/Sprite-Unlit-Default`), sem assets artísticos ou dependências externas extras.

### Arquitetura e Organização de Pastas
```text
Assets/VerticalSlice/
├── Data/                   # ScriptableObjects (projétil, 6 padrões de ataque, Fase 1 e Fase 2)
├── Input/                  # VerticalSlice_InputActions.inputactions (mapa Combat configurável)
├── Materials/              # Greybox_SpriteUnlit.mat (URP 2D Unlit)
├── Prefabs/                # PlayerProjectile.prefab
├── Scenes/                 # BossFight_VerticalSlice.unity
└── Scripts/
    ├── Arena/              # ArenaBounds, ArenaHazardZone
    ├── Boss/               # BossState, BossAttackPatternData, BossPhaseConfig,
    │                       # BossController, BossAttackSelector, BossAttackExecutor,
    │                       # BossWeakPoint, BossTelegraphVisualizer
    ├── Camera/             # TopDownCameraController
    ├── Core/               # CombatTeam, DamageType, DamageInfo, IDamageable,
    │                       # IParryable, HealthSystem, DamageSystem, CombatEncounterManager
    ├── Player/             # PlayerInputReader, PlayerStateController, PlayerMovement,
    │                       # PlayerMeleeCombat, PlayerRangedCombat, PlayerProjectile,
    │                       # ProjectileConfig, PlayerDodge, PlayerParry
    └── UI/                 # CombatHUDController, EndScreenController
```

### Relação entre Sistemas
```mermaid
flowchart LR
    Input["PlayerInputReader (Input System)"] --> PState["PlayerStateController"]
    PState --> PMove["PlayerMovement"]
    PState --> PMelee["PlayerMeleeCombat"]
    PState --> PRanged["PlayerRangedCombat -> PlayerProjectile"]
    PState --> PDodge["PlayerDodge"]
    PState --> PParry["PlayerParry (IDamageInterceptor)"]

    PMelee --> DmgSys["DamageSystem"]
    PRanged --> DmgSys
    BExec["BossAttackExecutor (IParryable)"] --> DmgSys
    Hazard["ArenaHazardZone"] --> DmgSys

    DmgSys --> PParry
    DmgSys --> PHealth["Player HealthSystem"]
    DmgSys --> BHealth["Boss HealthSystem"]
    DmgSys --> WeakPt["BossWeakPoint (IDamageable)"]
    WeakPt --> BHealth

    BSelect["BossAttackSelector"] --> BCtrl["BossController (FSM + Fases)"]
    BCtrl --> BExec
    BCtrl --> WeakPt
    BCtrl --> Hazard
    BExec --> Telegraph["BossTelegraphVisualizer"]

    PHealth --> Enc["CombatEncounterManager"]
    BHealth --> Enc
    Enc --> HUD["CombatHUDController & EndScreenController"]
    PState --> HUD
    BCtrl --> HUD
    Arena["ArenaBounds"] --> Cam["TopDownCameraController"]
    Arena --> BCtrl
```

### Decisões Técnicas Registradas
1. **Isolamento total do projeto original:** `SampleScene.unity`, `InputSystem_Actions.inputactions`, `TagManager.asset` e `Physics2D.gravity` globais foram preservados sem alterações.
2. **Physics2D Clássico (`Rigidbody2D` + `Collider2D`):** escolhido pela facilidade de inspeção e prototipagem no Inspector. Como `Physics2D.gravity` global é `(0, -9.81)`, cada `Rigidbody2D` configura `gravityScale = 0f` localmente. Como `Physics2D.autoSyncTransforms` é `false` na Unity 6, teleports, exposição do ponto fraco e deslocamentos cinemáticos do boss chamam `Physics2D.SyncTransforms()` para evitar atraso de colisão em 1 frame.
3. **New Input System exclusivo (`activeInputHandler = 1`):** todo input passa por `VerticalSlice_InputActions.inputactions` e `EventSystem` utiliza `InputSystemUIInputModule`. A mira por mouse tem prioridade absoluta sempre que `useMouseAim` está ativo, mesmo segurando `WASD` com o cursor parado.
4. **Dano centralizado e desacoplado:** todo dano percorre `DamageSystem.ApplyDamage()`, que aplica em ordem: filtro de facção (`CombatTeam`) -> interceptador defensivo (`PlayerParry`) -> checagem de invulnerabilidade (`PlayerDodge` / pós-dano) -> multiplicadores do alvo/ponto fraco (`BossWeakPoint` / `HealthSystem`).
5. **UI em uGUI responsivo:** `CanvasScaler` em `Scale With Screen Size` (`1920x1080`, `Match = 0.5`), `TextMeshPro` (`LiberationSans SDF`) e âncoras ajustadas para zero sobreposição em `16:9`, `16:10`, `4:3` e `21:9`.

### Fluxo de Combate
1. O jogador entra na arena fechada (`32 x 22`) com 4 ferramentas independentes: **Melee** (`LMB / J`), **Ranged** (`RMB / K`), **Dodge** (`Space / Left Shift`) e **Parry** (`Q / E / MMB`).
2. O Boss (`ARCONTE DO VAZIO`, `450 HP`) inicia na **Fase 1 — Sentinela** executando 3 padrões distintos, todos precedidos por telegraph geométrico progressivo:
   - **Feixe Direcional** (vermelho, linear, não aparável).
   - **Colapso de Área** (laranja-vermelho, circular sobre o jogador, expõe o Ponto Fraco ao terminar).
   - **Investida Aparável** (dourado vibrante, **aparável**: permite escolher entre aparar para provocar `Stagger` + abrir o Ponto Fraco, ou esquivar).
3. Quando o **Ponto Fraco** (losango magenta pulsante) se expõe, ataques **Ranged** (e **Melee** à curta distância) aplicam multiplicadores combinados de dano alto.
4. Ao atingir **<= 55% de vida**, o Boss transita para a **Fase 2 — Sobrecarga**: ativa 4 zonas de perigo nos cantos da arena (`Phase2Hazards`), substitui os padrões por ataques em pulso duplo (`Rajada Direcional Dupla`, `Erupção em Cadeia`) e uma investida aparável mais agressiva (`Estocada Sobrecarga`), reduz intervalos ociosos e diminui janelas gratuitas de vulnerabilidade — valorizando ainda mais o Parry.
5. Ao zerar a vida do Boss (**Vitória**) ou do Jogador (**Derrota**), a tela final é exibida e o confronto pode ser reiniciado instantaneamente clicando no botão ou pressionando **`R`**.

---

## 16.2. Hierarquia da Cena (`BossFight_VerticalSlice.unity`)

```text
BossFight_VerticalSlice
├── Systems
│   ├── CombatEncounterManager
│   └── EventSystem
├── Environment
│   └── Arena
│       ├── ArenaFloor
│       ├── ArenaCenterGuide
│       ├── ArenaWalls
│       │   ├── Wall_North
│       │   ├── Wall_South
│       │   ├── Wall_East
│       │   └── Wall_West
│       └── Phase2Hazards
│           ├── HazardZone_NW
│           ├── HazardZone_NE
│           ├── HazardZone_SW
│           └── HazardZone_SE
├── Player
│   └── PlayerCharacter
│       ├── BodyVisual
│       ├── OrientationPivot
│       │   ├── AimIndicator
│       │   └── ProjectileSpawnPoint
│       │       └── MuzzleFlashVisual
│       ├── MeleeHitboxVisual
│       └── ParryShieldVisual
├── Boss
│   ├── BossCharacter
│   │   ├── BodyVisual
│   │   │   └── CoreAccentVisual
│   │   └── WeakPoint
│   └── BossTelegraphVisualizer
│       ├── RectTelegraph
│       │   └── RectFill
│       └── CircleTelegraph
│           └── CircleFill
├── Camera
│   └── Main Camera
└── UI
    └── CombatCanvas
        ├── PlayerHUD (PlayerHealthTrack -> PlayerHealthFill, PlayerHealthText)
        ├── BossHUD (BossNameText, BossPhaseText, BossHealthTrack -> BossHealthFill, Phase2ThresholdMarker, BossHealthText)
        ├── AbilityIndicators (RangedIndicator, DodgeIndicator, ParryIndicator)
        ├── ControlsHint (ControlsHintText)
        ├── ParrySuccessBanner (ParrySuccessText)
        ├── VulnerabilityBanner (VulnerabilityText)
        ├── VictoryPanel (Card -> TitleText, SubtitleText, RestartButton -> ButtonText)
        └── DefeatPanel (Card -> TitleText, SubtitleText, RestartButton -> ButtonText)
```

### Detalhamento por GameObject

| GameObject | Grupo | Função | Componentes / Scripts | Dependências Principais |
|---|---|---|---|---|
| `CombatEncounterManager` | `Systems` | Controla Vitória, Derrota e Reinicialização limpa do confronto. | `CombatEncounterManager` | `PlayerCharacter`, `BossCharacter`, `Arena`, `Main Camera` |
| `EventSystem` | `Systems` | Processa cliques e navegação da interface uGUI via New Input System. | `EventSystem`, `InputSystemUIInputModule` | Pacote `com.unity.inputsystem` |
| `Arena` | `Environment` | Define dimensões jogáveis, limites de câmera e spawns. | `ArenaBounds` | `ArenaFloor`, `Wall_North/South/East/West` |
| `ArenaFloor` / `ArenaCenterGuide` | `Environment` | Piso da arena e círculo de referência espacial central. | `SpriteRenderer` | `Greybox_SpriteUnlit.mat` |
| `Wall_North/South/East/West` | `Environment` | Paredes físicas que bloqueiam jogador e destroem projéteis. | `SpriteRenderer`, `BoxCollider2D` | Redimensionados por `ArenaBounds` |
| `HazardZone_NW/NE/SW/SE` | `Environment` | Zonas de perigo com antecipação visual ativadas apenas na Fase 2. | `SpriteRenderer`, `BoxCollider2D (Trigger)`, `ArenaHazardZone` | Controlados por `BossController` |
| `PlayerCharacter` | `Player` | Entidade jogável raiz (física, vida, input e 4 ferramentas). | `Rigidbody2D`, `CircleCollider2D`, `HealthSystem`, `PlayerInputReader`, `PlayerMovement`, `PlayerMeleeCombat`, `PlayerRangedCombat`, `PlayerDodge`, `PlayerParry`, `PlayerStateController` | `VerticalSlice_InputActions`, `Main Camera`, `PlayerProjectile.prefab`, `ProjectileConfig_Default`, filhos visuais |
| `BodyVisual` | `Player` | Círculo ciano que muda de cor conforme estado (dodge i-frames, dano, morto). | `SpriteRenderer` | Referenciado em `PlayerStateController` |
| `OrientationPivot` / `AimIndicator` | `Player` | Rotaciona na direção da mira exibindo seta triangular frontal. | `Transform`, `SpriteRenderer` | Referenciado em `PlayerMovement` |
| `ProjectileSpawnPoint` / `MuzzleFlashVisual` | `Player` | Ponto de origem e flash momentâneo do ataque ranged. | `Transform`, `SpriteRenderer` | Referenciado em `PlayerRangedCombat` |
| `MeleeHitboxVisual` | `Player` | Retângulo provisório que espelha exatamente tamanho/rotação da hitbox melee. | `SpriteRenderer` | Referenciado em `PlayerMeleeCombat` |
| `ParryShieldVisual` | `Player` | Anel/círculo translúcido que comunica janela ativa (dourado), sucesso (verde) e falha (vermelho). | `SpriteRenderer` | Referenciado em `PlayerParry` |
| `BossCharacter` | `Boss` | Entidade raiz do Boss (máquina de estados, fases, seleção e execução). | `Rigidbody2D (Kinematic)`, `CircleCollider2D`, `HealthSystem`, `BossAttackSelector`, `BossAttackExecutor`, `BossController` | `BossPhase1_Config`, `BossPhase2_Config`, `PlayerCharacter`, `WeakPoint`, `Arena`, `BossTelegraphVisualizer`, `Phase2Hazards` |
| `BodyVisual` / `CoreAccentVisual` | `Boss` | Hexágono principal e núcleo interno que mudam de cor por fase/estado. | `SpriteRenderer` | Referenciado em `BossController` |
| `WeakPoint` | `Boss` | Ponto fraco magenta pulsante exposto sob demanda (`IDamageable`). | `SpriteRenderer`, `CircleCollider2D (Trigger)`, `BossWeakPoint` | `BossCharacter` (`HealthSystem`) |
| `BossTelegraphVisualizer` | `Boss` | Desenha indicadores progressivos retangulares (`RectTelegraph`) e circulares (`CircleTelegraph`). | `BossTelegraphVisualizer`, filhos com `SpriteRenderer` | Referenciado em `BossAttackExecutor` |
| `Main Camera` | `Camera` | Câmera ortográfica 2D com acompanhamento suave, dead zone e clamping na arena. | `Camera`, `AudioListener`, `TopDownCameraController` | `PlayerCharacter`, `BossCharacter`, `Arena` |
| `CombatCanvas` | `UI` | Raiz de toda a HUD e telas de Vitória/Derrota. | `Canvas`, `CanvasScaler`, `GraphicRaycaster`, `CombatHUDController`, `EndScreenController` | `PlayerCharacter`, `BossCharacter`, `CombatEncounterManager`, filhos uGUI |

---

## 16.3. Componentes e Parâmetros Configuráveis

### Player — `PlayerCharacter`

#### `HealthSystem` (Player)
| Parâmetro (Inspector) | Tipo | Inicial | Unidade | O que controla | Consequência no Gameplay | Relação |
|---|---|---|---|---|---|---|
| `Team` | `CombatTeam` | `Player` | Enum | Facção da entidade | Evita fogo amigo de próprios projéteis | Usado por `DamageSystem` |
| `Max Health` | `float` | `100` | HP | Vida máxima do jogador | Aumenta/reduz margem de erro antes da derrota | Atualiza barra `PlayerHUD` |
| `Post Hit Invulnerability Duration` | `float` | `0.35` | s | Imunidade após sofrer dano | Evita perder toda a vida em golpes rápidos consecutivos | Independente de `PlayerDodge` |
| `Incoming Damage Multiplier` | `float` | `1.0` | x | Multiplicador global de dano recebido | Permite criar modo fácil (`0.5`) ou difícil (`1.5`) | Multiplica dano de todos os golpes |

#### `PlayerInputReader`
| Parâmetro (Inspector) | Tipo | Inicial | Unidade | O que controla | Consequência no Gameplay | Relação |
|---|---|---|---|---|---|---|
| `Input Actions` | `InputActionAsset` | `VerticalSlice_InputActions` | Asset | Mapeamento de teclas/botões | Permite trocar controles sem programar | Usado por todas as ações |
| `Use Mouse Aim` | `bool` | `true` | Bool | Prioridade absoluta da mira pelo cursor | Desmarcar faz a mira seguir o teclado/direcional | Interage com `PlayerMovement` |
| `Aim Dead Zone` | `float` | `0.15` | 0–1 | Zona morta de analógico/fallback | Evita drift em controles | Usado em Gamepad |

#### `PlayerMovement`
| Parâmetro (Inspector) | Tipo | Inicial | Unidade | O que controla | Consequência no Gameplay | Relação |
|---|---|---|---|---|---|---|
| `Move Speed` | `float` | `7.5` | unid/s | Velocidade base em 8 direções | Controla agilidade para reposicionar e sair de áreas | Reduzida por multiplicadores de ataque/parry |
| `Use Acceleration` | `bool` | `true` | Bool | Liga aceleração/frenagem suave | Desligar deixa o controle 100% instantâneo (arcade) | Usa `Acceleration`/`Deceleration` |
| `Acceleration` | `float` | `55` | unid/s² | Rapidez para atingir velocidade máxima | Valores baixos deixam sensação "escorregadia" | Ativo se `Use Acceleration = true` |
| `Deceleration` | `float` | `65` | unid/s² | Rapidez de parada ao soltar teclas | Valores altos dão precisão para parar fora de hazards | Ativo se `Use Acceleration = true` |
| `Orient Towards Aim` | `bool` | `true` | Bool | Orienta visual pela mira ou movimento | Mantém leitura clara de para onde o golpe sairá | Gira `OrientationPivot` |

#### `PlayerMeleeCombat`
| Parâmetro (Inspector) | Tipo | Inicial | Unidade | O que controla | Consequência no Gameplay | Relação |
|---|---|---|---|---|---|---|
| `Damage` | `float` | `20` | HP | Dano base do golpe melee | Define risco/recompensa de ficar perto do boss | Amplificado por `BossWeakPoint` |
| `Attack Range` | `float` | `1.45` | unid | Distância frontal do centro da hitbox | Controla alcance seguro para golpear | Move `MeleeHitboxVisual` |
| `Hitbox Size` | `Vector2` | `(2.1, 1.3)` | unid | Largura (X) e profundidade (Y) do corte | Facilita ou exige mais precisão no golpe | Escala `MeleeHitboxVisual` |
| `Hitbox Duration` | `float` | `0.14` | s | Tempo ativo causando dano | Janela maior perdoa timing, menor exige precisão | Soma com `Recovery Duration` |
| `Recovery Duration` | `float` | `0.14` | s | Pós-golpe antes de liberar ações | Define comprometimento ("peso") do golpe | Pode ser cancelado pelo `Dodge` |
| `Attack Cooldown` | `float` | `0.42` | s | Intervalo mínimo entre ataques melee | Controla DPS corpo a corpo | Mínimo efetivo = hitbox + recovery |
| `Move Speed Multiplier During Attack` | `float` | `0.45` | 0–1 | Velocidade mantida durante o corte | `0` trava no lugar; `1` permite andar livremente | Enviado a `PlayerMovement` |

#### `PlayerRangedCombat` & `ProjectileConfig_Default.asset`
| Parâmetro (Inspector) | Tipo | Inicial | Unidade | O que controla | Consequência no Gameplay | Relação |
|---|---|---|---|---|---|---|
| `Fire Cooldown` (`PlayerRangedCombat`) | `float` | `0.65` | s | Tempo entre disparos | Impede spam à distância e valoriza timing no Weak Point | Exibido na HUD (`RANGED`) |
| `Recovery Duration` (`PlayerRangedCombat`) | `float` | `0.12` | s | Pausa breve ao disparar | Dá peso ao disparo | Pode ser cancelado por `Dodge` |
| `Damage` (`ProjectileConfig`) | `float` | `14` | HP | Dano base do projétil | Balanceia dano seguro à distância vs melee | Multiplica por `WeakPoint` |
| `Weak Point Extra Multiplier` (`ProjectileConfig`) | `float` | `1.35` | x | Bônus extra do projétil em pontos fracos | Recompensa usar ranged como tiro de precisão | Combina com `BossWeakPoint` |
| `Speed` (`ProjectileConfig`) | `float` | `22` | unid/s | Velocidade linear do projétil | Mais rápido = mais fácil acertar janelas curtas | Independe de `Fire Cooldown` |
| `Max Range` (`ProjectileConfig`) | `float` | `24` | unid | Distância máxima antes de desaparecer | Limita disparos de um extremo ao outro da arena | Combina com `Max Lifetime` |
| `Max Lifetime` (`ProjectileConfig`) | `float` | `2.0` | s | Tempo máximo de vida do projétil | Protege contra projéteis perdidos | Encerra se atingir antes do `Max Range` |
| `Pierce Count` (`ProjectileConfig`) | `int` | `0` | alvos | Quantos alvos atravessa | `0` destrói no 1º impacto | Útil para variações futuras |

#### `PlayerDodge`
| Parâmetro (Inspector) | Tipo | Inicial | Unidade | O que controla | Consequência no Gameplay | Relação |
|---|---|---|---|---|---|---|
| `Dodge Distance` | `float` | `4.2` | unid | Distância percorrida no dash | Controla se consegue escapar de `AreaNova` com 1 dodge | Calcula velocidade se `Derive Speed = true` |
| `Dodge Duration` | `float` | `0.24` | s | Duração total do movimento | Separado de `Invulnerability Duration` | Controla ritmo do dash |
| `Derive Speed From Distance` | `bool` | `true` | Bool | Usa `Distance / Duration` ou `Dodge Speed` manual | Facilita design espacial exato | Alterna com `Dodge Speed` |
| `Invulnerability Start Delay` | `float` | `0.0` | s | Atraso para iniciar i-frames | Permite criar esquivas mais exigentes | Independente de `Dodge Duration` |
| `Invulnerability Duration` | `float` | `0.18` | s | Tempo exato imune a golpes | Valor < `Dodge Duration` cria fim vulnerável real | Comunicado por cor translúcida no Player |
| `Dodge Cooldown` | `float` | `0.85` | s | Recarga após término da esquiva | Impede spam infinito de esquiva | Exibido na HUD (`DODGE`) |
| `Can Cancel Attacks` | `bool` | `true` | Bool | Permite interromper Melee/Ranged para esquivar | `true` dá sensação responsiva estilo Eldest Souls | Afeta `PlayerStateController` |
| `Can Cancel Parry` | `bool` | `false` | Bool | Permite cancelar Parry em andamento | `false` mantém compromisso tático ao tentar aparar | Afeta `PlayerStateController` |

#### `PlayerParry`
| Parâmetro (Inspector) | Tipo | Inicial | Unidade | O que controla | Consequência no Gameplay | Relação |
|---|---|---|---|---|---|---|
| `Parry Window Duration` | `float` | `0.28` | s | Janela ativa que aceita aparar golpes | Maior = mais acessível; menor = mais técnico | Apenas golpes `isParryable = true` |
| `Failed Recovery Duration` | `float` | `0.25` | s | Recuperação ao errar o timing | Pune apertar parry cedo demais | Mantém jogador lento durante falha |
| `Failed Parry Cooldown` | `float` | `1.15` | s | Cooldown após falha ou golpe não aparável | Impede spam de parry | Exibido na HUD (`PARRY`) |
| `Success Parry Cooldown` | `float` | `0.25` | s | Cooldown reduzido após sucesso | Recompensa leitura precisa | Aplicado apenas em sucesso |
| `Boss Stagger Duration` | `float` | `2.2` | s | Stagger mínimo enviado ao boss | Combina com `staggerDurationOnParry` do golpe | Abre janela de punição |
| `Post Parry Brief Protection` | `float` | `0.25` | s | Proteção momentânea após aparar | Evita dano residual no mesmo frame (não é permanente) | Usa `HealthSystem.GrantTimedInvulnerability` |

---

### Boss — `BossCharacter`, `WeakPoint` e ScriptableObjects

#### `HealthSystem` (Boss)
| Parâmetro | Tipo | Inicial | Unidade | O que controla |
|---|---|---|---|---|
| `Team` | `CombatTeam` | `Boss` | Enum | Identifica o boss no `DamageSystem` |
| `Max Health` | `float` | `450` | HP | Vida total do confronto (Fase 2 inicia em 55% = `247.5 HP`) |
| `Post Hit Invulnerability Duration` | `float` | `0` | s | Permite combos rápidos melee + ranged sem perder hits |

#### `BossWeakPoint` (`WeakPoint`)
| Parâmetro | Tipo | Inicial | Unidade | O que controla | Consequência no Gameplay |
|---|---|---|---|---|---|
| `Damage Multiplier` | `float` | `2.2` | x | Multiplicador de dano do ponto fraco | Faz punições no ponto fraco decidirem o ritmo da luta |
| `Ranged Bonus Multiplier` | `float` | `1.15` | x | Bônus adicional exclusivo para projéteis | Incentiva explorar vulnerabilidades com ataque ranged |
| `Allow Melee Hits` | `bool` | `true` | Bool | Permite acertar o ponto fraco com melee | Desmarcar torna o ponto fraco exclusivo de ranged |
| `Max Hits Per Window` | `int` | `0` | hits | Limite de acertos antes de fechar (`0` = janela inteira) | `1` recria sensação de "Destruction Point" único |
| `Orbit Distance` | `float` | `1.65` | unid | Distância do centro do boss ao aparecer | Controla clareza visual e facilidade de acerto |

#### `BossAttackPatternData` (Assets em `Assets/VerticalSlice/Data/BossAttack_*.asset`)
| Parâmetro | Tipo | Unidade | O que controla |
|---|---|---|---|
| `Archetype` | `BossAttackArchetype` | Enum | `DirectionalLine`, `AreaZone` ou `ParryableStrike` |
| `Telegraph Duration` | `float` | s | Tempo de antecipação visual antes de causar dano |
| `Track Player During Telegraph` | `bool` | Bool | Se o aviso persegue o jogador antes de travar a mira |
| `Aim Lock Before Execution` | `float` | s | Tempo final travado para garantir esquiva justa |
| `Execution Duration` | `float` | s | Tempo ativo da área de dano |
| `Dash Forward Distance` | `float` | unid | Investida física executada durante o golpe |
| `Pulse Count` / `Interval Between Pulses` | `int` / `float` | pulsos / s | Repetições dentro do mesmo padrão (usado na Fase 2) |
| `Range Or Radius` / `Attack Width` | `float` | unid | Comprimento/raio e largura do perigo |
| `Damage` | `float` | HP | Dano aplicado ao jogador |
| `Is Parryable` | `bool` | Bool | Define se o golpe pode ser aparado pelo `PlayerParry` |
| `Stagger Duration On Parry` | `float` | s | Tempo de atordoamento ao sofrer parry |
| `Expose Weak Point On Parry` / `After Completion` | `bool` | Bool | Controla quando o Ponto Fraco abre |
| `Telegraph Color` / `Active Damage Color` | `Color` | RGBA | Leitura visual (dourado = aparável; vermelho/laranja = não aparável) |

#### `BossPhaseConfig` (`BossPhase1_Config` e `BossPhase2_Config`)
| Parâmetro | Fase 1 | Fase 2 | Unidade | O que controla |
|---|---|---|---|---|
| `Phase Display Name` | `FASE 1 — SENTINELA` | `FASE 2 — SOBRECARGA` | Texto | Texto exibido na barra do boss |
| `Health Threshold Normalized` | `1.0` | `0.55` | 0–1 | Percentual de vida que ativa a fase |
| `Move Speed` | `3.2` | `4.6` | unid/s | Velocidade de reposicionamento no Idle |
| `Idle Duration Range` | `(0.85, 1.30)` | `(0.50, 0.85)` | s | Intervalo entre ataques |
| `Telegraph Duration Multiplier` | `1.0` | `0.92` | x | Velocidade de antecipação da fase |
| `Recovery Duration Multiplier` | `1.0` | `0.82` | x | Velocidade de recuperação da fase |
| `Attacks Before Guaranteed Vulnerability` | `2` | `3` | ataques | Quantos ataques até abrir janela gratuita de Weak Point |
| `Weak Point Duration Multiplier` | `1.0` | `0.90` | x | Escala da duração das janelas de ponto fraco |
| `Activate Arena Hazards` | `false` | `true` | Bool | Liga as 4 `ArenaHazardZone` nos cantos |

---

### Arena e Câmera

#### `ArenaBounds` (`Environment/Arena`)
| Parâmetro | Tipo | Inicial | Unidade | O que controla |
|---|---|---|---|---|
| `Arena Size` | `Vector2` | `(32, 22)` | unid | Área física jogável interna (redimensiona piso e paredes) |
| `Wall Thickness` | `float` | `1.2` | unid | Espessura das 4 paredes sólidas |
| `Use Independent Camera Bounds` | `bool` | `true` | Bool | Desacopla os limites da câmera dos limites físicos |
| `Camera Bounds Size` | `Vector2` | `(32, 22)` | unid | Limite externo que a câmera jamais ultrapassa |
| `Player Spawn Offset` / `Boss Spawn Offset` | `Vector2` | `(0, -6.5)` / `(0, 4.5)` | unid | Pontos de spawn ao iniciar/reiniciar |

#### `TopDownCameraController` (`Camera/Main Camera`)
| Parâmetro | Tipo | Inicial | Unidade | O que controla |
|---|---|---|---|---|
| `Target` | `Transform` | `PlayerCharacter` | Ref | Alvo acompanhado (pode ser trocado em runtime via `SetTarget`) |
| `Smooth Time` | `float` | `0.18` | s | Suavização `SmoothDamp` (menor = acompanha mais colado) |
| `Max Follow Speed` | `float` | `35` | unid/s | Limite de velocidade da câmera |
| `Follow Offset` | `Vector2` | `(0, 0)` | unid | Offset horizontal/vertical fixo em relação ao alvo |
| `Dead Zone Size` | `Vector2` | `(1.6, 1.0)` | unid | Área central sem movimento da câmera para evitar micro-oscilações |
| `Orthographic Size` | `float` | `8.5` | unid | Zoom vertical (metade da altura visível) |
| `Enable Dynamic Zoom` | `bool` | `false` | Bool | Preparado para zoom dinâmico futuro; desligado por padrão |
| `Clamp To Bounds` | `bool` | `true` | Bool | Garante que nenhuma borda exiba fora de `ArenaBounds.CameraWorldRect` |

---

## 16.4. Referência dos Scripts

| Script | GameObject | Responsabilidade | Métodos Principais | Orientações de Modificação |
|---|---|---|---|---|
| `HealthSystem.cs` | `PlayerCharacter`, `BossCharacter` | Gerencia vida, imunidades nomeadas, resistências e eventos de UI. | `ApplyDamage`, `SetExternalInvulnerability`, `GrantTimedInvulnerability`, `ResetHealth` | Novos buffs de defesa devem usar `SetExternalInvulnerability("MeuID", true)`. |
| `DamageSystem.cs` | Estático (`Core`) | Centraliza validação de facção, parry, invulnerabilidade e aplicação de dano. | `ApplyDamage(IDamageable, DamageInfo)` | Qualquer nova arma/habilidade deve enviar dano exclusivamente por aqui. |
| `CombatEncounterManager.cs` | `Systems/CombatEncounterManager` | Controla Vitória, Derrota e reinício completo sem recarregar cena. | `RestartEncounter` | Adicione aqui reset de novos objetos de arena (ex.: projéteis do boss). |
| `PlayerInputReader.cs` | `PlayerCharacter` | Lê `VerticalSlice_InputActions`, prioriza mira do mouse e dispara eventos. | `UpdateAimDirection`, `SetInputActionAsset` | Para novos botões, adicione no `.inputactions` e crie um novo `event Action`. |
| `PlayerMovement.cs` | `PlayerCharacter` | Movimentação 8 direções normalizada com `Rigidbody2D` (`gravityScale = 0`). | `SetInputs`, `SetSpeedMultiplier`, `SetVelocityOverride` | Mantém-se independente dos ataques; ajuste apenas física/orientação aqui. |
| `PlayerMeleeCombat.cs` | `PlayerCharacter` | Executa golpe corpo a corpo com `Physics2D.OverlapBox`, anti multi-hit e visual. | `TryAttack`, `CancelAttack`, `ResetState` | Para combos futuros, adicione um array de dados de golpe trocando dano/tamanho por passo. |
| `PlayerRangedCombat.cs` | `PlayerCharacter` | Controla cooldown, spawn e flash de projéteis usando `ProjectileConfig`. | `TryFire`, `SetProjectileConfig`, `ResetState` | Troque `activeProjectileConfig` para alterar o projétil sem mexer no código. |
| `PlayerProjectile.cs` | `PlayerProjectile.prefab` | Move projétil cinemático, controla alcance/vida e acerta WeakPoint/Boss/Paredes. | `Initialize`, `OnTriggerEnter2D` | Comportamentos especiais (ricochete, explosão) podem herdar ou estender `OnTriggerEnter2D`. |
| `PlayerDodge.cs` | `PlayerCharacter` | Controla dash, janela de i-frames independente e cooldown rígido. | `TryStartDodge`, `CancelDodge`, `ResetState` | Ajuste `dodgeDuration` e `invulnerabilityDuration` independentemente no Inspector. |
| `PlayerParry.cs` | `PlayerCharacter` | Intercepta ataques aparáveis (`IDamageInterceptor`), aplica stagger e diferencia sucesso/falha. | `TryStartParry`, `TryInterceptDamage`, `ResetState` | Novas recompensas de parry (ex.: cura ou reset de cooldown) entram no bloco de sucesso de `TryInterceptDamage`. |
| `PlayerStateController.cs` | `PlayerCharacter` | Orquestra prioridades de ação e feedback de cor do jogador. | `ResetPlayer`, `SetCombatControlsEnabled` | Regras de cancelamento entre ações ficam centralizadas nos métodos `Handle*Input`. |
| `BossController.cs` | `BossCharacter` | Único dono da máquina de estados (`BossState`) e das duas fases. | `ResetBoss`, `SetAIActive`, `TransitionToState` | Nunca altere `CurrentState` fora desta classe; dispare eventos nos módulos auxiliares. |
| `BossAttackSelector.cs` | `BossCharacter` | Seleciona o próximo `BossAttackPatternData` por peso evitando repetição imediata. | `SelectNextAttack`, `ResetSelectionHistory` | Para seleção baseada em distância, filtre `validPatterns` usando `Vector2.Distance(bossPosition, playerPosition)`. |
| `BossAttackExecutor.cs` | `BossCharacter` | Executa telegraph, travamento de mira, investida, hitbox 2D e `IParryable`. | `BeginAttack`, `CancelCurrentAttack`, `OnParried` | Para novos arquétipos geométricos (ex.: cone ou projéteis do boss), estenda `BossAttackArchetype` e `EvaluateActiveHitbox`. |
| `BossWeakPoint.cs` | `BossCharacter/WeakPoint` | Expõe ponto fraco temporário e encaminha dano amplificado ao `HealthSystem` do boss. | `Expose`, `Hide`, `ApplyDamage` | Pode limitar hits por janela via `maxHitsPerWindow`. |
| `BossTelegraphVisualizer.cs` | `Boss/BossTelegraphVisualizer` | Renderiza retângulos e círculos progressivos de antecipação. | `ShowRectangle`, `ShowCircle`, `HideAll` | Cores vêm diretamente de cada `BossAttackPatternData`. |
| `ArenaBounds.cs` | `Environment/Arena` | Gerencia dimensões físicas, paredes e limites independentes de câmera. | `ApplyBoundsToGeometry`, `ClampPositionToArena` | Edite `arenaSize` no Inspector para redimensionar piso e paredes automaticamente. |
| `ArenaHazardZone.cs` | `Phase2Hazards/*` | Zonas perigosas com warmup visual e dano periódico ativadas na Fase 2. | `ActivateHazard`, `DeactivateHazard` | Duplique qualquer filho de `Phase2Hazards` e adicione na lista `Phase 2 Arena Hazards` do `BossController`. |
| `TopDownCameraController.cs` | `Camera/Main Camera` | Câmera ortográfica suave com dead zone e bounds. | `SetTarget`, `SetOrthographicSize`, `SnapToTarget` | Ative `Enable Dynamic Zoom` se quiser experimentar zoom adaptativo entre Player e Boss. |
| `CombatHUDController.cs` | `UI/CombatCanvas` | Atualiza barras de vida, fase, cooldowns e banners de feedback. | `ForceRefreshAll` | Basta arrastar referências uGUI caso crie novos indicadores. |
| `EndScreenController.cs` | `UI/CombatCanvas` | Exibe telas de Vitória/Derrota e liga botões de reinício. | `ShowVictoryScreen`, `ShowDefeatScreen`, `HideAllScreens` | Vinculado via `button.onClick` em código no `Awake()`. |

---

## 16.5. Modificações Práticas (Passo a Passo no Editor)

> **Dica geral:** você pode ajustar quase todos os valores abaixo **enquanto o jogo está em Play Mode** para sentir o resultado na hora; lembre-se apenas de anotar os valores preferidos e reaplicá-los após sair do Play Mode (a Unity descarta edições feitas durante Play Mode).

### 1. Aumentar ou diminuir a velocidade do jogador
1. Na **Hierarchy**, expanda `Player` e selecione **`PlayerCharacter`**.
2. No **Inspector**, localize o componente **`Player Movement`**.
3. Altere **`Move Speed`** (padrão: `7.5`).
4. Opcional: ajuste **`Acceleration`** (`55`) e **`Deceleration`** (`65`), ou desmarque **`Use Acceleration`** para resposta 100% instantânea.

### 2. Modificar a velocidade do ataque melee
1. Selecione **`Player/PlayerCharacter`** na Hierarchy.
2. No componente **`Player Melee Combat`**, na seção **Tempos de Combate**:
   - Diminua **`Hitbox Duration`** (`0.14`) e **`Recovery Duration`** (`0.14`) para golpes mais ágeis.
   - Diminua **`Attack Cooldown`** (`0.42`) para permitir golpes em sequência mais rápida (ou aumente para golpes mais pesados).

### 3. Modificar o dano do ataque melee
1. Selecione **`Player/PlayerCharacter`**.
2. No componente **`Player Melee Combat`**, altere o campo **`Damage`** (padrão: `20`).

### 4. Alterar o alcance e a velocidade dos projéteis
1. Na janela **Project**, vá em `Assets/VerticalSlice/Data/` e selecione **`ProjectileConfig_Default`**.
2. No **Inspector**, na seção **Balística**:
   - Altere **`Speed`** (padrão: `22`) para projéteis mais rápidos ou mais lentos.
   - Altere **`Max Range`** (padrão: `24`) e **`Max Lifetime`** (`2.0`) para definir até onde o tiro viaja.
   - Opcional: altere **`Damage`** (`14`) e **`Weak Point Extra Multiplier`** (`1.35`).

### 5. Modificar o cooldown do ataque ranged
1. Selecione **`Player/PlayerCharacter`**.
2. No componente **`Player Ranged Combat`**, altere **`Fire Cooldown`** (padrão: `0.65` segundos). A barra `RANGED` na HUD se adapta automaticamente.

### 6. Alterar a duração e o cooldown da esquiva
1. Selecione **`Player/PlayerCharacter`**.
2. No componente **`Player Dodge`**:
   - Altere **`Dodge Duration`** (padrão: `0.24` s) e **`Dodge Distance`** (`4.2` unidades).
   - Altere **`Dodge Cooldown`** (padrão: `0.85` s) para controlar a frequência com que o jogador pode esquivar.

### 7. Modificar a janela de invulnerabilidade
1. Selecione **`Player/PlayerCharacter`**.
2. No componente **`Player Dodge`**, na seção **Invulnerabilidade (Separada da Duração)**:
   - Altere **`Invulnerability Duration`** (padrão: `0.18` s) independentemente de `Dodge Duration`.
   - Opcional: aumente **`Invulnerability Start Delay`** (padrão: `0`) se quiser que a imunidade só comece alguns milissegundos após apertar o botão.

### 8. Alterar a janela de parry
1. Selecione **`Player/PlayerCharacter`**.
2. No componente **`Player Parry`**, na seção **Janela de Precisão e Cooldown**:
   - Altere **`Parry Window Duration`** (padrão: `0.28` s — aumente para facilitar o timing, diminua para torná-lo mais exigente).
   - Ajuste **`Failed Parry Cooldown`** (`1.15` s) e **`Failed Recovery Duration`** (`0.25` s) para regular o risco de errar.

### 9. Modificar as consequências de um parry bem-sucedido
1. Em **`Player/PlayerCharacter` -> `Player Parry`**:
   - Ajuste **`Boss Stagger Duration`** (`2.2` s), **`Success Parry Cooldown`** (`0.25` s) e **`Post Parry Brief Protection`** (`0.25` s).
2. Nos assets de ataque aparável em `Assets/VerticalSlice/Data/` (`BossAttack_ParryableLunge` e `BossAttack_Phase2_ParryableRush`):
   - Ajuste **`Stagger Duration On Parry`**, **`Expose Weak Point On Parry`** e **`Weak Point Duration On Parry`**.

### 10. Alterar o tamanho de uma hitbox
- **Hitbox Melee do Jogador:** selecione `Player/PlayerCharacter` -> **`Player Melee Combat`** -> altere **`Hitbox Size`** (`X` = largura, `Y` = profundidade) e **`Attack Range`** (distância frontal). O retângulo visual amarelo acompanha automaticamente.
- **Hitbox de Ataques do Boss:** abra qualquer asset `BossAttack_*` em `Assets/VerticalSlice/Data/` e altere **`Range Or Radius`** (comprimento ou raio) e **`Attack Width`** (largura de ataques lineares/aparáveis).
- **Hitbox do Ponto Fraco:** selecione `Boss/BossCharacter/WeakPoint` e ajuste o **`Radius`** do `CircleCollider2D` e a **`Scale`** do `Transform`.

### 11. Modificar a velocidade do boss
1. Na janela **Project**, vá em `Assets/VerticalSlice/Data/`.
2. Selecione **`BossPhase1_Config`** (ou **`BossPhase2_Config`**).
3. Altere **`Move Speed`** (Fase 1: `3.2`; Fase 2: `4.6`) e, se desejar ataques mais frequentes, diminua **`Idle Duration Range`** e **`Telegraph Duration Multiplier`**.

### 12. Adicionar um novo padrão de ataque
1. Na janela **Project**, clique com o botão direito dentro de `Assets/VerticalSlice/Data/`.
2. Escolha **`Create > Vertical Slice > Boss > Attack Pattern Data`**.
3. Dê um nome claro (ex.: `BossAttack_MegaNova`).
4. Configure no Inspector: `Attack Name`, `Archetype` (`DirectionalLine`, `AreaZone` ou `ParryableStrike`), `Telegraph Duration`, `Range Or Radius`, `Attack Width`, `Damage`, `Pulse Count`, `Is Parryable` e cores.
5. Abra **`BossPhase1_Config`** e/ou **`BossPhase2_Config`** e arraste o novo asset para a lista **`Attack Patterns`**. Nenhuma alteração de código é necessária.

### 13. Modificar o tamanho da arena
1. Na **Hierarchy**, selecione **`Environment/Arena`**.
2. No componente **`Arena Bounds`**, altere **`Arena Size`** (padrão: `32 x 22`). O piso e as 4 paredes se ajustam automaticamente.
3. Para que a câmera acompanhe o novo tamanho sem sair dos limites, ajuste também **`Camera Bounds Size`** (ou desmarque **`Use Independent Camera Bounds`** para acompanhar automaticamente).
4. Se ampliar muito ou reduzir a arena, confira **`Player Spawn Offset`**, **`Boss Spawn Offset`** e a posição das `Phase2Hazards`.

### 14. Alterar o acompanhamento da câmera
1. Na **Hierarchy**, selecione **`Camera/Main Camera`**.
2. No componente **`Top Down Camera Controller`**:
   - Ajuste **`Smooth Time`** (padrão: `0.18` — menor = mais colada ao jogador, maior = mais suave/cinematográfica).
   - Ajuste **`Max Follow Speed`** (`35`) e **`Follow Offset`** (`X, Y`).
   - Você também pode trocar o **`Target`** arrastando outro objeto da cena.

### 15. Modificar o zoom e a dead zone
1. Selecione **`Camera/Main Camera`** -> **`Top Down Camera Controller`**.
2. Para **zoom**, altere **`Orthographic Size`** (padrão: `8.5` — menor aproxima a câmera, maior afasta para mostrar mais da arena).
3. Para **dead zone**, altere **`Dead Zone Size`** (padrão: `1.6 x 1.0` — coloque `0, 0` para desativar completamente a dead zone).
4. Caso queira experimentar zoom dinâmico entre jogador e boss, marque **`Enable Dynamic Zoom`** e ajuste **`Min Dynamic Zoom`** / **`Max Dynamic Zoom`**.

### 16. Alterar a janela de vulnerabilidade
1. Nos assets **`BossPhase1_Config`** e **`BossPhase2_Config`** (`Assets/VerticalSlice/Data/`):
   - Altere **`Attacks Before Guaranteed Vulnerability`** (quantos ataques até abrir uma janela automática), **`Guaranteed Vulnerability Duration`** e **`Weak Point Duration Multiplier`**.
2. Em ataques individuais (ex.: `BossAttack_AreaNova`, `BossAttack_ParryableLunge`):
   - Ajuste **`Weak Point Duration After Completion`** e **`Weak Point Duration On Parry`**.
3. Em `Boss/BossCharacter/WeakPoint` -> **`Boss Weak Point`**:
   - Ajuste **`Damage Multiplier`** (`2.2`), **`Ranged Bonus Multiplier`** (`1.15`) e **`Max Hits Per Window`**.

### 17. Modificar a dificuldade da segunda fase
1. Abra **`Assets/VerticalSlice/Data/BossPhase2_Config.asset`**:
   - Altere **`Health Threshold Normalized`** (`0.55` = ativa aos 55% de vida; `0.70` inicia mais cedo, `0.40` inicia mais tarde).
   - Ajuste **`Move Speed`**, **`Idle Duration Range`**, **`Telegraph Duration Multiplier`** e **`Recovery Duration Multiplier`**.
   - Desmarque **`Activate Arena Hazards`** se quiser remover os perigos dos cantos na Fase 2, ou ajuste `Tick Damage` e `Tick Interval` diretamente em `Environment/Arena/Phase2Hazards/HazardZone_*`.
   - Ajuste os padrões da Fase 2 (`BossAttack_Phase2_*`), por exemplo alterando **`Pulse Count`** (`1` a `4`) ou **`Damage`**.

### 18. Alterar a disposição dos elementos da interface
1. Na **Hierarchy**, expanda **`UI/CombatCanvas`**.
2. Selecione o bloco desejado (`PlayerHUD`, `BossHUD`, `AbilityIndicators`, `ControlsHint`, `ParrySuccessBanner`, `VulnerabilityBanner`, `VictoryPanel` ou `DefeatPanel`).
3. Na **Scene View** (ative o modo **2D** e a ferramenta **Rect Tool — tecla `T`**) ou no **`RectTransform`** do Inspector:
   - Mantenha a **âncora (`Anchors`)** coerente com o canto da tela (ex.: Top-Left para `PlayerHUD`, Top-Center para `BossHUD`, Bottom-Left para `AbilityIndicators`).
   - Altere **`Pos X`**, **`Pos Y`**, **`Width`** e **`Height`**.
4. Para testar responsividade, troque a resolução no dropdown da janela **Game View** (`1920x1080`, `1280x720`, `16:10`, `4:3`) e verifique que o `CanvasScaler` mantém todos os blocos legíveis e sem sobreposição.
