# SPEC.md — Kiến Trúc Dự Án Game 2D Thẻ Bài (Pokiwar-style)

> **Nền tảng:** Unity · **Ngôn ngữ:** C# · **Mô hình:** Solo Dev  
> **Thể loại:** Sưu tầm thẻ bài · Đánh theo lượt · Gacha · Vượt ải

---

## 1. Triết Lý Thiết Kế

| Nguyên tắc | Giải thích |
|---|---|
| **Data-Driven** | Mọi thẻ, ải, pool gacha đều đọc từ JSON — không hardcode trong code |
| **Core Thuần Túy** | Logic gameplay không import `UnityEngine` — dễ unit test |
| **Unidirectional Flow** | UI đọc Store, dispatch Action → Core xử lý → Store cập nhật → UI re-render |
| **Solo-Dev Friendly** | Mỗi layer có 1 trách nhiệm rõ ràng; thêm tính năng chỉ cần chạm 1–2 file |

---

## 2. Kiến Trúc Phân Tầng

```
┌─────────────────────────────────────────────────┐
│                    UI Layer                      │  ← MonoBehaviour, UnityEngine
│  Hiển thị, nhận input, phát Action, subscribe   │
│  Store để re-render                              │
├─────────────────────────────────────────────────┤
│                  Store Layer                     │  ← C# thuần, Observable pattern
│  Trạng thái toàn cục của người chơi             │
│  (deck, inventory, progress, currency)           │
├─────────────────────────────────────────────────┤
│                  Core Layer                      │  ← C# thuần, KHÔNG import Unity
│  Logic nghiệp vụ: combat, gacha, crafting,      │
│  leveling — nhận DTO vào, trả DTO ra            │
├─────────────────────────────────────────────────┤
│                  Data Layer                      │  ← ScriptableObject + JSON loader
│  Đọc/parse JSON, cung cấp static catalog        │
│  CardDef, StageDef, GachaPool, v.v.             │
└─────────────────────────────────────────────────┘
```

---

## 3. Chi Tiết Từng Tầng

### 3.1 Data Layer (`Assets/Data/`)

**Trách nhiệm:** Nạp dữ liệu tĩnh từ JSON vào runtime catalog. Chỉ đọc (read-only). Không giữ trạng thái người chơi.

**Các class chính:**

| Class | Mô tả |
|---|---|
| `CardDatabase` | Singleton. Load `cards.json`, expose `CardDef GetCard(string id)` |
| `StageDatabase` | Singleton. Load `stages.json`, expose `StageDef GetStage(string id)` |
| `GachaDatabase` | Singleton. Load `gacha_pools.json`, expose pool theo id |
| `CardDef` | DTO bất biến cho 1 loại thẻ (id, name, stats, element, rarity…) |
| `StageDef` | DTO bất biến cho 1 ải (waves, enemy list, rewards) |
| `GachaPoolDef` | DTO bất biến cho 1 pool gacha (tỉ lệ, pity config) |

**Quy tắc:**
- JSON đặt trong `Assets/StreamingAssets/Data/`
- Dùng `JsonUtility` hoặc `Newtonsoft.Json` để parse
- Catalog được khởi tạo 1 lần lúc boot, sau đó chỉ read

---

### 3.2 Core Layer (`Assets/Scripts/Core/`)

**Trách nhiệm:** Logic thuần túy. **Không import `UnityEngine`**. Nhận input là DTO/primitive, trả output là DTO/primitive hoặc `Result<T>`.

**Các module:**

| Module | Trách nhiệm |
|---|---|
| `BattleEngine` | Quản lý turn order, áp dụng skill, tính damage, kiểm tra win/lose |
| `GachaSystem` | Thực hiện gacha pull, áp dụng pity, trả về danh sách `CardDef` |
| `LevelingSystem` | Tính EXP cần thiết, upgrade card level, giới hạn theo rarity |
| `CraftingSystem` | Ghép đồ/merge card: validate vật liệu, trả về card mới hoặc lỗi |
| `StageRunner` | Load StageDef, spawn wave theo thứ tự, kiểm tra điều kiện thắng |
| `DamageFormula` | Công thức damage tập trung (`Calculate(attacker, defender, skill)`) |
| `ElementChart` | Bảng khắc chế hệ (Fire > Nature > Water > Fire…) |

**Pattern:**

```csharp
// Core không biết UI tồn tại
// Luôn trả Result để bắt lỗi rõ ràng
public Result<GachaResult> Pull(GachaPoolDef pool, PlayerGachaState pityState, int count);
```

---

### 3.3 Store Layer (`Assets/Scripts/Store/`)

**Trách nhiệm:** Nguồn sự thật duy nhất cho trạng thái runtime của người chơi. Observable — UI subscribe để tự cập nhật.

**Các store:**

| Store | Dữ liệu giữ |
|---|---|
| `PlayerStore` | Tên, level, currency (gem/coin/stamina), achievement flag |
| `CollectionStore` | Danh sách thẻ đang sở hữu (instance: id + level + EXP) |
| `DeckStore` | Các deck đã lưu, deck đang chọn |
| `ProgressStore` | Stage đã clear, pity counter của từng pool, daily quest |
| `BattleStore` | Trạng thái trận đánh hiện tại (chỉ tồn tại trong battle scene) |

**Pattern:**

```csharp
// Store phát event khi thay đổi
public event Action<CollectionState> OnCollectionChanged;

// Action được gọi từ UI hoặc Core kết quả
public void Dispatch(AddCardsAction action);
```

**Persistence:** Serialize Store sang JSON → lưu `Application.persistentDataPath`. Mỗi Store tự lo save/load của mình.

---

### 3.4 UI Layer (`Assets/Scripts/UI/` + `Assets/Prefabs/UI/`)

**Trách nhiệm:** Hiển thị và nhận input. Không chứa logic nghiệp vụ.

**Quy tắc cứng:**
- UI chỉ được **đọc** từ Store (không tự thay đổi state)
- UI chỉ được **gọi** Core thông qua một `GameController` / `SceneController` trung gian
- Không truy cập `Database` trực tiếp — dùng qua Store hoặc Controller

**Các màn hình (Screen):**

| Screen | Mô tả |
|---|---|
| `MainMenuScreen` | Điều hướng chính |
| `CollectionScreen` | Xem và filter thẻ, sort theo hệ/rarity/level |
| `DeckBuilderScreen` | Kéo thả xây deck |
| `BattleScreen` | Hiển thị combat, chọn skill, animation kết quả |
| `GachaScreen` | UI pull gacha, hiển thị kết quả với effect |
| `StageMapScreen` | Bản đồ ải, chọn level, xem reward |
| `CraftingScreen` | Ghép/merge thẻ |
| `ShopScreen` | Mua gem/coin, offer hàng ngày |

---

## 4. Luồng Dữ Liệu (Data Flow)

```
[Player Input]
      │
      ▼
[UI Screen] ──dispatch──► [GameController]
                                 │
                           calls Core function
                                 │
                           [Core Module]
                           (pure logic, DTO in/out)
                                 │
                           returns Result<T>
                                 │
                    ┌────────────┘
                    │
             [Store.Dispatch(action)]
                    │
             Store updates state
                    │
             Store fires OnXxxChanged
                    │
                    ▼
             [UI subscribes] → re-render
```

---

## 5. Hệ Thống Chính và Luồng Nghiệp Vụ

### 5.1 Combat Turn-Based

```
BattleStore.Init(playerDeck, stageDef)
  → StageRunner.NextWave()
  → BattleEngine.StartTurn(playerCard, enemyCard)
  → Player chọn skill → BattleEngine.ApplySkill(...)
  → DamageFormula.Calculate(...)
  → ElementChart.GetMultiplier(...)
  → Kết quả → BattleStore.Dispatch(TurnResultAction)
  → Nếu hết wave → StageRunner.CheckVictory()
  → ProgressStore.Dispatch(StageClearAction)
```

### 5.2 Gacha

```
UI: Chọn pool, chọn số lần pull
  → GameController.PullGacha(poolId, count)
  → GachaDatabase.GetPool(poolId)
  → ProgressStore.GetPityState(poolId)
  → GachaSystem.Pull(pool, pityState, count)
  → Returns List<CardDef>
  → CollectionStore.Dispatch(AddCardsAction)
  → ProgressStore.Dispatch(UpdatePityAction)
  → PlayerStore.Dispatch(SpendCurrencyAction)
```

### 5.3 Leveling & Crafting

```
UI: Chọn thẻ cần nâng
  → LevelingSystem.CanUpgrade(cardInstance, materials)
  → Returns Result (OK / LevelCap / InsufficientMat)
  → CollectionStore.Dispatch(UpgradeCardAction)

UI: Chọn nguyên liệu ghép
  → CraftingSystem.Preview(recipe)   ← dry-run, không tốn vật liệu
  → CraftingSystem.Execute(recipe)
  → CollectionStore.Dispatch(CraftResultAction)
```

---

## 6. Hệ Phần Tử (Element System)

```
Fire 🔥  > Nature 🌿 > Water 💧 > Fire
Light ✨ > Dark 🌑
Dark  🌑 > Fire / Nature / Water (1.0×)
Light ✨ ↔ Dark 🌑 = 1.5× mutual
Neutral ⚡ không có khắc chế
```

Multiplier: `Strong = 1.5×` | `Neutral = 1.0×` | `Weak = 0.75×`

---

## 7. Rarity & Gacha Tier

| Rarity | Màu | Base Pull Rate | Level Cap |
|---|---|---|---|
| Common (N) | Xám | 60% | 20 |
| Uncommon (R) | Xanh | 25% | 40 |
| Rare (SR) | Vàng | 10% | 60 |
| Super Rare (SSR) | Tím | 4% | 80 |
| Legendary (UR) | Đỏ | 1% | 100 |

**Pity System:**
- **Soft pity:** Từ pull 70 trở đi (trong cùng pool), tỉ lệ SSR+UR tăng thêm 3%/pull
- **Hard pity:** Pull thứ 90 đảm bảo SSR hoặc cao hơn
- **UR Guarantee:** Cứ 180 pull đảm bảo ít nhất 1 UR
- Pity counter **không reset** khi đổi pool (gắn với tài khoản)

---

## 8. Mở Rộng (Scalability Notes)

| Tính năng tương lai | Điểm mở rộng |
|---|---|
| PvP | Thêm `NetworkBattleEngine` wrap `BattleEngine` |
| Guild | Thêm `GuildStore` + API layer mới |
| Event Gacha | Thêm pool mới vào `gacha_pools.json` |
| New Element | Sửa `ElementChart`, thêm thẻ mới vào `cards.json` |
| Season Pass | Thêm `SeasonStore`, không ảnh hưởng core |

---

## 9. Phụ Thuộc Thư Viện

| Thư viện | Mục đích |
|---|---|
| `Newtonsoft.Json` (via NuGet) | Parse JSON phức tạp (thay JsonUtility) |
| `UniTask` | Async/await thân thiện Unity |
| `DOTween` | Tween animation UI |
| _(Optional)_ `Addressables` | Load asset theo bundle khi game lớn hơn |

> Không dùng framework nặng (Zenject, v.v.) ở giai đoạn solo — DI thủ công qua constructor là đủ.
