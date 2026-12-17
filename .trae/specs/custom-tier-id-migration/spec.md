# 需求卡片：自定义评级主键迁移与管理入口

- 主题目录：`.trae/specs/custom-tier-id-migration/`
- 来源 / 提出人：用户（2026-12-17，设计评审第 5 项）
- 日期：2026-12-17
- 关联 ADR：`docs/adr/0003-custom-tier-id-migration.md`
- 定级：**S2**（ModSettings 持久化字段格式变化 + 判定查询方式变化）
- 状态：**已确认**（ADR 0003 Accepted）

## 需求原句（逐字）

> 请继续针对逻辑和UI的设计，结合最佳实践，给出优化改进建议。

> 按建议继续

本次立项范围：已确认建议清单第 5 项「**自定义评级主键迁移（thingIDNumber）+ 管理入口**」——`customTierEntries` 用「档次#名字」字符串匹配导致重名覆盖、死亡残留、无法查看清除；迁移为 ID + 名字快照并在人员评级页补管理块。

## 可实施约束（C1..Cn）

| # | 需求句（原文片段） | 可实施约束 | 涉及模块 | 验收方式 |
|---|---|---|---|---|
| C1 | 主键迁移为 thingIDNumber + 名字快照 | 新持久化键 `ae_customTierIdEntries`（`List<string>`），元素格式 `thingIDNumber\|档次枚举名\|名字快照`；前两个 `\|` 切分，其余整段为名字（保留名字中的 `\|`） | `Core/AESettings.cs`、`Core/CustomTierRules.cs` | 单测（往返/含分隔符名字） |
| C2 | 旧存档双读兼容 | `LoadingVars` 时双读旧键 `ae_customTierEntries`（格式 `档次#名字`，沿用 `IndexOf('#')` 切分）；保存只写新键；新键为空且存在旧条目时，首次进入游戏会话按当前可管理 Pawn 的纯净名迁移（重名全部迁移） | `Core/AESettings.cs`、`Core/AutoExecutor.cs` | 单测（旧条目解析）+ 旧存档加载验证 |
| C3 | 判定命中条件 | 仅当 `thingIDNumber` 相等且名字快照等于当前 `GetPawnLookupName(pawn)` 时命中；`CombatEvaluator.GetCombatTier` 与 `AEDebug.Label` 改用 `AESettings.TryGetCustomTier(Pawn, out CombatTier)` | `RoleEvaluation/CombatEvaluator.cs`、`Core/AEDebug.cs`、`Core/AESettings.cs` | 单测 + 游戏内验证 |
| C4 | 管理 UI | 人员评级页新增「自定义评级」块：列出条目（名字、档位、生效/未匹配状态）、单条清除、全部清除；本期不提供新增设置入口；块内空态有提示文案 | `UI/MainTabWindow_AutoEverything*.cs`、翻译键 | 游戏内验证 + 双语键齐全 |
| C5 | 不注入存档组件 | 不新增 `GameComponent`/`WorldComponent`；不改自动评级公式、默认值与其他 `ae_` 键 | `Core/` | 代码审查 + 旧存档正常加载 |
| C6 | 纯逻辑可测 | 解析/格式化/匹配/旧格式解析抽 `Core/CustomTierRules.cs` 并配 `CustomTierRulesTests.cs` | `Core/`、`Test/` | `make test` 全绿 |

## 现状影响面（候选）

| # | 疑似受影响能力 | 候选位置 | 备注 |
|---|---|---|---|
| 1 | 自定义评级存储与字符串解析 | `Source/AutoEverything/Core/AESettings.cs:33-34, 122-124, 191-266` | `customTierEntries` / `ae_customTierEntries` / `customTierMap` / `SetCustomTier` / `ClearCustomTier` / `TryGetCustomTier` |
| 2 | 自定义评级判定入口 | `Source/AutoEverything/RoleEvaluation/CombatEvaluator.cs:45-46, 457-466` | 以 `GetPawnLookupName(pawn)` 查表 |
| 3 | DEBUG 评级显示入口 | `Source/AutoEverything/Core/AEDebug.cs:54-59` | 同样按名字查询 |
| 4 | `SetCustomTier` / `ClearCustomTier` 无调用方 | `Core/AESettings.cs:227-251` | 原 ITab 已移除，设置入口缺失 |
| 5 | 人员评级页布局 | `Source/AutoEverything/UI/MainTabWindow_AutoEverything.cs:541-613` | 推荐在配偶豁免块下方插入「自定义评级」管理块 |
| 6 | README「自定义评级识别码」 | `README.md` 对应章节 | 需同步新键、迁移与管理入口口径 |

## 未决问题

无（存储归属、迁移时机与 UI 范围已在 ADR 决策记录中定案，待人工评审）。

## 卡点

- [x] 每条需求句都有 C 编号约束（无遗漏、无「待定」）
- [x] 需求方确认（S2：ADR 已评审通过）