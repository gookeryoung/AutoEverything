# 任务：设置变更写盘与缓存失效管线（S1）

> 需求确认后按顺序执行；每步完成即跑 `make check`。
> 状态：已完成（2026-12-17，`make test-check` 全绿：`[SettingsFlushRules] 12/12 passed`）。

1. **纯逻辑 + 单测**
   - 新增 `Source/AutoEverything/Core/SettingsFlushRules.cs`：`ShouldFlush(bool dirty, float nowSeconds, float lastChangeSeconds, float debounceSeconds, bool force)`。
   - 新增 `Test/AutoEverything.Tests/SettingsFlushRulesTests.cs`，登记到 `Program.cs`：未脏 / 窗口内 / 恰好到阈值 / 超过阈值 / force / 同帧连续变更。
2. **统一变更管线（`Core/AESettings.cs`）**
   - 新增运行时字段 `settingsDirty`、`tierCacheDirty`、`settingsLastChangeRealtime`（不进 `ExposeData`）。
   - 新增 `NotifyChanged(bool affectsTierRules)`、`FlushSettings(bool force)`（写盘 + 按需 `TierCacheService.Clear()`）。
3. **UI 接入（`UI/MainTabWindow_AutoEverything.cs`）**
   - 删除 `private static bool settingsDirty`；全部 `settingsDirty = true` 与 3 处 `Write()` 改为 `AESettings.NotifyChanged(true/false)`（按 spec 分类表）。
   - `DoWindowContents` 末尾改调 `AESettings.FlushSettings(false)`；重写 `PostClose()` 调 `AESettings.FlushSettings(true)`。
   - 头像标识/伤痕开关变化保留即时 `RoleIconDef.ClearIconCache()` / `ScarMarkDef.ClearCache()` 调用（不再清评级缓存）。
4. **其余入口**
   - `Core/AESettings.Judgement.cs` 的 `MoveRoleGroup` / `SwapRoleGroupOrder`：`Write()` 改为 `NotifyChanged(false)` + `FlushSettings(true)`（拖拽换序立即落盘语义不变）。
   - `Core/AESettings.cs` 的 `DrawSettings`（Mod 选项页）：开关与排序选择改走 `NotifyChanged(...)`（主开关/调试/排序为 `false`；`autoTierTag`/`autoDrugPolicyEnabled` 等按分类），并在设置窗返回前由游戏写盘逻辑覆盖；确认不再遗漏缓存失效。
5. **文档与门禁**
   - README 配置入口表述同步（C6）；CHANGELOG `[Unreleased]` 修复分组补「拖动滑块不再逐帧写盘/清缓存」。
   - `make test-check` 全绿后提交。