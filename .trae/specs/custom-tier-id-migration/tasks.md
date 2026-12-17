# 任务：自定义评级主键迁移与管理入口（S2）

> 需求确认 + ADR 评审通过后按顺序执行；每步完成即跑 `make check`。

1. **纯逻辑 + 单测**
   - 新增 `Source/AutoEverything/Core/CustomTierRules.cs`：`CustomTierEntry` struct（`ThingId/Tier/Name`）、`Format`、`TryParse`（前两个 `|` 切分）、`Matches`、`TryParseLegacy`。
   - 新增 `Test/AutoEverything.Tests/CustomTierRulesTests.cs`，登记到 `Program.cs`：往返、名字含 `|`/`#`、非法条目忽略、匹配矩阵（同 ID 同名/同 ID 异名/异 ID 同名）、旧格式解析、重名多 Pawn 迁移列表。
2. **`AESettings` 存储与索引（`Core/AESettings.cs`）**
   - 新增 `customTierIdEntries`（`List<string>`，键 `ae_customTierIdEntries`）、运行时 `legacyCustomTierEntries`（不保存）与 `customTierIndex`（`Dictionary<int, CustomTierEntry>`）。
   - `ExposeData`：新键双向读写；`LoadingVars` 时只读旧键 `ae_customTierEntries`；保存不再写旧键。
   - `SetCustomTier(Pawn, CombatTier)`、`ClearCustomTier(int thingId)`、`ClearAllCustomTiers()`、`TryGetCustomTier(Pawn, out CombatTier)`、`RebuildCustomTierIndex()`；删除按名字查询的旧重载（确认无调用方）。
3. **迁移流程**
   - 新增 `AESettings.TryMigrateLegacyCustomTiers()`：扫描当前存档可管理 Pawn 的 `GetPawnLookupName`，旧条目按名字匹配全部 Pawn 写成新条目；未匹配条目计数并 `AEDebug.Log`；完成后清空旧列表、重建索引、标脏（现有 `settingsDirty = true`；若 `settings-write-pipeline` 已落地改走 `AESettings.NotifyChanged(true)`）。
   - `AutoExecutor.TryTick` 在 `RuntimeState.EnsureCurrentSession()` 之后调用（仅当旧列表非空时进入）。
4. **调用点切换**
   - `CombatEvaluator.GetCombatTier` 与 `AEDebug.Label` 改调用 `AESettings.TryGetCustomTier(pawn, out tier)`。
5. **管理 UI（`UI/MainTabWindow_AutoEverything.Rating.cs`）**
   - 在配偶豁免块下方新增「自定义评级」块：遍历 `customTierIndex` 绘制行（名字、档位、生效/未匹配状态、清除按钮）；标题右侧显示条目数；底部「清除全部自定义评级」；空态提示。
   - 生效/未匹配状态用当前游戏可管理 Pawn 按 `CustomTierRules.Matches` 验证（每次打开评级页重算一次即可，避免每帧全量扫描）。
6. **翻译与文档**
   - 新增/更新中英文 `AE_CFG_CustomTier*`、`AE_TT_CustomTier*` 键。
   - README「自定义评级」章节同步新键格式、旧数据迁移、管理入口与全局配置跨存档语义；CHANGELOG `[Unreleased]` 变更分组补条目。
7. **门禁**
   - `make test-check` 全绿后提交。