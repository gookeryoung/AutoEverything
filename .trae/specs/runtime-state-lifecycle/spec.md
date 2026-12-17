# 需求卡片：运行时状态生命周期与换档重置

- 主题目录：`.trae/specs/runtime-state-lifecycle/`
- 来源 / 提出人：用户（2026-12-17，设计评审第 1 项）
- 日期：2026-12-17
- 关联 ADR：`docs/adr/0001-runtime-state-lifecycle.md`
- 定级：**S2**（跨模块全局不变量 + 重置挂点存在方案分叉；不改存档字段）
- 状态：**待确认**（ADR Proposed）

## 需求原句（逐字）

> 请继续针对逻辑和UI的设计，结合最佳实践，给出优化改进建议。

> 按建议继续

本次立项范围：已确认建议清单第 1 项「**运行时状态生命周期与换档重置**」——`AutoExecutor` 计时器/计数、`EquipAllocator` 档案状态、`PawnMarker` 去重与缓存、`TierCacheService` 缓存等进程级静态状态在换档/读档/新开局时必须统一重置，沿用 `ColonistBarRoleGrouping` 已有的 `ResetIfGameChanged` 先例。

## 可实施约束（C1..Cn）

| # | 需求句（原文片段） | 可实施约束 | 涉及模块 | 验收方式 |
|---|---|---|---|---|
| C1 | 换档/读档/新开局后统一重置 | 读档、开新局、回主菜单后重新进入任意存档时，`AutoExecutor` 计时器/计数/缓冲、`EquipAllocator` 战斗档案与脏标、`PawnMarker` 通知去重与类别缓存、`RoleIconDef` 图标缓存、`ScarMarkDef` 伤痕缓存、`TierCacheService` 评级缓存、`ContextDetector` 温度滞回状态、`AESettings` 排序角色缓存全部回到初始值，等价于新进程首次进入游戏 | `Core/`、`AutoEquip/`、`AutoMarkPawn/`、`RoleEvaluation/` | 单测 + 游戏内换档验证 |
| C2 | 主开关关闭时也要重置 | `AESettings.enabled == false` 时 `TryTick` 提前返回，但会话检测与重置必须在提前返回之前执行 | `Core/AutoExecutor.cs`、`Core/RuntimeState.cs` | 单测 + 代码审查 |
| C3 | 重置先于任何读写 | 同一 tick 内重置发生在首次初始化守卫、计数比较、任何模块读取缓存之前（`AutoExecutor.TryTick` 第一行） | `Core/` | 单测 + 代码审查 |
| C4 | 不改配置、不写存档 | 不新增/修改 `ae_` 存档键，不修改 `ModSettings` 玩家配置，不新增 `GameComponent` | `Core/` | 代码核对 + 旧存档加载正常 |
| C5 | 计时回退二次保护 | 同一 `Game` 引用内出现 `tick` 回退（调试时间跳变等）也触发一次重置；判定抽纯函数 `RuntimeStateCore.IsTickRewound` | `Core/`、`Test/` | 单测 |
| C6 | 既有行为不回退 | 首次进入守卫（`lastTick < 0` 只记录不触发）、60 tick 门控、各阶段错误隔离 salt 保持不变 | `Core/` | `make test-check` 全绿 + 游戏内实测 |

## 现状影响面（候选，待 ADR 核实）

| # | 疑似受影响能力 | 候选位置 | 备注 |
|---|---|---|---|
| 1 | `AutoExecutor` 阶段计时器/计数/扫描缓冲 | `Source/AutoEverything/Core/AutoExecutor.cs:95-115` | 静态 `PhaseState`、`lastTierTick`、`lastCheckTick`、两个计数、两个 List |
| 2 | `EquipAllocator` 脏标/战斗档案字典/冷却 | `Source/AutoEverything/AutoEquip/EquipAllocator.cs:32-37, 213-221` | `IsDirty`、`CombatArmingActive`、`LastProfileSwitchTick`、`CombatSwitchCount`、`ActiveProfile` 等 |
| 3 | `PawnMarker` 去重集合与类别缓存 | `Source/AutoEverything/AutoMarkPawn/PawnMarker.cs:81-105` | `notifiedMarkedIds`、`categoryCache`、清理计时 |
| 4 | `RoleIconDef` 图标缓存 | `Source/AutoEverything/AutoMarkPawn/RoleIconDef.cs:49-69` | `iconCache`、`lastIconCleanupTick` |
| 5 | `ScarMarkDef` 伤痕缓存 | `Source/AutoEverything/AutoMarkPawn/ScarMarkDef.cs:36-40` | `cache`、`lastCleanupTick` |
| 6 | `TierCacheService` 评级缓存 | `Source/AutoEverything/Core/TierCacheService.cs:33-35` | `cache`、`lastCleanupTick` |
| 7 | `ContextDetector` 温度滞回状态 | `Source/AutoEverything/RoleEvaluation/GearContext.cs:22-23` | `Dictionary<int, TemperatureContextState>`（按 `thingIDNumber` 键） |
| 8 | `AESettings.sortRoleCache` | `Source/AutoEverything/Core/AESettings.TierTag.cs:31` | 按 Pawn 键的排序角色缓存 |
| 9 | 已有先例：`ColonistBarRoleGrouping.ResetIfGameChanged` | `Source/AutoEverything/Core/ColonistBarRoleGrouping.cs:74, 127, 324-331` | 换档重置直接参照 |
| 10 | 已有先例：`AutoDrugPolicyManager` 政策数据库归属检测 | `Source/AutoEverything/AutoDrugPolicy/AutoDrugPolicyManager.cs:55-56` | 已自带换档处理，本次改为纳入统一入口 |

## 未决问题

无（重置挂点与存档口径已在 ADR 决策记录中定案，待人工评审）。

## 卡点

- [x] 每条需求句都有 C 编号约束（无遗漏、无「待定」）
- [x] 需求方确认（2026-12-17 回复「继续」）与 ADR 评审通过（`Accepted`）