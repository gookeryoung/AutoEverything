# ADR 0003: 自定义评级主键迁移与管理入口

Status: Accepted
Date: 2026-12-17
Related: `Source/AutoEverything/Core/AESettings.cs`、`RoleEvaluation/CombatEvaluator.cs`、`Core/AEDebug.cs`、`UI/MainTabWindow_AutoEverything.cs`
需求卡片: `.trae/specs/custom-tier-id-migration/spec.md`（需求原文与约束编号的唯一副本）

## 口径（需求 → 设计落点）

| 卡片约束 # | 需求片段（引用） | 本设计的落地 |
|---|---|---|
| C1 | 主键迁移为 thingIDNumber + 名字快照 | 新键 `ae_customTierIdEntries`，元素 `id\|档次\|名字`；`CustomTierRules.Format/TryParse` 用前两个 `\|` 切分 |
| C2 | 旧存档双读兼容 | `ExposeData` 读旧键 `ae_customTierEntries` 到运行时列表；`LoadingVars` 后首次 tick 调 `TryMigrateLegacyCustomTiers()` 按名字匹配全部 Pawn 重建新条目；保存只写新键 |
| C3 | 判定命中条件 | `CustomTierRules.Matches(entry, pawn.thingIDNumber, GetPawnLookupName(pawn))`；`AESettings.TryGetCustomTier(Pawn, out CombatTier)` 统一入口，`GetCombatTier`/`AEDebug.Label` 改调用 |
| C4 | 管理 UI | 人员评级页「自定义评级」块：条目列表（名字/档位/生效或未匹配）+ 单条清除 + 清除全部；不提供新增设置入口 |
| C5 | 不注入存档组件 | 不新增 GameComponent/WorldComponent；不改评级公式、默认值与其他 `ae_` 键 |
| C6 | 纯逻辑可测 | `CustomTierRules.cs` + `CustomTierRulesTests.cs` |

## Context

现状逐条核对（以代码为准）：

| # | 现状 | 位置 | 影响 | 与卡片的关系 |
|---|---|---|---|---|
| 1 | 自定义评级以 `List<string> customTierEntries`（`Scribe_Collections.Look(..., "ae_customTierEntries", LookMode.Value)`）持久化，元素为 `档次#Pawn名字`；运行时构建 `Dictionary<string, CombatTier> customTierMap`（名字键） | `Core/AESettings.cs:33-34, 122-124, 191-266` | 同名殖民者互相覆盖；Pawn 死亡/离队后条目不清理；无法区分不同存档中同名 Pawn | 确认 |
| 2 | 查询用 `GetPawnLookupName(pawn)` = 剥离评级前缀后的 `LabelShort`，字符串键匹配 | `RoleEvaluation/CombatEvaluator.cs:45-46, 457-466`；`Core/AEDebug.cs:54-59` | 重名即串用；改 Nick 后失配 | 确认 |
| 3 | `SetCustomTier` / `ClearCustomTier` / `ClearAllCustomTiers` 仅定义无调用方 | `Core/AESettings.cs:227-251` | UI 入口已随殖民者检视面板移除，玩家无法查看或清除条目 | 确认 |
| 4 | ModSettings 属全局用户配置（`Config/ModSettings.xml` 类），跨存档共享；加载发生在游戏启动阶段（`Current.Game == null`） | `ModSettings` 机制；`Core/AutoEverythingMod.cs` | 迁移时无法在 `ExposeData` 内按当前存档 Pawn 匹配名字；条目天然跨存档共享 | 确认（影响决策） |
| 5 | 人员评级页现有配偶豁免与高价值档位块 | `UI/MainTabWindow_AutoEverything.cs:541-613` | 管理块插入位置参考 | 确认 |
| 6 | 旧格式名字用 `IndexOf('#')` 取第一个 `#` 切分，名字内可含 `#` | `Core/AESettings.cs:203-214` | 迁移解析需保持同一口径 | 确认 |

**核心缺陷（需求要补的）**：名字字符串键导致重名覆盖与改名校串用，旧条目无法查看/清理；同时缺少任何玩家可用的管理入口。

设计目标（不变量）：

- **I1 同存档精确命中**：同一存档内，一个 Pawn 只命中 `thingIDNumber` 相等且名字快照一致的条目；同名不同 ID 互不影响。
- **I2 旧数据尽量不丢**：旧键中的条目在首次进入游戏时，能按名字匹配到当前存档 Pawn 的都迁移为新格式；未匹配条目计数并记录日志，不静默丢失。
- **I3 判定口径不变**：自动评级公式、默认值、前缀剥离逻辑不变，自定义评级仍原样覆盖自动评级。
- **I4 不改存档结构**：不新增 GameComponent/WorldComponent，仅调整 ModSettings 序列化键。

## Decision

### 1. 设置项与存档字段

- 新增 ModSettings 键：`ae_customTierIdEntries`，`List<string>`（`LookMode.Value`），元素格式 `thingIDNumber|档次枚举名|名字快照`（如 `12345|S|王五`）。
- 旧键 `ae_customTierEntries`：仅 `Scribe.mode == LoadSaveMode.LoadingVars` 时读取到 `legacyCustomTierEntries`；`Saving` 只写新键。
- 其他 `ae_` 键不变。
- 运行时字段（不序列化）：`Dictionary<int, CustomTierEntry> customTierIndex`、`List<string> legacyCustomTierEntries`。

### 2. 判定算法（唯一入口）

**纯逻辑**：`Source/AutoEverything/Core/CustomTierRules.cs`

```csharp
internal struct CustomTierEntry { public int ThingId; public CombatTier Tier; public string Name; }

internal static class CustomTierRules
{
    // 格式：id|档次|名字（前两个 | 为分隔符，名字中的 | 原样保留）
    public static string Format(int thingId, CombatTier tier, string lookupName);
    public static bool TryParse(string raw, out CustomTierEntry entry);   // 非法条目返回 false
    public static bool Matches(CustomTierEntry entry, int thingId, string lookupName);
    // 旧格式「档次#名字」：第一个 # 切分（与现有 RebuildCustomTierMap 口径一致）
    public static bool TryParseLegacy(string raw, out CombatTier tier, out string name);
}
```

**生产入口（`Core/AESettings.cs`）**：

- `TryGetCustomTier(Pawn pawn, out CombatTier tier)`：`pawn != null && customTierIndex.TryGetValue(pawn.thingIDNumber, out entry) && CustomTierRules.Matches(entry, pawn.thingIDNumber, CombatEvaluator.GetPawnLookupName(pawn))`。
- `SetCustomTier(Pawn pawn, CombatTier tier)`：写入/覆盖 `customTierIdEntries` 中同 ID 条目并重建索引。
- `ClearCustomTier(int thingId)` / `ClearAllCustomTiers()`：移除条目、重建索引、标脏。
- 调用点切换：`CombatEvaluator.GetCombatTier`（`CombatEvaluator.cs:45-46`）与 `AEDebug.Label`（`AEDebug.cs:54-59`）改用 `TryGetCustomTier(pawn, out tier)`；按名字查表的旧重载删除。

### 3. 迁移流程（首次进入游戏会话）

ModSettings 在进程启动时加载，此时无 `Current.Game`，不能在 `ExposeData` 内匹配 Pawn。迁移延迟到首次进入游戏会话：

1. `AutoExecutor.TryTick` 首部：`RuntimeState.EnsureCurrentSession()` 之后调用 `AESettings.TryMigrateLegacyCustomTiers()`（仅当 `legacyCustomTierEntries.Count > 0` 才进入）。
2. 遍历当前存档可管理 Pawn（`PawnCollector` 同款候选集合），按 `GetPawnLookupName(pawn)` 建名字索引（同名 → 多个 Pawn）。
3. 逐条旧条目按名字匹配：命中 → 为**每个**同名 Pawn 生成新条目（重名全部生效，消除旧版覆盖）；同一名字多条旧条目时后者覆盖前者（与旧 `RebuildCustomTierMap` 字典赋值顺序一致）；未命中 → 计数。
4. 清空 `legacyCustomTierEntries`、重建 `customTierIndex`、标脏保存（`NotifyChanged(true)` 或现有 `settingsDirty = true` + `TierCacheService.Clear()`）；未匹配条目数写一条 `AEDebug.Log`。
5. 迁移只执行一次（旧列表清空后不再触发）。

### 4. 管理界面

- 位置：人员评级页「配偶评级豁免」块之后新增「自定义评级」块。
- 内容：标题「自定义评级（N 条）」；逐行显示 `名字快照 + 档位 + 状态`（「生效中」/「未匹配」）与「清除」按钮；底部「清除全部自定义评级」；空态显示「暂无自定义评级」。
- 状态判定纯匹配（`CustomTierRules.Matches`），在当前存档可管理 Pawn 中查找同 ID 同名者；为名册存在性缓存一次、切页或换档重算（在 `RuntimeState` 重置时失效即可，不每帧全量扫描）。
- 不提供新增设置入口（本期范围）；`SetCustomTier(Pawn, CombatTier)` 保留为可测 API 供未来 UI 复用。
- 新增翻译键（中英文同步）：`AE_CFG_CustomTierHeader`、`AE_CFG_CustomTierEmpty`、`AE_CFG_CustomTierActive`、`AE_CFG_CustomTierStale`、`AE_CFG_CustomTierClear`、`AE_CFG_CustomTierClearAll`、`AE_TT_CustomTierClear`。

### 5. 边界与例外

1. **改名**：玩家修改 Nick 后快照名失配 → 条目标为「未匹配」，可手动清除；本期不自动更新快照。
2. **跨存档**：ModSettings 全局共享；条目仅在其 `thingIDNumber` 与名字快照同时命中的存档中生效；在其他存档显示为「未匹配」，避免旧版「同名即命中」的跨存档串用。
3. **名字含 `#` 或 `|`**：旧格式取第一个 `#`；新格式取前两个 `|`，其余为名字，均可保留。
4. **迁移时的非玩家 Pawn**：只匹配 `PawnCollector` 覆盖的可管理殖民者/奴隶集合，与现有评级应用范围一致；不匹配访客/敌人/囚犯。
5. **重复迁移**：`legacyCustomTierEntries` 清空后不再触发；若迁移时游戏内没有任何候选 Pawn，则旧条目全部计为未匹配并清空（记录日志）。
6. **与 ADR 0001 的关系**：`customTierIndex` 属 ModSettings 持久数据，不随换档重置；迁移依赖 `Current.Game`，须在 `EnsureCurrentSession()` 之后调用。
7. **README 口径**：更新「自定义评级」章节——键名、格式、迁移规则、跨存档语义与「设置入口已移除，仅支持清除」。

### 6. 兼容性

旧存档/旧 ModSettings 中 `ae_customTierEntries` 可读并自动迁移；新键写入后旧版本回退不识别新键（自定义评级丢失，README 升级说明注明）；无 DLC 依赖、无新增 Harmony 补丁、无存档组件。

### 7. 测试清单

**纯逻辑（单测）**：`Test/AutoEverything.Tests/CustomTierRulesTests.cs`

- `Format`/`TryParse` 往返；名字含 `|`、`#`、空名字（`TryParse` 行为明确）；非法字符串（缺分隔符、非法档位、非法 ID）返回 false。
- `Matches`：同 ID 同名 true；同 ID 异名 false；异 ID 同名 false。
- `TryParseLegacy`：`S#王五` → (S, 王五)；`A#a#b` → (A, a#b)；非法档位返回 false。
- 迁移筛选（纯列表输入）：同名多 Pawn 生成多条；同名多条旧条目后者覆盖；未匹配计数正确。

**生产入口**：`Current.Game`、Pawn 名册匹配依赖游戏运行时，由游戏内验证覆盖。

**游戏内验证**：

- 旧存档（含 `ae_customTierEntries`）加载首 tick 迁移，原自定义评级生效；重建存档后 ModSettings 只含 `ae_customTierIdEntries`。
- 同存档两名同名殖民者各自评级互不影响；修改其中一人 Nick 后该条目标「未匹配」并可清除。
- 人员评级页管理块：列表、状态、单条清除、全部清除、空态正常；清除后评级立即恢复自动判定。

### 8. 分期

| 期 | 内容 | 风险 |
|---|---|---|
| **P0** | `CustomTierRules` + `CustomTierRulesTests` | 低 |
| **P1** | `AESettings` 新键/索引/`TryGetCustomTier(Pawn)`/迁移流程 + 调用点切换 | 中（ModSettings 格式变化） |
| **P2** | 人员评级页管理块、翻译键、README/CHANGELOG、`make test-check` | 低 |

## 决策记录（唯一决策台账）

| # | 议题 | 结论 | 依据 | 被否决项（及理由） | 代码落点 |
|---|---|---|---|---|---|
| D1 | 主键方案 | `thingIDNumber` + 名字快照双条件匹配 | 同存档内 `thingIDNumber` 唯一解决重名；名字快照挡跨存档同号误命中 | 纯名字（现状缺陷）；纯 ID（全局 ModSettings 跨存档会串号） | `CustomTierRules.cs`、`AESettings.cs` |
| D2 | 数据归属 | 继续放 ModSettings，不新增 GameComponent/WorldComponent | 不污染存档结构，符合项目既有约定；代价是跨存档共享，通过「未匹配可清除」缓解 | 改存存档组件（引入存档注入与卸载残留风险） | `AESettings.cs` |
| D3 | 迁移时机 | 首次进入游戏会话的 `TryTick` 延迟迁移（`Current.Game` 存在后） | ModSettings 启动加载时无游戏上下文，无法按 Pawn 匹配 | 在 `ExposeData` 内迁移（无法访问当前存档 Pawn） | `AESettings.TryMigrateLegacyCustomTiers`、`AutoExecutor.TryTick` |
| D4 | 未匹配旧条目 | 计数日志后丢弃，不保留旧键 | 无 ID 无法重新绑定；保留旧键会每次开局重复迁移、语义模糊 | 继续保留旧键等待下次匹配（不可判定、无收益） | 迁移流程 |
| D5 | 管理 UI 范围 | 仅查看/清除；不提供新增设置入口 | 恢复设置入口需要选人弹窗/检视面板入口，超出本项范围 | 本期顺带恢复原 ITab 设置（扩大范围，另立需求） | `MainTabWindow_AutoEverything.Rating.cs` |
| D6 | 条目字符串格式 | `id\|tier\|name`，前两个 `\|` 切分 | 与旧 `#` 解析思路一致，可容纳名字内分隔符 | JSON/自定义二进制（无必要复杂） | `CustomTierRules.cs` |

门禁：`Proposed` → `Accepted` 前本表不得有「待定」；结论只在本书出现，别处只引用编号。

## Consequences

- **正向**：重名不再互相覆盖；跨存档不再按同名误命中；可查看/清除失效条目；旧数据自动迁移并有日志。
- **负向**：ModSettings 键格式变化，旧版本回退看不到自定义评级；迁移逻辑需在游戏会话上下文执行；跨存档条目会显示「未匹配」需要玩家手动清理。
- **风险与缓解**：迁移时机早于玩家操作、晚于会话重置（按 D3 顺序），首 tick 只执行一次；`TryGetCustomTier(Pawn)` 单次字典查找，性能与旧版同阶。

## 落地状态（随实现更新）

| 期 | 状态 | 代码落点 | 测试 | 提交 |
|---|---|---|---|---|
| P0 | 完成 | `Source/AutoEverything/Core/CustomTierRules.cs`（格式/解析/匹配/旧格式解析/迁移纯逻辑）、`docs/adr/0003-custom-tier-id-migration.md`、`.trae/specs/custom-tier-id-migration/spec.md` | `Test/AutoEverything.Tests/CustomTierRulesTests.cs`（60/60） | `4f18bd3` |
| P1 | 完成 | `Core/AESettings.cs`（新键 `ae_customTierIdEntries`、旧键仅 LoadingVars 读取、`customTierIndex`、`TryGetCustomTier(Pawn)`、`SetCustomTier(Pawn)`、`ClearCustomTier(int)`、`ClearAllCustomTiers`、名册缓存、`TryMigrateLegacyCustomTiers` 首 tick 迁移并立即落盘）、`Core/AESettings.TierTag.cs`（运行时缓存失效含名册）、`Core/AutoExecutor.cs`（`TryTick` 调用迁移）、`RoleEvaluation/CombatEvaluator.cs`、`Core/AEDebug.cs`（调用点切换 `TryGetCustomTier(pawn)`） | 同上 + `make test-check` 全绿 | `281147d` |
| P2 | 完成 | `UI/MainTabWindow_AutoEverything.Rating.cs`（自定义评级管理块：名字/档位/生效状态/单条清除/清除全部/空态；宽度按 `Text.CalcSize`）、`UI/MainTabWindow_AutoEverything.cs`（开窗与切入评级页失效名册缓存）、`Languages/{ChineseSimplified,English}/Keyed/AE_Keyed.xml`（7 个新键）、`README.md`（自定义评级识别码/目录树/测试覆盖 1166）、`CHANGELOG.md` | `make test-check` 全绿 + 双语 XML 解析校验 | 本次提交 |

## 交接（会话结束更新）

- 当前阶段：已实现（待游戏内验证）
- 已完成：P0–P2 代码、单测（`CustomTierRulesTests` 60/60）、管理 UI、中英文翻译、README/CHANGELOG 与 ADR 落地表更新；`make test-check` 全绿
- 下一步：游戏内验证（①含旧键 `ae_customTierEntries` 的旧存档加载首 tick 迁移，原自定义评级生效、ModSettings 重建后只含 `ae_customTierIdEntries`；②同存档两名同名殖民者各自评级互不影响，改名后条目标「未匹配」并可清除；③跨存档条目显示「未匹配」可清除且不影响原存档；④清除后评级立即恢复自动判定并刷新 Nick 前缀；⑤空态与清除全部正常）
- 已知坑：迁移必须在 `Current.Game` 存在后（`TryTick` 的 `EnsureCurrentSession` 之后）执行，且 `PawnCollector.AllManagedPawns()` 返回复用缓冲，调用后先转成 `List<CustomTierPawnKey>` 再调纯逻辑；新键非空时跳过旧键迁移仅清空旧列表；管理块清除动作入队 `UiActionQueue.Tier`（不在 OnGUI 内全图扫描）；名册缓存随 `ResetRuntimeCaches`/`PreOpen`/切入评级页失效
- 最近一次全绿：2026-12-18 `make test-check`（`[CustomTierRules] 60/60`、`All tests passed.`）