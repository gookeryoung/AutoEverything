# 任务：运行时状态生命周期与换档重置（S2）

> 需求确认 + ADR 评审通过后按顺序执行；每步完成即跑 `make check`。

1. **纯逻辑 + 单测**
   - 新增 `Source/AutoEverything/Core/RuntimeStateCore.cs`：`IsTickRewound(int lastObservedTick, int currentTick)`（`lastObservedTick >= 0 && currentTick >= 0 && currentTick < lastObservedTick`）。
   - 新增 `Test/AutoEverything.Tests/RuntimeStateCoreTests.cs`，登记到 `Program.cs`：tick 回退 / 相等 / 前进 / 哨兵负值 / 0→0。
2. **统一会话入口**
   - 新增 `Source/AutoEverything/Core/RuntimeState.cs`：`EnsureCurrentSession()` 用 `ReferenceEquals(Current.Game, lastGame)` + `RuntimeStateCore.IsTickRewound` 判定；命中时依次调用各模块 `ResetRuntimeState()`。
   - `AutoExecutor.TryTick` 第一行调用（早于 `AESettings.enabled` 提前返回与 60 tick 门控）。
3. **模块 Reset 方法**
   - `AutoExecutor.ResetRuntimeState()`：四个 `PhaseState` 回 `lastTick=-9999/pending=false`、`lastTierTick=-1`、`lastCheckTick=-9999`、计数回 `-1`、扫描缓冲 `Clear()`。
   - `EquipAllocator.ResetRuntimeState()`：`IsDirty=false`、`detailCollecting=false`、`DetailLines.Clear()`、`raidActive=false`、`lastHostileTick=-99999`、`CombatArmingActive=false`、`LastProfileSwitchTick`/`CombatSwitchCount`/`ActiveProfile` 清空。
   - `TierCacheService.ResetRuntimeState()`：`cache.Clear()`、`lastCleanupTick=-9999`。
   - `PawnMarker.ResetRuntimeState()`：`notifiedMarkedIds.Clear()`、`categoryCache.Clear()`、`lastCategoryCleanupTick=-9999`、缓冲清空。
   - `RoleIconDef.ResetRuntimeState()` / `ScarMarkDef.ResetRuntimeState()`：缓存与清理计时归零。
   - `ContextDetector.ResetRuntimeState()`：`tempStates.Clear()`。
   - `AESettings.ResetRuntimeCaches()`：`sortRoleCache.Clear()`。
   - `AutoDrugPolicyManager.ResetInitialization()` 改为可被 `RuntimeState` 调用的统一入口（保留自身检测）。
4. **测试补充**
   - 新增 `RuntimeStateResetTests`（调用各 `ResetRuntimeState()` 后断言集合为空、标量回初始值；仅清字段，不触碰 Verse 运行时对象）。
5. **文档与门禁**
   - README「自动执行（AutoExecutor）」/「评估周期」补换档重置说明；CHANGELOG `[Unreleased]` 修复分组补条目。
   - `make test-check` 全绿后提交。