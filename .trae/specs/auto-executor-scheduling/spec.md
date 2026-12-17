# 需求卡片：自动执行器调度与战斗判定重构

- 主题目录：`.trae/specs/auto-executor-scheduling/`
- 来源 / 提出人：用户（2026-12-17，设计评审第 3 项）
- 日期：2026-12-17
- 关联 ADR：`docs/adr/0002-auto-executor-scheduling.md`
- 定级：**S2**（战斗暂停判定口径变化 + 跨 `AutoExecutor`/`AutoWork`/`AutoCarry`/`AutoEquip` 行为变化）
- 状态：**已确认**（ADR 0002 Accepted）

## 需求原句（逐字）

> 请继续针对逻辑和UI的设计，结合最佳实践，给出优化改进建议。

> 按建议继续

本次立项范围：已确认建议清单第 3 项「**调度器：合并扫描、阶段错峰、按地图战斗判定、手动触发守卫**」。

## 可实施约束（C1..Cn）

| # | 需求句（原文片段） | 可实施约束 | 涉及模块 | 验收方式 |
|---|---|---|---|---|
| C1 | 合并扫描 | 每个 60 tick 检查周期对 `map.mapPawns.AllPawnsSpawned` 的遍历不超过一次：同时产出人类like 计数、玩家侧战斗信号（按地图）、敌对存在信号（仅需要时计算）；替换 `CountAllHumanlikeSpawned` + `AnyCombatActive` + `AnyHostileSpawned` 的多次独立遍历 | `Core/AutoExecutor.cs` | 代码审查 + 游戏内性能观察 |
| C2 | 战斗判定口径统一 | 玩家侧战斗信号仅统计玩家阵营人类like：已征召，或执行「非狩猎的 `alwaysShowWeapon` Job」；`Hunt`/`PredatorHunt` 不算战斗（与 `ContextDetector` 口径一致）；抽纯函数 `CombatSignalRules.IsCombatJob(bool alwaysShowWeapon, bool isHuntingJob, bool drafted)` | `Core/CombatSignalRules.cs`、`Core/AutoExecutor.cs`、`RoleEvaluation/GearContext.cs`（只对齐不改） | 单测 |
| C3 | 按地图暂停 | 战斗暂停按地图生效：存在玩家侧战斗信号的地图跳过工作/携带/装备派发；其他地图照常执行；无地图 Pawn（远行队等）不阻塞；`skipAutoInCombat=false` 时不计算该信号且不阻塞 | `Core/AutoExecutor.cs`、`AutoWork/WorkAllocator.cs`、`AutoCarry/CarryAllocator.cs`、`AutoEquip/EquipAllocator.cs` | 单测（阻塞集合判定）+ 游戏内多地图验证 |
| C4 | 手动触发守卫一致 | `TriggerWorkNow` 与 `TriggerCarryNow` / `TriggerEquipNow` 遵守同一暂停规则：先刷新战斗信号；全部地图被阻塞时弹既有跳过提示并拒绝执行；存在未阻塞地图时只处理未阻塞地图并正常弹结果 | `Core/AutoExecutor.cs`、翻译键 | 游戏内验证 |
| C5 | 阶段错峰 | 首次初始化守卫为 work/carry/equip 设错位起点；每个 60 tick 检查周期最多执行一个重阶段（work/carry/equip），逾期最大者优先（并列按 work→equip→carry），被延后者下一周期执行不丢触发；纯逻辑 `SchedulerRules` | `Core/SchedulerRules.cs`、`Core/AutoExecutor.cs` | 单测 |
| C6 | 既有设置键不变 | 不新增/不改 `ae_` 设置键；`skipAutoInCombat` 与各周期配置语义保持；仅更新 `AE_TT_SkipInCombat` 文案并新增 `AE_AutoWork_SkippedInCombat` | `Languages/{ChineseSimplified,English}/Keyed/AE_Keyed.xml` | 双语 Key 齐全 |
| C7 | 纯逻辑可测 | 战斗判定、重阶段选择、错峰偏移、到期判断抽 `*Core`/`*Rules` 纯函数并补单测 | `Test/AutoEverything.Tests/` | `make test` 全绿 |

## 现状影响面（候选）

| # | 疑似受影响能力 | 候选位置 | 备注 |
|---|---|---|---|
| 1 | 每 60 tick 多次全图遍历 | `Source/AutoEverything/Core/AutoExecutor.cs:153, 173, 194, 199` | 殖民者计数 + 人类like 计数 + 战斗判定 + 敌对存在（战斗档案开启时） |
| 2 | 战斗判定把狩猎等 Job 算作战斗 | `Core/AutoExecutor.cs:469-486` | `alwaysShowWeapon` 直接返回 true；原版 `Hunt`/`Capture`/`Arrest` 等 Job 均带 `alwaysShowWeapon=true`（`Data/Core/Defs/JobDefs/Jobs_Work.xml`） |
| 3 | 全局布尔暂停 | `Core/AutoExecutor.cs:194, 204-232` | 任一地图有征召/战斗 Job 则所有地图暂停 |
| 4 | 手动「立即配置工作」无战斗守卫 | `Core/AutoExecutor.cs:244-247` | 对比 `TriggerCarryNow`/`TriggerEquipNow`（273-295）已有守卫 |
| 5 | 首次守卫同起点 + 周期公倍数同帧 | `Core/AutoExecutor.cs:139-150, 212-238` | 默认 work 3600 / carry 6000 / equip 6000 / tier 3000 |
| 6 | 情境检测已有正确狩猎口径 | `RoleEvaluation/GearContext.cs:39-46` | 狩猎先于 `alwaysShowWeapon` 短路，作为 C2 对齐基准 |
| 7 | 战斗档案敌对信号 | `Core/AutoExecutor.cs:198-201`、`AutoEquip/EquipAllocator.cs:224+` | `NotifyRaidState(bool, tick)` 保持全局语义，仅换信号来源 |
| 8 | README 口径 | `README.md`「自动执行」「评估周期」 | 需同步战斗判定与错峰说明 |

## 未决问题

无（判定口径、阻塞粒度与错峰策略均在 ADR 决策记录中定案，待人工评审）。

## 卡点

- [x] 每条需求句都有 C 编号约束（无遗漏、无「待定」）
- [x] 需求方确认（S2：ADR 已评审通过，Accepted）