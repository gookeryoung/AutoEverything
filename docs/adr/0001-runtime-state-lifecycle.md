# ADR 0001: 运行时状态生命周期与换档重置

Status: Accepted（2026-12-17 用户回复「继续」评审通过并授权实现）
Date: 2026-12-17
Related: `Source/AutoEverything/Core/AutoExecutor.cs`、`Core/ColonistBarRoleGrouping.cs`、`Core/TierCacheService.cs`、`AutoEquip/EquipAllocator.cs`、`AutoMarkPawn/PawnMarker.cs`、`RoleEvaluation/GearContext.cs`
需求卡片: `.trae/specs/runtime-state-lifecycle/spec.md`（需求原文与约束编号的唯一副本）

## 口径（需求 → 设计落点）

需求原文：见需求卡片 §需求原句。卡片约束沿用各自编号（C1..C6），本表只补「设计怎么落地」：

| 卡片约束 # | 需求片段（引用） | 本设计的落地 |
|---|---|---|
| C1 | 换档/读档/新开局后统一重置 | `RuntimeState.EnsureCurrentSession()` 命中后调用 9 个模块的 `ResetRuntimeState()`（见 Decision §2 映射表） |
| C2 | 主开关关闭时也要重置 | `AutoExecutor.TryTick()` 第一行调用 `EnsureCurrentSession()`，位于 `if (!AESettings.enabled) return;` 之前 |
| C3 | 重置先于任何读写 | 同上；先于首次初始化守卫、60 tick 门控、计数比较与所有阶段执行 |
| C4 | 不改配置、不写存档 | 不触碰 `ExposeData` / `ae_` 键 / `ModSettings` / GameComponent；重置只清内存静态字段 |
| C5 | 计时回退二次保护 | 纯函数 `RuntimeStateCore.IsTickRewound(lastObservedTick, currentTick)`；`EnsureCurrentSession` 与 `Game` 引用比较取或 |
| C6 | 既有行为不回退 | 各 `ResetRuntimeState()` 只做「字段归初值 + 集合 Clear」，不改算法；首次守卫与 salt 原样保留 |

## Context

现状逐条核对（以代码为准）：

| # | 现状 | 位置 | 影响 | 与卡片的关系 |
|---|---|---|---|---|
| 1 | `AutoExecutor` 的 `work/carry/equip/drugPolicy` 计时器、`lastTierTick`、`lastCheckTick`、`lastColonistCount`、`lastAllHumanlikeCount` 与两个扫描缓冲均为进程级静态字段，进程内无重置逻辑 | `Core/AutoExecutor.cs:95-115` | 读档到 tick 更小的存档时 `tick - lastTick` 为负，周期阶段被长时间推迟；换档后旧计数与旧 Pawn 引用残留 | 确认 |
| 2 | `EquipAllocator` 的 `raidActive/lastHostileTick/CombatArmingActive/IsDirty/DetailLines` 及按 `thingIDNumber` 键的 `LastProfileSwitchTick/CombatSwitchCount/ActiveProfile` 无换档清理 | `AutoEquip/EquipAllocator.cs:32-37, 213-221` | 新存档中与旧存档同号的殖民者继承旧冷却/档案/换装次数 | 确认 |
| 3 | `PawnMarker` 的 `notifiedMarkedIds`（按 `thingIDNumber` 去重）与 `categoryCache`（按 Pawn 键）无换档清理 | `AutoMarkPawn/PawnMarker.cs:81-105` | 新局同号高价值单位被误判为「已通知」；旧 Pawn 引用滞留 | 确认 |
| 4 | `RoleIconDef.iconCache`、`ScarMarkDef.cache` 为按 Pawn 键的强引用字典，仅靠 60000 tick 周期清理 Dead/!Spawned | `AutoMarkPawn/RoleIconDef.cs:49-69`、`ScarMarkDef.cs:36-40` | 旧局 Pawn 与新局 Pawn 各自独立对象不会串值，但旧引用滞留内存且清理计时跨局 | 确认 |
| 5 | `TierCacheService.cache` 与 `lastCleanupTick` 无换档清理 | `Core/TierCacheService.cs:33-35` | 旧 Pawn 引用滞留；清理计时跨局 | 确认 |
| 6 | `ContextDetector.tempStates` 按 `thingIDNumber` 记录温度滞回状态（`PendingSinceTick` 等） | `RoleEvaluation/GearContext.cs:22-23, 58-64` | 新局同号 Pawn 直接继承旧局的寒冷/炎热滞回进度，可能提前切换服装档案 | 确认 |
| 7 | `AESettings.sortRoleCache` 按 Pawn 键，仅在 `ReorderColonistBar` 开头清空 | `Core/AESettings.TierTag.cs:31, 193` | 未点排序时旧 Pawn 引用长期滞留 | 确认 |
| 8 | `ColonistBarRoleGrouping` 已有 `lastGame` + `ResetIfGameChanged()`，在其入口调用 | `Core/ColonistBarRoleGrouping.cs:74, 127, 324-331` | 已有正确先例，可直接沿用其检测模式 | 确认 |
| 9 | `AutoDrugPolicyManager` 通过 `PoliciesBelongToCurrentDatabase()` 自行检测换档并重置政策引用 | `AutoDrugPolicy/AutoDrugPolicyManager.cs:55-56` | 逻辑正确，但重置入口分散，无法被统一保证 | 确认 |
| 10 | `WorkAllocator`/`CarryAllocator`/`PawnCollector` 的静态缓冲在每次入口 `Clear()` | `AutoWork/WorkAllocator.cs:22-37`、`AutoCarry/CarryAllocator.cs:29-32`、`Core/PawnCollector.cs:23-24` | 每次调用重建，跨档不会读旧值；仅持有上轮 Pawn 引用 | 排除（无需 Reset，风险低） |

**核心缺陷（需求要补的）**：进程级静态状态把上一局带进下一局，且重置入口分散（只有两个模块自带检测），没有任何机制保证「换档后、任何模块读取旧状态前」完成清理。

设计目标（不变量）：

- **I1 会话切换必重置**：`Current.Game` 引用变化或 tick 回退的同一个 tick 内，上表全部运行时状态回到声明的初始值，且发生在任何模块读取它们之前。
- **I2 主开关无关**：`AESettings.enabled == false` 不跳过会话检测与重置。
- **I3 无持久化副作用**：重置不读写 ModSettings/存档字段，不实例化 GameComponent。
- **I4 初始值单一来源**：每个模块只通过自己的 `ResetRuntimeState()` 归零静态状态，调用方不逐字段猜测。

## Decision

### 1. 设置项与存档字段

无。不新增/修改 `ae_` 键，不改 `ExposeData`，不写任何存档字段。

### 2. 判定算法（唯一入口）

**纯逻辑**：`Source/AutoEverything/Core/RuntimeStateCore.cs`

```csharp
internal static class RuntimeStateCore
{
    // 同一 Game 引用内 tick 回退（调试时间跳变等）才视为新会话
    public static bool IsTickRewound(int lastObservedTick, int currentTick)
        => lastObservedTick >= 0 && currentTick >= 0 && currentTick < lastObservedTick;
}
```

**生产入口**：`Source/AutoEverything/Core/RuntimeState.cs`

```csharp
internal static class RuntimeState
{
    private static Game lastGame;
    private static int lastObservedTick = -1;

    public static bool EnsureCurrentSession()
    {
        Game game = Current.Game;
        if (game == null) return false;
        TickManager tickManager = Find.TickManager;
        if (tickManager == null) return false;

        int tick = tickManager.TicksGame;
        bool changed = !ReferenceEquals(game, lastGame)
            || RuntimeStateCore.IsTickRewound(lastObservedTick, tick);
        if (changed)
        {
            lastGame = game;
            AutoExecutor.ResetRuntimeState();
            TierCacheService.ResetRuntimeState();
            PawnMarker.ResetRuntimeState();
            EquipAllocator.ResetRuntimeState();
            RoleIconDef.ResetRuntimeState();
            ScarMarkDef.ResetRuntimeState();
            ContextDetector.ResetRuntimeState();
            AESettings.ResetRuntimeCaches();
            AutoDrugPolicyManager.ResetInitialization();
        }
        lastObservedTick = tick;
        return changed;
    }
}
```

**调用点**：`AutoExecutor.TryTick()` 第一行（`Core/AutoExecutor.cs:129` 处）：

```csharp
RuntimeState.EnsureCurrentSession();
if (!AESettings.enabled) return;
```

旧存档残留 `AutoEverythingGameComponent.Tick` 与 `TickManager.DoSingleTick` 双路调用 `TryTick`，检测为幂等（第二次 `changed == false`）。

**模块 Reset 职责表**：

| 模块 | 方法 | 复位内容 |
|---|---|---|
| `AutoExecutor` | `ResetRuntimeState()` | `work/carry/equip/drugPolicy` 回 `lastTick=-9999,pending=false`；`lastTierTick=-9999`、`lastCheckTick=-9999`；`lastColonistCount=-1`、`lastAllHumanlikeCount=-1`；`CombatGate.Clear()`（ADR 0002 按地图战斗阻塞集合）、`anyHostileSpawned=false`；`allMarkedBuffer`/`newlyMarkedBuffer` 清空 |
| `TierCacheService` | `ResetRuntimeState()` | `cache.Clear()`、`lastCleanupTick=-9999` |
| `PawnMarker` | `ResetRuntimeState()` | `notifiedMarkedIds.Clear()`、`categoryCache.Clear()`、`lastCategoryCleanupTick=-9999`、扫描缓冲清空 |
| `EquipAllocator` | `ResetRuntimeState()` | `IsDirty=false`、`detailCollecting=false`、`DetailLines.Clear()`、`raidActive=false`、`lastHostileTick=-99999`、`CombatArmingActive=false`、`LastProfileSwitchTick`/`CombatSwitchCount`/`ActiveProfile` 清空 |
| `RoleIconDef` | `ResetRuntimeState()` | `iconCache.Clear()`、`lastIconCleanupTick=-9999` |
| `ScarMarkDef` | `ResetRuntimeState()` | `cache.Clear()`、`lastCleanupTick=-9999` |
| `ContextDetector` | `ResetRuntimeState()` | `tempStates.Clear()` |
| `AESettings` | `ResetRuntimeCaches()` | `sortRoleCache.Clear()`（不动 `tierTagOriginals` 等持久数据） |
| `AutoDrugPolicyManager` | `ResetInitialization()`（改为 `internal` 或 `public` 可调） | 清空 `policyS/policyAB/policyCDX`、`policiesInitialized=false` |

### 3. 设置界面

无。

### 4. Def 与翻译键

无。调试日志走 `AEDebug.Log`，不新增玩家可见文本。

### 5. 边界与例外

1. **首次进入**：`lastGame == null` 触发一次全量重置；各 `ResetRuntimeState()` 对空集合幂等。
2. **同一存档读档**：RimWorld 读档会创建新的 `Game` 实例 → 必触发重置，与 `ColonistBarRoleGrouping.ResetIfGameChanged` 行为一致。
3. **主菜单**：`TryTick` 仅在游戏 tick 调用，`Current.Game` 非空；无空引用路径。
4. **`ColonistBarRoleGrouping` 现有自检**：保留不动（其入口在殖民者栏重算路径，非 TryTick 路径），行为一致、无双重重置风险。
5. **远行队/非地图 Pawn**：所有缓存按 Pawn 引用或 `thingIDNumber` 整体清空，不依赖 `Spawned` 状态。
6. **`tick` 回退与换档同 tick 命中**：`changed` 为或运算，只重置一次。

### 6. 兼容性

纯运行时改动；无 DLC 依赖、无存档/设置格式变化、无新增 Harmony 补丁；对其他 MOD 与旧存档（含残留 `AutoEverythingGameComponent`）保持兼容。

### 7. 测试清单

**纯逻辑（单测）**：`Test/AutoEverything.Tests/RuntimeStateCoreTests.cs`

- `IsTickRewound`：`100→99` true；`100→100` false；`100→101` false；`-1→0` false；`-9999→0` false；`0→0` false。

**Reset 清空效果**：不放进纯逻辑测试进程。

- 原因：各模块静态字段类型含 Verse/UnityEngine 类型（`Pawn`、`Color` 等），测试项目按约定不引用游戏运行时（本机以 Krafs 引用程序集编译，运行时无 `Assembly-CSharp`/`UnityEngine.CoreModule`），直接触发模块静态构造会 `FileNotFoundException`（P0 实测确认）。
- 替代保障：`RuntimeState.EnsureCurrentSession()` 在编译期直接调用全部 9 个 Reset 入口（签名缺失/改坏先编译失败）；Reset 方法体约束为只做字段赋值与 `Clear()`，不访问 `Find`/`Current`；实际清空效果由下方游戏内验证覆盖。

**生产入口**：`Current.Game` 引用比较无法脱离游戏进程构造，由游戏内验证覆盖。

**游戏内验证**：存档 A（有已通知 S+ 目标、战斗档案生效、温度滞回进行中）→ 回主菜单 → 读存档 B / 新开局：首个 60 tick 内不误触发阶段执行；B 中与 A 同 `thingIDNumber` 的人员不被去重/档案状态污染；关闭主开关换档再开启一切正常。

### 8. 分期

| 期 | 内容 | 风险 |
|---|---|---|
| **P0** | `RuntimeStateCore` + `RuntimeState` + `AutoExecutor`/`TierCacheService`/`PawnMarker`/`EquipAllocator`/`ContextDetector` 的 Reset 与单元测试 | 低 |
| **P1** | `RoleIconDef`/`ScarMarkDef`/`AESettings.ResetRuntimeCaches`/`AutoDrugPolicyManager.ResetInitialization` 接入 | 低 |
| **P2** | README / CHANGELOG 同步，`make test-check` 全绿 | 低 |

## 决策记录（唯一决策台账）

| # | 议题 | 结论 | 依据 | 被否决项（及理由） | 代码落点 |
|---|---|---|---|---|---|
| D1 | 会话切换检测方式 | `Current.Game` 引用比较 + `tick` 回退双判据 | 仓库已有 `ColonistBarRoleGrouping.ResetIfGameChanged` 先例；无需新增 Harmony 补丁；覆盖读档（新 Game 实例）与调试时间跳变 | ① Harmony 补丁 `Game.FinalizeInit`（新增补丁面、维护成本高）② 只看 tick 回退（同 tick 换档、新局 tick 起点大于旧值时会漏检） | `Core/RuntimeState.cs`、`Core/RuntimeStateCore.cs` |
| D2 | 重置逻辑归属 | 各模块自持 `ResetRuntimeState()`，`RuntimeState` 显式顺序调用 | 初值只在该模块可见；显式列表易审查、无反射/特性魔法 | 反射扫描或特性自动发现（复杂、难排查、AOT/裁剪风险） | 各模块 `ResetRuntimeState()` |
| D3 | 是否改存档 | 不改任何存档字段 / 设置键 | 纯运行时缺陷；不引入存档兼容负担 | 把计时器写入存档（无必要、污染存档） | 无 |
| D4 | `AutoDrugPolicyManager` 接入方式 | 把既有 `ResetInitialization()` 纳入统一入口，保留内部 `PoliciesBelongToCurrentDatabase` 自检 | 双保险，改动最小 | 删除其内部自检（其他入口可能单独调用，易退化） | `AutoDrugPolicyManager.cs:55-56` |

门禁：`Proposed` → `Accepted` 前本表不得有「待定」；结论只在本书出现，别处只引用编号。

## Consequences

- **正向**：换档/读档不再继承上一局计时器、去重集合、战斗档案与温度滞回状态；内存中旧局 Pawn 引用及时释放；重置入口单一便于未来新增静态状态时登记。
- **负向**：新增 `ResetRuntimeState()` 方法维护点——未来任何新增静态状态都要在对应模块 Reset 并登记到本 ADR 职责表。
- **风险与缓解**：`Reset` 中误触 Verse 运行时对象会让测试进程崩溃 → 约束 Reset 只做字段赋值与 `Clear()`；入口签名由编译期强约束 + 架构内直接调用兜底；`make check` / `make test` 通过后由游戏内换档验证清空效果。

## 落地状态（随实现更新）

| 期 | 状态 | 代码落点 | 测试 | 提交 |
|---|---|---|---|---|
| P0 | 完成 | `Core/RuntimeState.cs`、`Core/RuntimeStateCore.cs`、`Core/AutoExecutor.cs`、`Core/TierCacheService.cs`、`AutoMarkPawn/PawnMarker.cs`、`AutoEquip/EquipAllocator.cs`、`RoleEvaluation/GearContext.cs` | `Test/AutoEverything.Tests/RuntimeStateCoreTests.cs`（8/8） | 本次提交 |
| P1 | 完成 | `AutoMarkPawn/RoleIconDef.cs`、`ScarMarkDef.cs`、`Core/AESettings.TierTag.cs`、`AutoDrugPolicy/AutoDrugPolicyManager.cs` | 同上 | 本次提交 |
| P2 | 完成 | `README.md`「自动执行」「目录结构」「评估周期」、`CHANGELOG.md` `[Unreleased]` 修复 | `make test-check` 全绿 | 本次提交 |

## 交接（会话结束更新）

- 当前阶段：已实现（待游戏内换档验证）
- 已完成：P0–P2 代码、单测、README/CHANGELOG 同步；`make check` 0 警告 0 错误，`make test` 全部通过
- 下一步：游戏内验证（存档 A → 回主菜单 → 读档 B / 新开局，检查无残留、无误触发）；下一项进入 ADR 0002 评审/实现
- 已知坑：Reset 必须在 `AESettings.enabled` 提前返回之前执行（已实现）；纯逻辑测试进程无法触发模块静态构造（无 `Assembly-CSharp`/`UnityEngine.CoreModule`），Reset 清空断言需在游戏内或支持游戏运行时的环境验证
- 最近一次全绿：2026-12-17 `make test-check`（含 `[RuntimeStateCore] 8/8 passed`、`All tests passed.`）