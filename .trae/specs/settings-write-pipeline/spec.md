# 需求卡片：设置变更写盘与缓存失效管线

- 主题目录：`.trae/specs/settings-write-pipeline/`
- 来源 / 提出人：用户（2026-12-17，设计评审第 2 项）
- 日期：2026-12-17
- 关联 ADR：无（S1）
- 定级：**S1**（跨 `Core/AESettings` 与 `UI` 的持久化管线整理；无存档字段、无判定公式变化）
- 状态：**已确认（2026-12-17 回复「继续」）**

## 需求原句（逐字）

> 请继续针对逻辑和UI的设计，结合最佳实践，给出优化改进建议。

> 按建议继续

本次立项范围：已确认建议清单第 2 项「**设置变更统一入口与防抖写盘 / 缓存失效**」——取消拖动滑块期间逐帧 `Write()` + `TierCacheService.Clear()`，写盘与评级缓存失效统一走单一入口并做防抖，消除 UI 中直接调用 `Write()` 的多条路径。

## 可实施约束（C1..Cn）

| # | 需求句（原文片段） | 可实施约束 | 涉及模块 | 验收方式 |
|---|---|---|---|---|
| C1 | 统一变更入口 | 新增 `AESettings.NotifyChanged(bool affectsTierRules)`；`MainTabWindow_AutoEverything.cs` 内全部 `settingsDirty = true`（17 处）与 3 处直接 `AutoEverythingMod.settings?.Write()`（608 / 933 / 1293 行）以及 `AESettings.Judgement.cs` 的两处 `Write()`（121 / 134 行）、`AESettings.DrawSettings` 的开关/排序选择，全部改走该入口 | `Core/AESettings.cs`、`UI/MainTabWindow_AutoEverything.cs`、`Core/AESettings.Judgement.cs` | 代码检索确认无残留直接 `Write()`/`settingsDirty` 赋值 |
| C2 | 防抖写盘 | 连续拖动滑块/连续修改期间不逐帧 `Write()`；最后一次变更后静默 ≥ 0.25s 时写盘一次；窗口关闭（`PostClose`）时强制立即落盘一次，不丢配置 | `Core/AESettings.cs`、`UI/MainTabWindow_AutoEverything.cs` | 单测（纯策略函数）+ 游戏内拖滑条验证只写一次 |
| C3 | 评级缓存按需失效 | 仅 `affectsTierRules == true` 的变更在落盘时调用一次 `TierCacheService.Clear()`；角色图标条件变化继续即时 `RoleIconDef.ClearIconCache()`；携带/装备/工作/通用等无关参数变化不清评级缓存 | `Core/AESettings.cs`、`UI/MainTabWindow_AutoEverything.cs` | 单测 + 代码审查 |
| C4 | 回调路径不丢失 | FloatMenu 回调（配偶豁免档位、高价值档位、默认排序、评分预设、最低品质）只置脏标，由同一管线落盘；玩家选完立刻关窗由 `PostClose` 强制落盘 | `UI/MainTabWindow_AutoEverything.cs` | 游戏内验证：选完立即关窗重开设置仍在 |
| C5 | 纯逻辑可测 | 防抖判定抽 `Source/AutoEverything/Core/SettingsFlushRules.cs`：`ShouldFlush(bool dirty, float nowSeconds, float lastChangeSeconds, float debounceSeconds, bool force)`；配 `Test/AutoEverything.Tests/SettingsFlushRulesTests.cs` | `Core/`、`Test/` | `make test` 全绿 |
| C6 | 语义保持 | 内存中的设置值仍即时生效（下一 tick/下一帧读到新值）；README 中「修改后立即生效并自动写盘」同步表述为「修改立即生效，停止修改后自动写盘」 | `README.md`、`CHANGELOG.md` | 文档核对 |

## 现状影响面（候选）

| # | 疑似受影响能力 | 候选位置 | 备注 |
|---|---|---|---|
| 1 | 窗口末尾逐帧写盘 + 清评级缓存 | `Source/AutoEverything/UI/MainTabWindow_AutoEverything.cs:181-188` | `settingsDirty` 每帧为真即 `Write()` + `TierCacheService.Clear()`；拖滑条期间每帧触发 |
| 2 | 直接 `Write()` 路径 | `MainTabWindow_AutoEverything.cs:606-610, 929-935, 1289-1294`；`Core/AESettings.Judgement.cs:115-136` | 回调内直接写盘，绕过统一管线 |
| 3 | `settingsDirty = true` 置位点 | `MainTabWindow_AutoEverything.cs:468, 685, 690, 696, 758, 861, 969, 1045, 1058, 1104, 1202, 1264, 1374, 1403, 1418, 1431, 1567` | 不区分是否影响评级缓存 |
| 4 | Mod 选项页开关/排序 | `Core/AESettings.cs:268-321` | 直接改静态字段，不置脏标、不清缓存（依赖游戏关闭设置窗时写盘） |
| 5 | `TierCacheService.Clear` 调用点 | `MainTabWindow_AutoEverything.cs:187, 609, 934` | 修改评级规则后清缓存 |
| 6 | README 配置入口表述 | `README.md:26`「修改后立即生效并自动写盘」 | 需同步 C6 表述 |

## 方案要点

- **状态字段（`AESettings` 新增，不持久化）**：`private static bool settingsDirty;`、`private static bool tierCacheDirty;`、`private static float settingsLastChangeRealtime;`（`Time.realtimeSinceStartup`）。三者不属于 `ExposeData` 字段。
- **`NotifyChanged(bool affectsTierRules)`**：置 `settingsDirty = true`；若 `affectsTierRules` 置 `tierCacheDirty = true`；刷新 `settingsLastChangeRealtime = Time.realtimeSinceStartup`。
- **`FlushSettings(bool force)`**：以 `SettingsFlushRules.ShouldFlush(settingsDirty, Time.realtimeSinceStartup, settingsLastChangeRealtime, 0.25f, force)` 判定；执行时 `AutoEverythingMod.settings?.Write()`，若 `tierCacheDirty` 则 `TierCacheService.Clear()` 并复位两个脏标。
- **调用点**：
  - `MainTabWindow_AutoEverything.DoWindowContents` 末尾（`EndScrollView` 之后）调用 `AESettings.FlushSettings(false)`；
  - `MainTabWindow_AutoEverything.PostClose()` 重写并先调 `AESettings.FlushSettings(true)` 再 `base.PostClose()`。
- **`affectsTierRules` 分类**：
  - `true`：人员评级页所有配置（评级规则表 9 开关 + 双火数滑条、A/B 阈值、特殊天赋/沉鱼落雁/配偶豁免开关与档位）、高价值档位 `markHighValueTier`（同时会影响 S 档判定展示）。
  - `false`：评级开关 `autoTierTag`、评级范围三开关（只影响前缀应用范围）、分组白名单与顺序（另即时调 `OnGroupByRoleChanged`）、头像标识条件（另即时 `RoleIconDef.ClearIconCache()`，`showScarBars` 同步 `ScarMarkDef.ClearCache()`）、高价值标记开关/通知/扫描范围、工作自动页全部、自动携带数量与周期、用药方案开关、自动装备页全部、通用页主开关/调试/默认排序。
  - 说明：现有实现对任意设置变化都清评级缓存；改为按需失效后，携带/装备/工作等设置仍在下一次执行时直接读取新值，不存在「旧值残留」。
- **组合行为**：当前像素帧拖动滑条 → 每帧 `NotifyChanged` 刷新时间戳 → 停下 0.25s 后 `FlushSettings(false)` 触发一次写盘与一次缓存清理；若期间玩家点了 FloatMenu 选项或关闭窗口，同样由时间戳/`PostClose` 覆盖，无丢失路径。

## 未决问题

无。

## 卡点

- [x] 每条需求句都有 C 编号约束（无遗漏、无「待定」）
- [x] 需求方确认（S1：2026-12-17 回复「继续」）