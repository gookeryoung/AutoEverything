# ADR 0002: 自动执行器调度与战斗判定重构

Status: Accepted（评审通过 2026-12-17）
Date: 2026-12-17
Related: `Source/AutoEverything/Core/AutoExecutor.cs`、`AutoWork/WorkAllocator.cs`、`AutoCarry/CarryAllocator.cs`、`AutoEquip/EquipAllocator.cs`、`RoleEvaluation/GearContext.cs`
需求卡片: `.trae/specs/auto-executor-scheduling/spec.md`（需求原文与约束编号的唯一副本）

## 口径（需求 → 设计落点）

| 卡片约束 # | 需求片段（引用） | 本设计的落地 |
|---|---|---|
| C1 | 合并扫描 | `AutoExecutor.SweepWorldSignals` 单次遍历 `AllPawnsSpawned` 产出全部信号；每 60 tick 只调用一次 |
| C2 | 战斗判定口径统一 | `CombatSignalRules.IsCombatJob(alwaysShowWeapon, isHuntingJob, drafted)`；生产侧仅统计 `Faction == Faction.OfPlayer` 的人类like；狩猎 Job 用 `JobDefOf.Hunt`/`JobDefOf.PredatorHunt` 识别（与 `ContextDetector.IsHunting` 一致） |
| C3 | 按地图暂停 | `HashSet<Map> blockedMaps`（复用静态集合）+ `AutoExecutor.IsMapCombatBlocked(Map)`；三个分配器跳过被阻塞地图 |
| C4 | 手动触发守卫一致 | `TriggerWorkNow/CarryNow/EquipNow` 先 `RefreshCombatSignals()`，再按「全部地图被阻塞才拒绝」分支；Work 新增跳过提示键 |
| C5 | 阶段错峰 | `SchedulerRules.StaggerOffsetTicks` 设首跑偏移；`SelectHeavyPhase` 保证每个 60 tick 检查最多执行一个重阶段 |
| C6 | 既有设置键不变 | 无新增/修改 `ae_` 键；仅改 `AE_TT_SkipInCombat` 文案 + 新增 `AE_AutoWork_SkippedInCombat` |
| C7 | 纯逻辑可测 | `CombatSignalRulesTests`、`SchedulerRulesTests` 两个测试类，登记 `Program.cs` |

## Context

现状逐条核对（以代码为准）：

| # | 现状 | 位置 | 影响 | 与卡片的关系 |
|---|---|---|---|---|
| 1 | `TryTick` 每 60 tick 依次执行 `PawnsFinder.AllMaps_FreeColonists.Count`、`CountAllHumanlikeSpawned()`、`AnyCombatActive()`，战斗档案开启时再加 `AnyHostileSpawned()` | `Core/AutoExecutor.cs:153, 173, 194, 199, 469-529` | 最坏每 60 tick 三次全图全 Pawn 遍历，且每次都要过滤 `Dead`/`CanManageGear`/`HostileTo` | 确认 |
| 2 | `AnyCombatActive` 对任意阵营任意 Pawn 判定 `p.Drafted`（仅玩家阵营）或 `p.CurJob.def.alwaysShowWeapon`；原版 `Hunt`（`Data/Core/Defs/JobDefs/Jobs_Work.xml`）、`PredatorHunt`、`Capture`、`Arrest`、`ReleasePrisoner`、`CarryToPrisonerBedDrafted` 均为 `alwaysShowWeapon=true` | `Core/AutoExecutor.cs:469-486` | 任何殖民者狩猎/逮捕/押送期间 `AnyCombatActive()==true`，工作/携带/装备在非战斗状态全局暂停；非玩家阵营敌对单位的战斗姿态同样触发暂停 | 确认 |
| 3 | `ContextDetector.GetContext` 先判狩猎（Hunting）再判 `alwaysShowWeapon`（Combat），口径为「非狩猎的 alwaysShowWeapon Job」 | `RoleEvaluation/GearContext.cs:39-46` | 与 `AutoExecutor` 判据不一致（README 描述与 ContextDetector 一致） | 确认（对齐基准） |
| 4 | 战斗暂停为全局布尔：任一地图有玩家征召或战斗 Job，所有地图的携带/装备/工作全部停摆 | `Core/AutoExecutor.cs:194, 204-232` | 多殖民地/远行队地图被本岛战斗误暂停 | 确认 |
| 5 | `TriggerWorkNow` 直接 `ExecuteWork`；`TriggerCarryNow`/`TriggerEquipNow` 检查 `AnyCombatActive()` 并弹跳过消息 | `Core/AutoExecutor.cs:244-247, 273-295` | 战斗/手术中手点「立即配置工作」会 `SetPriority` 取消当前 Job，可能打断手术 | 确认 |
| 6 | 首次初始化守卫把 4 个阶段 `lastTick` 设为同一 tick；默认周期 work=3600、carry=6000、equip=6000、tier=3000，公倍数 tick 多阶段同帧执行 | `Core/AutoExecutor.cs:139-150, 212-238` | 周期性卡顿尖峰（同 tick postfix 内连续跑多次全量重配） | 确认 |
| 7 | `skipAutoInCombat`（默认 true，键 `ae_skipAutoInCombat`）控制战斗暂停；战斗档案仅由 `autoEquipEnabled && equipCombatProfileEnabled` 启用时调用 `NotifyRaidState(AnyHostileSpawned(), tick)` | `Core/AESettings.Judgement.cs:170`、`Core/AutoExecutor.cs:198-201`、`AutoEquip/EquipAllocator.cs:224+` | 设置键与袭击窗口语义保持；敌对信号来源改为合并扫描 | 确认 |

**核心缺陷（需求要补的）**：战斗信号定义与情境检测不一致（狩猎/押送被当战斗）、被全局布尔放大到所有地图，同时每 60 tick 多次全图遍历与多阶段同 tick 执行制造可避免的调度开销与尖峰。

设计目标（不变量）：

- **I1 口径一致**：`AutoExecutor` 玩家侧战斗信号与 `ContextDetector` 的 Combat 判定对同一 Pawn 一致——狩猎不算战斗；非玩家阵营 Pawn 不计入。
- **I2 单次扫描**：任一 60 tick 检查周期内对 `AllPawnsSpawned` 的遍历不超过一次。
- **I3 地图隔离**：地图 M 存在玩家侧战斗信号时，只阻塞 M 上的自动派发；其他地图不受影响。
- **I4 触发不丢失**：任一到期重阶段至多被推迟一个 60 tick 检查周期；被延后期间保持到期状态。

## Decision

### 1. 设置项与存档字段

无新增/修改。`skipAutoInCombat`（`AESettings.Judgement.cs:170`，键 `ae_skipAutoInCombat`，默认 `true`）语义保持：为 true 时按地图暂停；为 false 时跳过战斗信号计算且不阻塞任何地图。

### 2. 判定算法（唯一入口）

**纯逻辑 1**：`Source/AutoEverything/Core/CombatSignalRules.cs`

```csharp
public static class CombatSignalRules
{
    // drafted=已征召；alwaysShowWeapon=当前 Job 的 alwaysShowWeapon；isHuntingJob=Hunt/PredatorHunt
    public static bool IsCombatJob(bool alwaysShowWeapon, bool isHuntingJob, bool drafted)
        => drafted || (alwaysShowWeapon && !isHuntingJob);
}
```

**纯逻辑 2**：`Source/AutoEverything/Core/SchedulerRules.cs`

```csharp
public static class SchedulerRules
{
    public static bool IsDue(int tick, int lastTick, int interval)
        => interval > 0 && tick - lastTick >= interval;

    // 首次初始化错位：i=0..count-1，返回值落在 (0, interval)
    public static int StaggerOffsetTicks(int interval, int index, int count)
        => interval * (index + 1) / (count + 1);

    // 返回 0=work, 1=equip, 2=carry, -1=无到期重阶段；逾期 tick 最大者优先，并列固定顺序
    public static int SelectHeavyPhase(int workOverdue, int equipOverdue, int carryOverdue)
        { /* 比较三者，均 <=0 返回 -1；并列取 work > equip > carry */ }
}
```

**生产侧（`Core/AutoExecutor.cs`）**：

- `SweepWorldSignals()`：每 60 tick 调用一次，单次遍历 `Find.Maps` → `map.mapPawns.AllPawnsSpawned`，在同一个循环里同时计算：
  - 人类like 计数（过滤同现 `CountAllHumanlikeSpawned`：`!p.Dead && PawnSuitabilityChecker.CanManageGear(p)`）；
  - 玩家侧战斗信号：仅当 `needCombatSignal`（`skipAutoInCombat` 且存在任何待判定阶段）时，对 `p.Faction == Faction.OfPlayer && p.RaceProps.Humanlike && !p.Dead && !p.Downed` 调用 `CombatSignalRules.IsCombatJob(job?.def?.alwaysShowWeapon == true, isHunting, p.Drafted)`；命中则把该 `map` 加入复用的静态 `HashSet<Map> blockedMaps`；
  - 敌对存在：仅当 `autoEquipEnabled && equipCombatProfileEnabled` 时检查 `p != null && !p.Dead && !p.Downed && p.HostileTo(Faction.OfPlayer)`。
- `IsMapCombatBlocked(Map map)`：`AESettings.skipAutoInCombat && map != null && blockedMaps.Contains(map)`。
- 分配器接入：`WorkAllocator.ReallocateAll` 对 `pawn.Map != null && AutoExecutor.IsMapCombatBlocked(pawn.Map)` 的 Pawn 跳过；`CarryAllocator`/`EquipAllocator` 在收集/派发循环中对被阻塞地图 `continue`。无地图 Pawn（远行队/运输中）不阻塞。
- 手动触发：`TriggerWorkNow`/`TriggerCarryNow`/`TriggerEquipNow` 统一流程：
  1. 调用 `RefreshCombatSignals()`（复用 `SweepWorldSignals` 的战斗分支，立即刷新 `blockedMaps`）；
  2. 若 `AESettings.skipAutoInCombat` 且 `Find.Maps` 全部在 `blockedMaps` 中 → 弹 `AE_Auto{Work|Carry|Equip}_SkippedInCombat` 并返回；
  3. 否则照常执行（分配器只处理未阻塞地图），返回 `N` 并弹既有结果消息。
- 重阶段调度：在现有的 due 判断之后，计算 `workOverdue/equipOverdue/carryOverdue`，由 `SelectHeavyPhase` 选出本轮唯一可执行的重阶段；未选中者保持到期状态，下个 60 tick 检查周期重新参与选择。`tier` 与 `drugPolicy` 维持同 tick 联动（评级后再分配政策，属设计约定），不占重阶段名额。
- 首次初始化守卫（`AutoExecutor.cs:139-150`）：`work.lastTick = tick - StaggerOffsetTicks(WorkExecuteInterval, 0, 3)`；`equip.lastTick = tick - StaggerOffsetTicks(EquipExecuteInterval, 1, 3)`；`carry.lastTick = tick - StaggerOffsetTicks(CarryExecuteInterval, 2, 3)`；首跑仍不会早于各自的完整周期（`tick - lastTick` 初始差值 < interval）。

### 3. 设置界面

无控件改动。`AE_TT_SkipInCombat` 文案说明改为「战斗时仅暂停发生战斗的地图；狩猎不计入战斗」。

### 4. Def 与翻译键

| 类型 | 文件 | 变更 |
|---|---|---|
| 翻译键 | `Languages/ChineseSimplified/Keyed/AE_Keyed.xml`、`Languages/English/Keyed/AE_Keyed.xml` | 更新 `AE_TT_SkipInCombat`；新增 `AE_AutoWork_SkippedInCombat` |
| Def / Patch | 无 | 无 |

### 5. 边界与例外

1. 无地图 Pawn（远行队/运输中）不参与地图阻塞；`WorkAllocator` 照常处理。
2. 战斗档案（`equipCombatProfileEnabled`）的袭击窗口仍沿用 `NotifyRaidState(bool, tick)` 全局语义，本轮只把信号源换成合并扫描结果，不做按地图袭击窗口。
3. 敌对存在信号只在 `autoEquipEnabled && equipCombatProfileEnabled` 时计算，关闭时零额外判断。
4. `skipAutoInCombat == false`：不计算玩家侧战斗信号、`blockedMaps` 保持空，手动触发也不拦截。
5. 玩家侧战斗信号只看 `Faction == Faction.OfPlayer` 的人类like（含奴隶/食尸鬼/殖民者），敌对/访客/野生动物/机械族的 Job 与征召不计入。
6. `ContextDetector` 不改动，保持既有狩猎优先口径；`CombatSignalRules` 与其对齐而不是反向依赖。
7. 手动触发部分阻塞：只执行未阻塞地图，不单独提示被跳过地图（结果消息的 `N` 自然反映实际处理数量）。

### 6. 兼容性

无 DLC 新依赖、无存档/设置键变化、无新增 Harmony 补丁；旧存档行为变化仅限「狩猎/押送不再触发全局暂停」与「多地图按地图暂停」，属缺陷修正，写入 README 与 CHANGELOG。

### 7. 测试清单

**纯逻辑（单测）**：

- `CombatSignalRulesTests`：`drafted=true` 任意组合 → true；`alwaysShowWeapon=true, isHuntingJob=false, drafted=false` → true；`isHuntingJob=true` → false（即使 `alwaysShowWeapon=true`）；三项全 false → false；`drafted=true, isHuntingJob=true` → true（征召仍算战斗）。
- `SchedulerRulesTests`：
  - `IsDue`：差值 == interval → true；interval-1 → false；`lastTick` 很大而 `tick` 更小 → false；interval<=0 → false。
  - `StaggerOffsetTicks`：结果单调递增、严格落在 `(0, interval)`、index=0/count=1 时为 `interval/2`。
  - `SelectHeavyPhase`：仅一项逾期返回对应索引；多项逾期取最大；并列按 work→equip→carry；全不逾期返回 -1。

**生产入口**：地图/Pawn 遍历与 `Find.Maps` 依赖游戏运行时，无法无游戏单测；由游戏内验证覆盖。

**游戏内验证**：

- 单殖民者执行狩猎 Job 时，自动携带/自动装备/工作重配不再被暂停。
- 双地图（主殖民地 + 第二殖民地）场景：地图 A 发生袭击，地图 B 的携带/装备照常执行；A 恢复后恢复。
- 手动「立即配置工作」在征召/战斗状态下弹出跳过提示；「立即携带/立即装备」部分阻塞时只处理未阻塞地图。
- 连续运行观察：同一 tick 不再同时执行多个重阶段；60 tick 周期内全图 Pawn 遍历次数为 1。

### 8. 分期

| 期 | 内容 | 风险 |
|---|---|---|
| **P0** | `CombatSignalRules`/`SchedulerRules` + 单测；合并扫描；每次检查只执行一个重阶段 | 中（调度语义变化） |
| **P1** | 按地图阻塞接入 Work/Carry/Equip 三个分配器；手动触发统一守卫 | 中 |
| **P2** | 首次初始化错位起点；翻译键、README、CHANGELOG | 低 |

## 决策记录（唯一决策台账）

| # | 议题 | 结论 | 依据 | 被否决项（及理由） | 代码落点 |
|---|---|---|---|---|---|
| D1 | 「战斗 Job」判据 | 与 `ContextDetector` 一致：`drafted` 或（`alwaysShowWeapon` 且非 `Hunt`/`PredatorHunt`）；其余 `alwaysShowWeapon`（含 Capture/Arrest）仍算战斗 | README 与 `GearContext.cs:39-46` 既有口径；保守优先 | 扩大白名单排除 Arrest/Capture（改变既有保守口径，另立需求） | `CombatSignalRules.cs`、`AutoExecutor.cs` |
| D2 | 玩家侧统计范围 | 仅 `Faction == Faction.OfPlayer` 且 `RaceProps.Humanlike` 且未死亡/未倒地 | 现状对全阵营扫描导致敌对战斗姿态/访客误触发 | 保持全阵营（误暂停源） | `AutoExecutor.SweepWorldSignals` |
| D3 | 暂停粒度 | 工作/携带/装备按地图阻塞；战斗档案袭击窗口保持全局 | 地图隔离收益明确；袭击窗口按地图需重做 `EquipAllocator` 状态机，收益低 | 全部模块按地图（含战斗档案，改动大风险高） | `AutoExecutor.IsMapCombatBlocked`、三个分配器 |
| D4 | 扫描合并方式 | 每 60 tick 单次 `SweepWorldSignals` 惰性产出三类信号 | 一次遍历替代 2–3 次；按需分支避免无谓判断 | 各阶段自带独立扫描/计时（仍多遍遍历） | `AutoExecutor.cs` |
| D5 | 尖峰控制策略 | `SelectHeavyPhase` 每检查周期最多一个重阶段（逾期最大优先，并列 work→equip→carry）+ 首次错位起点 | 硬上限保证同 tick 不并发重阶段，错位降低连续碰撞概率 | 只靠错位（周期可调会再碰撞）；随机延迟（不可测、行为不确定） | `SchedulerRules.cs`、`AutoExecutor.TryTick` |
| D6 | 手动触发守卫 | `TriggerWorkNow` 纳入与携带/装备相同的 `skipAutoInCombat` 守卫，并统一先刷新信号、全阻塞才拒绝 | `SetPriority` 会取消 Job，战斗/手术中手动触发有实际风险 | 保持 Work 无守卫（与 README 风险说明冲突） | `AutoExecutor.Trigger*Now` |

门禁：`Proposed` → `Accepted` 前本表不得有「待定」；结论只在本书出现，别处只引用编号。

## Consequences

- **正向**：狩猎/押送不再暂停自动化；多地图互不误伤；每 60 tick 全图遍历由 2–3 次降到 1 次；同 tick 多重重配尖峰消除；三个手动触发行为一致。
- **负向**：`AutoExecutor` 调度逻辑复杂度上升；分配器需要读取 `AutoExecutor.IsMapCombatBlocked`（新增 Core → 模块的反向调用，但方向与现有 `AutoExecutor` 调分配器相反，需保持无循环依赖——`AutoExecutor` 引用分配器、分配器引用 `AutoExecutor` 静态方法会形成命名空间级循环：**缓解**：把阻塞判定放到独立静态 `Core/CombatGate.cs`，`AutoExecutor` 写入 `blockedMaps`，分配器只读 `CombatGate.IsBlocked(Map)`，避免 `Auto*` 模块反向依赖 `AutoExecutor`）。
- **风险与缓解**：手动触发刷新信号会同步触发一次全图遍历（玩家主动点击，可接受）；`blockedMaps` 为 `Map` 引用集合，换档时随 ADR 0001 的 Reset 清空。

> 注：`CombatGate` 拆出后，ADR 0001 的 `AutoExecutor.ResetRuntimeState()` 需同时清空 `CombatGate` 的阻塞集合（落地时一并实现）。

## 落地状态（随实现更新）

| 期 | 状态 | 代码落点 | 测试 | 提交 |
|---|---|---|---|---|
| P0 | 完成 | `Core/CombatSignalRules.cs`、`Core/SchedulerRules.cs`、`Core/AutoExecutor.cs`（合并扫描 `SweepWorldSignals`、删除 3 个独立遍历方法、`SelectHeavyPhase` 单重阶段调度、到期/逾期计算） | `Test/AutoEverything.Tests/CombatSignalRulesTests.cs`（8/8）、`SchedulerRulesTests.cs`（32/32） | `44e6c00` |
| P1 | 完成 | `Core/CombatGate.cs`（独立阻塞集合，`AutoExecutor.ResetRuntimeState` 清空）、`AutoExecutor.TryTick` 仅全地图阻塞时暂停重阶段、`TriggerWorkNow/CarryNow/EquipNow` 统一刷新信号 + 全阻塞守卫、三分配器按地图跳过（`WorkAllocator.TryAddCandidate`、`CarryAllocator.ReallocateAll`、`EquipAllocator.CollectCandidates/ShouldSkipPawn`） | 同上 | `399f1ef` |
| P2 | 完成 | 首次初始化 `StaggerOffsetTicks` 错位（clamp ≥0）；`Languages/{ChineseSimplified,English}/Keyed/AE_Keyed.xml` 更新 `AE_TT_SkipInCombat`、新增 `AE_AutoWork_SkippedInCombat`；`README.md`「情境检测规则」「自动执行」「评估周期」「目录结构」「自动携带/自动装备战斗过滤」；`CHANGELOG.md` `[Unreleased]` 修复 | `make test-check` 全绿 + 双语 XML 解析校验 | 本次提交 |

## 交接（会话结束更新）

- 当前阶段：已实现（待游戏内验证）
- 已完成：P0–P2 代码、单测、翻译、README/CHANGELOG 与 ADR 0001 Reset 职责表同步；`make check` 0 警告 0 错误，`make test` 全部通过
- 下一步：游戏内验证（①单殖民者狩猎时自动携带/装备/工作重配不被暂停；②双地图 A 袭击时 B 照常、A 恢复后补跑；③全阻塞时「立即配置工作/携带/装备」弹跳过提示，部分阻塞只处理未阻塞地图；④观察同 tick 不再并发多个重阶段）；下一项进入第 4 项 UI 架构整理（spec 已写，待评审/实现）
- 已知坑：`CombatGate` 独立于 `AutoExecutor` 避免循环依赖（已落地）；首初始化错位后 `lastTick` clamp 到 0 保持 `work.lastTick < 0` 哨兵语义；`SelectHeavyPhase` 只接受正数逾期量，生产侧到期时至少传 1；分配器跳过阻塞地图发生在 Map/Pawn 依赖处，无游戏运行时单测不可覆盖，由游戏内验证
- 最近一次全绿：2026-12-17 `make test-check`（`[CombatSignalRules] 8/8`、`[SchedulerRules] 32/32`、`All tests passed.`）