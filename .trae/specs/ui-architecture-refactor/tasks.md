# 任务：配置窗口 UI 架构整理与交互一致性（S1）

> 需求确认后按顺序执行；每步完成即跑 `make check`。

1. **纯逻辑 + 单测**
   - 新增 `Core/UiActionQueue.cs`（`UiAutoAction` 位标、`Enqueue`、`TryDequeue`、`Clear`）。
   - 在 `UI/ConfigTabLayout.cs` 增加 `internal enum ConfigTab`、`TabStatusRules.IsTabActive(int tab, ModuleSwitchState state)`、`ModuleSwitchState` struct。
   - 新增 `Test/AutoEverything.Tests/UiActionQueueTests.cs`、`TabStatusRulesTests.cs`，登记到 `Program.cs`。
2. **作用域封装**
   - 新增 `UI/UiScope.cs`：`UiScope`（快照/恢复 `Text.WordWrap`、`Text.Anchor`、`Text.Font`、`GUI.color`、`GUI.enabled`）与 `SectionScope`（取代 `BeginSection`/`EndSection` 与三个静态几何字段）。
   - 替换全部调用点；修正字体恢复为进入前字体。
3. **partial 拆分**
   - 按页拆出 `MainTabWindow_AutoEverything.{Rating,Person,Work,Carry,Equip,General}.cs`；仅移动代码，不改逻辑；`make check`。
4. **禁用态**
   - 按 spec §依赖表用 `UiScope(enabled: ...)` 包裹从属区块，并挂「先开启 `<父开关名>`」Tooltip。
5. **标签状态指示**
   - 标签栏按 `TabStatusRules` 绘制 `●`/`○` 圆点与 Tooltip（`AE_TT_TabStatusOn` / `AE_TT_TabStatusOff` / `AE_TT_TabStatusMasterOff`）。
6. **延迟动作**
   - 把勾选即时触发（高价值标记开关/扫描范围、自动装备启用）与全部「立即…」按钮改为 `UiActionQueue.Enqueue(...)`；`AutoExecutor.TryTick` 顶部消费并分发 `Trigger*Now`。
7. **控件交互**
   - `DrawIntSlider`/`DrawSecondsSlider` 增加 `−`/`+` 按钮；副武器单元格改 `− / n / +`（边界禁用）。
   - `ExecuteEquip(showMessage:true)` 消息附带 `LastDetails` 前 3 条（`AE_AutoEquip_ResultDetails`）。
8. **翻译与文档**
   - 新增/更新中英文翻译键；README 配置入口章节同步；CHANGELOG `[Unreleased]` 变更分组补条目。
9. **门禁**
   - `make test-check` 全绿后提交。