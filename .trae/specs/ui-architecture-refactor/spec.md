# 需求卡片：配置窗口 UI 架构整理与交互一致性

- 主题目录：`.trae/specs/ui-architecture-refactor/`
- 来源 / 提出人：用户（2026-12-17，设计评审第 4 项）
- 日期：2026-12-17
- 关联 ADR：无（S1）
- 定级：**S1**（跨 `UI/` 与 `Core/` 小工具的结构整理 + 交互增强；无存档字段、无判定公式变化）
- 状态：**待确认**

## 需求原句（逐字）

> 请继续针对逻辑和UI的设计，结合最佳实践，给出优化改进建议。

> 按建议继续

本次立项范围：已确认建议清单第 4 项「**UI 架构整理：Section/UiScope、partial 拆分、禁用态、标签页状态指示、延迟动作**」及 UI 评审中的控件一致性改进（滑条精调、副武器步进、立即装备反馈）。

## 可实施约束（C1..Cn）

| # | 需求句（原文片段） | 可实施约束 | 涉及模块 | 验收方式 |
|---|---|---|---|---|
| C1 | partial 拆分 | 按页拆分为 partial 文件（主文件保留入口/标签栏/生命周期/共享工具；`Rating/Person/Work/Carry/Equip/General` 各一文件），纯结构迁移，不改设置键、翻译键与既有绘制结果（除本卡片明示的交互变化） | `UI/MainTabWindow_AutoEverything*.cs` | `make check` + 逐页对照 |
| C2 | Section / UiScope 作用域 | 用 `IDisposable` 的 `SectionScope` 替代静态卡片几何字段 `sectionTopY/sectionLeftX/sectionFullWidth`；用 `UiScope` 统一保存/恢复 `Text.WordWrap`、`Text.Anchor`、`Text.Font`、`GUI.color`、`GUI.enabled`；字体恢复为进入前字体（修正写死 `GameFont.Small` 的问题） | `UI/UiScope.cs`、`UI/MainTabWindow_AutoEverything*.cs` | 单测（`SectionScope` 无 Verse 依赖部分可测）+ 视觉回归 |
| C3 | 依赖开关禁用态 | 父开关关闭时从属控件以 `GUI.enabled=false` 渲染（保留显示已保存值，不丢配置）并挂说明 Tooltip；依赖表见 §依赖表 | 各页绘制方法、翻译键 | 游戏内逐项验证 |
| C4 | 标签页启用状态指示 | 6 个标签文案后绘制状态圆点（启用=绿色 `●`，关闭=灰色 `○`），映射见 §标签状态映射；主开关 `enabled=false` 时全部显示灰色；悬停 Tooltip 说明 | `UI/ConfigTabLayout.cs`、标签栏 | 单测（`TabStatusRules`）+ 游戏内验证 |
| C5 | UI 动作延迟执行 | `Draw*` 中勾选即时触发的 `TriggerMarkNow`/`TriggerEquipNow` 及全部「立即…」按钮不再在控件回调中直接执行，改为 `UiActionQueue.Enqueue(...)`；由 `AutoExecutor.TryTick` 顶部（每 tick 门控前）按固定顺序每 tick 取出一个执行 | `Core/UiActionQueue.cs`、`Core/AutoExecutor.cs`、`UI/` | 单测（队列入队/去重/顺序）+ 游戏内验证 |
| C6 | 滑条精调 | `DrawIntSlider` 与 `DrawSecondsSlider` 增加 `−` / `+` 按钮（整数步长 1；秒滑条步长 10 秒），与滑条并存，保持单行不换行 | `UI/MainTabWindow_AutoEverything.cs` | 游戏内验证 / 布局截图 |
| C7 | 副武器数步进 | 副武器数由「点击循环」改为 `− / n / +`（到达 0 或 `EquipRules.MaxSidearms` 时对应按钮禁用） | `UI/MainTabWindow_AutoEverything.cs` | 游戏内验证 |
| C8 | 立即装备反馈可读 | 手动「立即装备」结果消息追加 `EquipAllocator.LastDetails` 前 3 条（超出显示「…等 N 条」），不再只写日志 | `Core/AutoExecutor.cs`、翻译键 | 游戏内验证 |
| C9 | 双语文案与测试 | 新增/修改翻译键中英文同步；保留 `ConfigTabLayout` 测试，新增 `TabStatusRules` / `UiActionQueue` 测试并登记 `Program.cs`；`make test-check` 全绿 | `Languages/`、`Test/` | `make test` 全绿 |

## 依赖表（C3）

| 父开关 | 关闭时禁用（`GUI.enabled=false`）的控件 |
|---|---|
| `autoEquipEnabled` | 自动装备页除「启用自动装备」「立即装备」以外的全部控件（难民开关、周期、恢复默认、角色白名单、武器优先级、护甲与服装整块） |
| `autoEquipArmor` | 战斗/工作双档案、裸体主义者例外、评分预设、护甲最低耐久、护甲最远距离 |
| `autoCarryEnabled` | 自动携带页：携带周期、「立即执行」「恢复默认携带」、食物滑条、成瘾品数量滑条、强化血清开关与数量滑条（「用药方案」开关与「立即分配用药」只依赖 `autoDrugPolicyEnabled`，不受此开关影响） |
| `spouseExemptionEnabled` | 现有行为保持：「配偶豁免最低档位」条件显示（不改成灰显） |

> 所有禁用控件均挂 Tooltip 说明「先开启 `<父开关名>`」；参数值保持可读、不丢失。

## 标签状态映射（C4）

| 标签 | 圆点启用条件 |
|---|---|
| 人员评级 | `autoTierTag` |
| 分组标记 | `groupColonistBarByRole \|\| autoMarkPawn` |
| 工作自动 | `autoWorkEnabled` |
| 自动携带 | `autoCarryEnabled \|\| autoDrugPolicyEnabled` |
| 自动装备 | `autoEquipEnabled` |
| 通用调试 | `enabled`（主开关） |

主开关 `enabled == false` 时：所有圆点强制灰色，Tooltip 提示「主开关已关闭，全部自动模块暂停」。

## 现状影响面（候选）

| # | 疑似受影响能力 | 候选位置 | 备注 |
|---|---|---|---|
| 1 | 主窗口单文件约 1585 行、全静态绘制方法 | `Source/AutoEverything/UI/MainTabWindow_AutoEverything.cs` | 与 `AESettings.*.cs` partial 习惯一致拆分 |
| 2 | 静态卡片几何字段 | `MainTabWindow_AutoEverything.cs:75-77, 1317-1359` | `BeginSection`/`EndSection` 不能嵌套、异常即串框 |
| 3 | 手写状态保存/恢复与字体写死恢复 | `MainTabWindow_AutoEverything.cs:496-506, 774-789, 1330-1338` 等 | 多处恢复为 `GameFont.Small` 而非进入前字体 |
| 4 | 勾选即触发重动作 | `MainTabWindow_AutoEverything.cs:913-916, 1026-1029` | 在 OnGUI 期间全图扫描/派发 Job |
| 5 | 全部「立即…」按钮 | `MainTabWindow_AutoEverything.cs:551-560, 877-880, 920-923, 962-965, 992-995, 1040-1041` | 直接在控件回调里调 `AutoExecutor.Trigger*Now` |
| 6 | 标签栏 | `MainTabWindow_AutoEverything.cs:193-228` | 无启用状态指示 |
| 7 | 滑条/副武器/立即装备反馈 | `MainTabWindow_AutoEverything.cs:1397-1420, 1175-1182`、`Core/AutoExecutor.cs:406-436` | 无 ± 精调、点击循环、细节只进日志 |
| 8 | 翻译文件与测试 | `Languages/{ChineseSimplified,English}/Keyed/AE_Keyed.xml`、`Test/AutoEverything.Tests/ConfigTabLayoutTests.cs`、`Program.cs` | 新增键与测试登记 |

## 方案要点

- **文件拆分**：
  - `UI/MainTabWindow_AutoEverything.cs`：`InitialSize`、`PreOpen`、`PostClose`、`DoWindowContents`、`DrawTabBar`、`GetTabLabelKey`、共享常量/颜色与绘制工具（`BeginSection` 系删除）。
  - `UI/MainTabWindow_AutoEverything.Rating.cs` / `.Person.cs` / `.Work.cs` / `.Carry.cs` / `.Equip.cs` / `.General.cs`：各页 `Draw*` 与专属常量。
  - `UI/UiScope.cs`：`UiScope`（`IDisposable` struct，构造时快照 `WordWrap/Anchor/Font/color/GUI.enabled`，`Dispose` 恢复）与 `SectionScope`（构造时记录几何并缩进，`Dispose` 描边并恢复列宽/缩进）。
  - `UI/ConfigTabLayout.cs`：迁入 `internal enum ConfigTab`、`TabStatusRules.IsTabActive(int tab, ModuleSwitchState s)`、`ModuleSwitchState` struct；`UiActionQueue` 放 `Core/UiActionQueue.cs`（`enum UiAutoAction` 位标 + `Enqueue/TryDequeue`，纯状态无 Verse 依赖）。
- **禁用态实现**：`using (new UiScope(enabled: parentOn))` 包裹从属区块；禁用时 `GUI.enabled=false` 下 RimWorld `Widgets` 控件自动灰显且不可点；Tooltip 仍可用 `TooltipHandler.TipRegion` 正常挂载。禁用提示键统一 `AE_TT_RequiresParentOn`（可传父开关名参数）。
- **延迟动作**：`UiAutoAction` 位标：`Tier=1<<0, Work=1<<1, Mark=1<<2, Carry=1<<3, Equip=1<<4, DrugPolicy=1<<5`；`UiActionQueue.Enqueue(action)` 置位去重；`TryDequeue(out action)` 取最低位并清零（固定顺序 Tier→Work→Mark→Carry→Equip→DrugPolicy）。`AutoExecutor.TryTick` 在 `RuntimeState.EnsureCurrentSession()` 之后、`if (!AESettings.enabled) return;` 之前消费一个动作并调用对应 `Trigger*Now()`（单次消费，避免同 tick 连续触发多个重动作；`enabled=false` 时仍允许手动触发，与现有手动入口行为一致）。
- **交互细节**：
  - `DrawIntSlider` 增加可选 `step`（默认 1），滑条右侧布置 `[−][+]` 两个 22px 按钮（放在滑条区域右侧，滑条宽度相应缩短）；`DrawSecondsSlider` 步长 10 秒。
  - 副武器单元格绘制为 `[−] n [+]`：`rule.Sidearms` 范围 `0..EquipRules.MaxSidearms`，边界按钮 `GUI.enabled=false`。
  - `ExecuteEquip(showMessage:true)`：`LastDetails` 取前 3 条拼接进消息（新键 `AE_AutoEquip_ResultDetails`，含 `{0}` 人数、`{1}` 明细；无明细时退回原 `AE_AutoEquip_Result`）。

## 未决问题

无。

## 卡点

- [x] 每条需求句都有 C 编号约束（无遗漏、无「待定」）
- [ ] 需求方确认（S1：卡片确认后进入实现）