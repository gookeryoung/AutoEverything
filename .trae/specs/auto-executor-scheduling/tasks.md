# 任务：自动执行器调度与战斗判定重构（S2）

> 需求确认 + ADR 评审通过后按顺序执行；每步完成即跑 `make check`。

1. **纯逻辑 + 单测**
   - 新增 `Source/AutoEverything/Core/CombatSignalRules.cs`：`IsCombatJob(bool alwaysShowWeapon, bool isHuntingJob, bool drafted)`。
   - 新增 `Source/AutoEverything/Core/SchedulerRules.cs`：`IsDue(tick, lastTick, interval)`、`StaggerOffsetTicks(interval, index, count)`、`SelectHeavyPhase(workOverdue, equipOverdue, carryOverdue)`。
   - 新增 `Test/AutoEverything.Tests/CombatSignalRulesTests.cs`、`SchedulerRulesTests.cs`，登记到 `Program.cs`。
2. **合并扫描（`Core/AutoExecutor.cs`）**
   - 新增单次遍历 `SweepWorldSignals`：复用静态集合，同时产出人类like 计数、玩家侧战斗地图集合（`HashSet<Map>`）、敌对存在标志（仅 `autoEquipEnabled && equipCombatProfileEnabled` 时计算）；`skipAutoInCombat=false` 时跳过战斗信号计算。
   - 删除 `CountAllHumanlikeSpawned` / `AnyCombatActive` / `AnyHostileSpawned` 独立遍历；对外提供 `IsMapCombatBlocked(Map map)`。
3. **按地图阻塞接入**
   - `WorkAllocator.ReallocateAll`：跳过位于被阻塞地图的 Pawn（无地图 Pawn 照常处理）。
   - `CarryAllocator.ReallocateAll` / `EquipAllocator.ReallocateAll`：跳过被阻塞地图的候选收集与派发。
   - 战斗档案 `NotifyRaidState` 沿用合并扫描的敌对存在信号。
4. **手动触发统一守卫**
   - `TriggerWorkNow` 增加 `skipAutoInCombat` 守卫；三个手动触发均先刷新战斗信号，再判断是否全部地图被阻塞；全部阻塞时弹跳过消息（新增 `AE_AutoWork_SkippedInCombat`），部分阻塞时只处理未阻塞地图并正常返回结果。
5. **阶段错峰**
   - 首次初始化守卫按 `SchedulerRules.StaggerOffsetTicks` 为 work/equip/carry 设错位起点。
   - `TryTick` 内到期重阶段按 `SelectHeavyPhase` 每次检查只执行一个；被延后阶段保持到期状态，下一检查周期执行。
6. **翻译与文档**
   - 更新 `AE_TT_SkipInCombat`（中英文：按地图暂停、狩猎不计入战斗）；新增 `AE_AutoWork_SkippedInCombat`。
   - README「自动执行」「评估周期」「情境检测规则」同步；CHANGELOG `[Unreleased]` 修复分组补条目。
7. **门禁**
   - `make test-check` 全绿后提交（依赖 ADR 0001 的 Reset 方法时按半开实施，不跨期混提交）。