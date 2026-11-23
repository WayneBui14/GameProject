# Cây Thư Mục Dự Án — Pokiwar-style Card Game

```
Assets/
│
├── StreamingAssets/
│   └── Data/                          ← Dữ liệu tĩnh, đọc từ JSON
│       ├── cards.json
│       ├── gacha_pools.json
│       ├── stages.json
│       ├── items.json                 ← (TODO) vật phẩm craft/upgrade
│       └── enemies.json               ← (TODO) catalog kẻ địch tách riêng
│
├── Scripts/
│   │
│   ├── Data/                          ← TẦNG DATA: chỉ load & parse
│   │   ├── Definitions/               ← DTO bất biến (readonly structs / classes)
│   │   │   ├── CardDef.cs
│   │   │   ├── StageDef.cs
│   │   │   ├── EnemyDef.cs
│   │   │   ├── SkillDef.cs
│   │   │   ├── GachaPoolDef.cs
│   │   │   └── ItemDef.cs
│   │   ├── Databases/                 ← Singleton catalog, load 1 lần khi boot
│   │   │   ├── CardDatabase.cs
│   │   │   ├── StageDatabase.cs
│   │   │   ├── GachaDatabase.cs
│   │   │   └── ItemDatabase.cs
│   │   └── Parsers/                   ← Chuyển JSON raw → Def objects
│   │       ├── CardParser.cs
│   │       ├── StageParser.cs
│   │       └── GachaParser.cs
│   │
│   ├── Core/                          ← TẦNG CORE: logic thuần túy, KHÔNG import UnityEngine
│   │   ├── Battle/
│   │   │   ├── BattleEngine.cs        ← Điều phối lượt, win/lose
│   │   │   ├── TurnResolver.cs        ← Xác định thứ tự theo SPD
│   │   │   ├── DamageFormula.cs       ← Công thức damage tập trung
│   │   │   ├── EffectApplier.cs       ← Áp dụng Burn/Slow/Buff/Debuff
│   │   │   ├── ElementChart.cs        ← Bảng khắc chế hệ
│   │   │   └── AiController.cs        ← AI đơn giản cho kẻ địch
│   │   ├── Gacha/
│   │   │   ├── GachaSystem.cs         ← Pull logic + pity
│   │   │   └── PityCalculator.cs      ← Tính tỉ lệ soft/hard pity
│   │   ├── Progression/
│   │   │   ├── LevelingSystem.cs      ← EXP, level up, stat growth
│   │   │   ├── CraftingSystem.cs      ← Merge/craft card & item
│   │   │   └── StageRunner.cs         ← Điều phối wave, spawn enemy
│   │   └── Common/
│   │       ├── Result.cs              ← Result<T> pattern (OK / Error)
│   │       └── RngService.cs          ← Wrapper random có seed (testable)
│   │
│   ├── Store/                         ← TẦNG STORE: trạng thái runtime người chơi
│   │   ├── PlayerStore.cs             ← Tên, level tài khoản, currency
│   │   ├── CollectionStore.cs         ← Danh sách thẻ sở hữu (instances)
│   │   ├── DeckStore.cs               ← Các deck đã lưu, deck active
│   │   ├── ProgressStore.cs           ← Stage clear, pity counter, daily quest
│   │   ├── BattleStore.cs             ← State trận đánh hiện tại (ephemeral)
│   │   ├── Actions/                   ← Các Action dispatch vào Store
│   │   │   ├── CollectionActions.cs
│   │   │   ├── ProgressActions.cs
│   │   │   ├── PlayerActions.cs
│   │   │   └── BattleActions.cs
│   │   └── Persistence/
│   │       ├── SaveManager.cs         ← Điều phối save/load toàn bộ Store
│   │       └── SaveData.cs            ← Struct tổng hợp serialize ra file
│   │
│   ├── UI/                            ← TẦNG UI: MonoBehaviour, hiển thị & input
│   │   ├── Screens/
│   │   │   ├── MainMenuScreen.cs
│   │   │   ├── CollectionScreen.cs
│   │   │   ├── DeckBuilderScreen.cs
│   │   │   ├── BattleScreen.cs
│   │   │   ├── GachaScreen.cs
│   │   │   ├── StageMapScreen.cs
│   │   │   ├── CraftingScreen.cs
│   │   │   └── ShopScreen.cs
│   │   ├── Components/                ← Các widget dùng lại được
│   │   │   ├── CardView.cs            ← Render 1 thẻ bài
│   │   │   ├── EnemyView.cs
│   │   │   ├── HealthBar.cs
│   │   │   ├── SkillButton.cs
│   │   │   └── RarityBadge.cs
│   │   └── Controllers/               ← Trung gian UI ↔ Core/Store
│   │       ├── BattleController.cs
│   │       ├── GachaController.cs
│   │       ├── CollectionController.cs
│   │       └── StageController.cs
│   │
│   └── Bootstrap/
│       └── GameBootstrap.cs           ← Khởi tạo Database, Store, scene đầu tiên
│
├── Prefabs/
│   ├── UI/
│   │   ├── Screens/
│   │   └── Components/
│   ├── Battle/
│   │   ├── CardSlot.prefab
│   │   └── EnemySlot.prefab
│   └── Effects/
│       ├── FireEffect.prefab
│       └── HealEffect.prefab
│
├── Scenes/
│   ├── Boot.unity                     ← Load database, chuyển sang MainMenu
│   ├── MainMenu.unity
│   ├── Battle.unity
│   ├── StageMap.unity
│   └── Gacha.unity
│
├── Art/
│   ├── Cards/                         ← Artwork thẻ bài
│   ├── Enemies/
│   ├── Backgrounds/
│   ├── UI/
│   └── Effects/
│
├── Audio/
│   ├── BGM/
│   └── SFX/
│
└── Plugins/
    └── Newtonsoft.Json/               ← Thư viện parse JSON
```

---

## Quy Ước Đặt Tên

| Loại | Convention | Ví dụ |
|---|---|---|
| Class | PascalCase | `BattleEngine`, `CardDef` |
| File | PascalCase.cs | `GachaSystem.cs` |
| JSON ID | snake_case | `card_001`, `stage_01_02` |
| Event | `OnXxxChanged` | `OnCollectionChanged` |
| Action class | `VerbNounAction` | `AddCardsAction`, `SpendCurrencyAction` |
| Prefab | PascalCase.prefab | `CardSlot.prefab` |

## Quy Tắc Phụ Thuộc (Dependency Rules)

```
UI       → Store (read), Controller (dispatch)
Controller → Core (call), Store (dispatch)
Core       → Data (read Def), Common (Result, Rng)
Store      → Data (Def), Actions
Data       → (không phụ thuộc gì khác)
```

> **Core tuyệt đối không import `UnityEngine`** — đây là quy tắc cứng.
