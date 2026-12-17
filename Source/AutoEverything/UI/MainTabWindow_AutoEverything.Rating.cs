using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using AutoEverything.Core;

namespace AutoEverything.UI
{
    public partial class MainTabWindow_AutoEverything
    {
        // 评级规则表档位颜色：与名字评级着色一致（S+ 统一紫系，SSS 更亮）
        private static readonly Color ColorTierSSS = new Color(1f, 0.80f, 0.25f);
        private static readonly Color ColorTierSS = new Color(0.80f, 0.60f, 1f);
        private static readonly Color ColorTierS = new Color(0.85f, 0.85f, 0.90f);

        // ── 评级判定规则表（S/SS/SSS × 三大维度）──
        // 行 = 档位，列 = 判定维度（乱开枪 / 坚韧格斗 / 工作狂+神经质）。
        // 每格勾选框对应 AESettings 中一条规则开关，取消勾选即该组合不参与评级；
        // 工作狂系列的 SS/SSS 需要专业工作双火数，数值滑条直接放在格内调整。
        private const float TierRuleNameWidth = 76f;
        private const float TierRuleCellGap = 6f;
        private const int TierRuleColumns = 3;
        private const float TierRuleHeaderHeight = 36f;
        private const float TierRuleCheckHeight = 24f;
        private const float TierRuleSliderHeight = 20f;

        /// <summary>人员评级页：评级开关 + 评级判定阈值。</summary>
        private static void DrawRatingTab(Listing_Standard l)
        {
            using (new SectionScope(l, "AE_CFG_Section_PersonSwitch".Translate()))
            {
                DrawCheckbox(l, "AE_AutoTierTag", ref AESettings.autoTierTag, "AE_TT_AutoTierTag");
                l.Gap(2f);

                // 两个动作按钮：立即评级 / 清除评级前缀
                Rect btnRect = l.GetRect(28f);
                float halfW = (btnRect.width - 8f) * 0.5f;
                if (Widgets.ButtonText(new Rect(btnRect.x, btnRect.y, halfW, 28f), "AE_CFG_ApplyTierNow".Translate()))
                {
                    // 延迟到下一 tick 逻辑路径执行，避免 OnGUI 期间全图扫描
                    UiActionQueue.Enqueue(UiAutoAction.Tier);
                }
                if (Widgets.ButtonText(new Rect(btnRect.x + halfW + 8f, btnRect.y, halfW, 28f),
                                       "AE_CFG_ClearTierNow".Translate()))
                {
                    int cleared = AESettings.ClearTierTagsFromAllPawns();
                    Messages.Message("AE_TierTag_ClearResult".Translate(cleared), MessageTypeDefOf.TaskCompletion);
                }
            }

            // 评级范围：决定评级前缀应用到哪些人群（默认全开）
            using (new SectionScope(l, "AE_CFG_Section_TierScope".Translate()))
            {
                bool[] scope = { AESettings.tierScopeColonists, AESettings.tierScopeVisitors,
                    AESettings.tierScopeSlavesPrisoners };
                DrawCheckboxRow(l,
                    new[] { "AE_CFG_TierScope_Colonists", "AE_CFG_TierScope_Visitors",
                        "AE_CFG_TierScope_SlavesPrisoners" },
                    scope,
                    new[] { "AE_TT_TierScope_Colonists", "AE_TT_TierScope_Visitors",
                        "AE_TT_TierScope_SlavesPrisoners" });
                AESettings.tierScopeColonists = scope[0];
                AESettings.tierScopeVisitors = scope[1];
                AESettings.tierScopeSlavesPrisoners = scope[2];
                DrawRuleText(l, "AE_CFG_TierScope_Hint".Translate());
            }

            // S/SS/SSS 规则表：按"档位 × 三大维度"展示并逐条开关，工作狂系列数值可在格内调整
            DrawTierRuleTable(l);

            using (new SectionScope(l, "AE_CFG_Section_TierRules".Translate()))
            {
                DrawIntSlider(l, "AE_CFG_TierAMajorMin", ref AESettings.tierAMajorMin, 1, 5, "AE_TT_TierAMajorMin", true);
                DrawIntSlider(l, "AE_CFG_TierAPassionTotal", ref AESettings.tierAPassionTotal, 1, 9, "AE_TT_TierAPassionTotal", true);
                DrawIntSlider(l, "AE_CFG_TierBMajorMin", ref AESettings.tierBMajorMin, 1, 5, "AE_TT_TierBMajorMin", true);
                DrawIntSlider(l, "AE_CFG_TierBPassionTotal", ref AESettings.tierBPassionTotal, 1, 9, "AE_TT_TierBPassionTotal", true);

                // 三个布尔规则并排成三列表格，选项纵向对齐、节省垂直空间
                bool[] toggles = { AESettings.tierSpecialTalentToS, AESettings.tierBeautySocialToS,
                    AESettings.spouseExemptionEnabled };
                DrawCheckboxRow(l,
                    new[] { "AE_CFG_SpecialTalentToS", "AE_CFG_BeautySocialToS", "AE_CFG_SpouseExemption" },
                    toggles,
                    new[] { "AE_TT_SpecialTalentToS", "AE_TT_BeautySocialToS", "AE_TT_SpouseExemption" }, true);
                AESettings.tierSpecialTalentToS = toggles[0];
                AESettings.tierBeautySocialToS = toggles[1];
                AESettings.spouseExemptionEnabled = toggles[2];

                if (AESettings.spouseExemptionEnabled)
                {
                    CombatTier before = AESettings.spouseExemptionTier;
                    DrawTierSelector(l, "AE_CFG_SpouseExemptionTier", before,
                        "AE_TT_SpouseExemptionTier", tier =>
                        {
                            AESettings.spouseExemptionTier = tier;
                            // FloatMenu 回调延迟执行：只置脏标，由统一写盘管线落盘并在落盘时清评级缓存；
                            // 玩家立即关窗时 PostClose 强制落盘
                            AESettings.NotifyChanged(true);
                        });
                }
            }

            // 自定义评级管理（ADR 0003）：只读展示 + 清除失效/改档条目
            DrawCustomTierSection(l);
        }

        // 管理 UI 显示缓冲（每帧从索引重建，仅条目数规模，不触发全图扫描）
        private static readonly List<CustomTierEntry> customTierDisplayBuffer = new List<CustomTierEntry>();
        private static readonly Color ColorCustomTierActive = new Color(0.55f, 0.85f, 0.55f);

        /// <summary>
        /// 自定义评级管理块：名字快照 + 档位 + 生效状态 + 单条清除 / 清除全部。
        /// 是否存在有效 Pawn 由 AESettings 名册缓存判定（切页、换档、开窗时失效重算）。
        /// </summary>
        private static void DrawCustomTierSection(Listing_Standard l)
        {
            List<CustomTierEntry> entries = customTierDisplayBuffer;
            entries.Clear();
            foreach (KeyValuePair<int, CustomTierEntry> pair in AESettings.customTierIndex)
            {
                entries.Add(pair.Value);
            }

            using (new SectionScope(l, "AE_CFG_CustomTierHeader".Translate(entries.Count)))
            {
                if (entries.Count == 0)
                {
                    DrawRuleText(l, "AE_CFG_CustomTierEmpty".Translate());
                    return;
                }

                // 宽度按文本实测计算，避免不同语言下状态/按钮文字换行或截断
                string activeText = "AE_CFG_CustomTierActive".Translate();
                string staleText = "AE_CFG_CustomTierStale".Translate();
                string clearText = "AE_CFG_CustomTierClear".Translate();
                float clearWidth = Mathf.Max(64f, Text.CalcSize(clearText).x + 20f);
                float statusWidth = Mathf.Max(64f,
                    Mathf.Max(Text.CalcSize(activeText).x, Text.CalcSize(staleText).x) + 12f);

                bool clearedAny = false;
                for (int i = 0; i < entries.Count; i++)
                {
                    CustomTierEntry entry = entries[i];
                    Rect row = l.GetRect(26f);
                    if ((i & 1) == 1) Widgets.DrawBoxSolid(row, ColorRowAlt);

                    bool active = AESettings.IsCustomTierEntryActive(entry);
                    Rect clearRect = new Rect(row.xMax - clearWidth, row.y + 1f, clearWidth, row.height - 2f);
                    Rect statusRect = new Rect(clearRect.x - statusWidth - 4f, row.y, statusWidth, row.height);
                    Rect textRect = new Rect(row.x + 4f, row.y,
                        Mathf.Max(0f, statusRect.x - row.x - 8f), row.height);

                    string label = entry.Name + " · " + entry.Tier;
                    using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft))
                    {
                        Widgets.Label(textRect, label);
                    }
                    using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft,
                        color: active ? ColorCustomTierActive : ColorLabelGray))
                    {
                        Widgets.Label(statusRect, active ? activeText : staleText);
                    }

                    if (Widgets.ButtonText(clearRect, clearText))
                    {
                        AESettings.ClearCustomTier(entry.ThingId);
                        clearedAny = true;
                    }
                    else
                    {
                        TooltipHandler.TipRegion(clearRect, "AE_TT_CustomTierClear".Translate());
                    }
                }

                l.Gap(4f);
                Rect clearAllRect = l.GetRect(28f);
                if (Widgets.ButtonText(clearAllRect, "AE_CFG_CustomTierClearAll".Translate()))
                {
                    AESettings.ClearAllCustomTiers();
                    clearedAny = true;
                }

                if (clearedAny)
                {
                    AESettings.InvalidateCustomTierRoster();
                    if (AESettings.autoTierTag)
                    {
                        // 入队由逻辑 tick 立即重算并刷新 Nick 前缀，避免 OnGUI 期间全图扫描
                        UiActionQueue.Enqueue(UiAutoAction.Tier);
                    }
                }
            }
        }

        private static void DrawTierRuleTable(Listing_Standard l)
        {
            using (new SectionScope(l, "AE_CFG_Section_TierTable".Translate()))
            {
                DrawTierRuleTools(l);

                // 表头：主标题 + 一行小字释义，悬停给出特质全称与判定维度
                Rect header = l.GetRect(TierRuleHeaderHeight);
                DrawTierRuleHeaderCell(new Rect(header.x, header.y, TierRuleNameWidth, header.height),
                    "AE_CFG_TierCol_Tier", null, null);
                DrawTierRuleHeaderCell(TierRuleCellRect(header, 0), "AE_CFG_TierCol_TriggerHappy",
                    "AE_CFG_TierCol_TriggerHappyDesc", "AE_TT_TierCol_TriggerHappy");
                DrawTierRuleHeaderCell(TierRuleCellRect(header, 1), "AE_CFG_TierCol_ToughMelee",
                    "AE_CFG_TierCol_ToughMeleeDesc", "AE_TT_TierCol_ToughMelee");
                DrawTierRuleHeaderCell(TierRuleCellRect(header, 2), "AE_CFG_TierCol_Workaholic",
                    "AE_CFG_TierCol_WorkaholicDesc", "AE_TT_TierCol_Workaholic");

                // SSS：工作狂+严重神经质组合，格内滑条控制所需专业双火数
                DrawTierRuleRowWithSlider(l, CombatTier.SSS, ColorTierSSS,
                    "AE_TierRule_TH_SSS".Translate(), ref AESettings.tierRuleTriggerHappySSS,
                    "AE_TierRule_TM_SSS".Translate(), ref AESettings.tierRuleToughMeleeSSS,
                    "AE_TierRule_Work_SSS".Translate(AESettings.tierSSSWorkMajors),
                    ref AESettings.tierRuleWorkaholicSSS,
                    ref AESettings.tierSSSWorkMajors);

                // SS：工作狂+严重神经质组合即得，不再要求专业双火数
                DrawTierRuleRow(l, CombatTier.SS, ColorTierSS,
                    "AE_TierRule_TH_SS".Translate(), ref AESettings.tierRuleTriggerHappySS,
                    "AE_TierRule_TM_SS".Translate(), ref AESettings.tierRuleToughMeleeSS,
                    "AE_TierRule_Work_SS".Translate(), ref AESettings.tierRuleWorkaholicSS);

                // S：工作狂或严重神经质任一顶级特质 + 至少 1 个专业双火
                DrawTierRuleRow(l, CombatTier.S, ColorTierS,
                    "AE_TierRule_TH_S".Translate(), ref AESettings.tierRuleTriggerHappyS,
                    "AE_TierRule_TM_S".Translate(), ref AESettings.tierRuleToughMeleeS,
                    "AE_TierRule_Work_S".Translate(), ref AESettings.tierRuleWorkaholicS);

                // 档位划分依据：回答"为什么是 S / SS / SSS"
                l.Gap(2f);
                DrawRuleText(l, "AE_CFG_TierRuleBasis".Translate());
                DrawRuleText(l, "AE_CFG_TierRuleBasisNote".Translate());
                DrawRuleText(l, "AE_CFG_TierRulePassionNote".Translate());
                DrawRuleText(l, "AE_CFG_TierTableHint".Translate());
            }
        }

        /// <summary>规则表顶部快捷操作：全选 / 全不选 / 恢复默认（默认值与 AESettings 初始值一致）。</summary>
        private static void DrawTierRuleTools(Listing_Standard l)
        {
            Rect row = l.GetRect(26f);
            const float buttonWidth = 84f;
            const float gap = 6f;
            Rect resetRect = new Rect(row.xMax - buttonWidth, row.y, buttonWidth, 24f);
            Rect noneRect = new Rect(resetRect.x - gap - buttonWidth, row.y, buttonWidth, 24f);
            Rect allRect = new Rect(noneRect.x - gap - buttonWidth, row.y, buttonWidth, 24f);

            if (Widgets.ButtonText(allRect, "AE_CFG_TierRule_All".Translate()))
            {
                SetAllTierRules(true);
                AESettings.NotifyChanged(true);
            }
            if (Widgets.ButtonText(noneRect, "AE_CFG_TierRule_None".Translate()))
            {
                SetAllTierRules(false);
                AESettings.NotifyChanged(true);
            }
            if (Widgets.ButtonText(resetRect, "AE_CFG_TierRule_Reset".Translate()))
            {
                SetAllTierRules(true);
                AESettings.tierSSSWorkMajors = 3;
                AESettings.NotifyChanged(true);
            }
        }

        private static void SetAllTierRules(bool enabled)
        {
            AESettings.tierRuleTriggerHappySSS = enabled;
            AESettings.tierRuleTriggerHappySS = enabled;
            AESettings.tierRuleTriggerHappyS = enabled;
            AESettings.tierRuleToughMeleeSSS = enabled;
            AESettings.tierRuleToughMeleeSS = enabled;
            AESettings.tierRuleToughMeleeS = enabled;
            AESettings.tierRuleWorkaholicSSS = enabled;
            AESettings.tierRuleWorkaholicSS = enabled;
            AESettings.tierRuleWorkaholicS = enabled;
        }

        private static void DrawTierRuleRow(Listing_Standard l, CombatTier tier, Color color,
            string thDesc, ref bool thEnabled, string tmDesc, ref bool tmEnabled,
            string workDesc, ref bool workEnabled)
        {
            // 无滑条的行仍走同一套绘制，用局部占位值避免为滑条传空引用
            int dummy = 0;
            DrawTierRuleRowCore(l, tier, color, thDesc, ref thEnabled, tmDesc, ref tmEnabled,
                workDesc, ref workEnabled, false, ref dummy);
        }

        private static void DrawTierRuleRowWithSlider(Listing_Standard l, CombatTier tier, Color color,
            string thDesc, ref bool thEnabled, string tmDesc, ref bool tmEnabled,
            string workDesc, ref bool workEnabled, ref int workMajors)
        {
            DrawTierRuleRowCore(l, tier, color, thDesc, ref thEnabled, tmDesc, ref tmEnabled,
                workDesc, ref workEnabled, true, ref workMajors);
        }

        private static void DrawTierRuleRowCore(Listing_Standard l, CombatTier tier, Color color,
            string thDesc, ref bool thEnabled, string tmDesc, ref bool tmEnabled,
            string workDesc, ref bool workEnabled, bool hasSlider, ref int workMajors)
        {
            float height = TierRuleCheckHeight + (hasSlider ? TierRuleSliderHeight : 0f) + 2f;
            Rect row = l.GetRect(height);
            Widgets.DrawBoxSolid(row, ColorRowAlt);

            DrawTierRuleTierName(row, tier, color);

            Rect firstCell = TierRuleCellRect(row, 0);
            Rect secondCell = TierRuleCellRect(row, 1);
            Rect workCell = TierRuleCellRect(row, 2);

            DrawTierRuleCell(new Rect(firstCell.x, row.y, firstCell.width, TierRuleCheckHeight),
                ref thEnabled, thDesc);
            DrawTierRuleCell(new Rect(secondCell.x, row.y, secondCell.width, TierRuleCheckHeight),
                ref tmEnabled, tmDesc);
            DrawTierRuleCell(new Rect(workCell.x, row.y, workCell.width, TierRuleCheckHeight),
                ref workEnabled, workDesc);

            if (hasSlider)
            {
                Rect sliderRect = new Rect(workCell.x + 26f, row.y + TierRuleCheckHeight,
                    Mathf.Max(60f, workCell.width - 26f), TierRuleSliderHeight - 2f);
                int prev = workMajors;
                workMajors = Mathf.RoundToInt(Widgets.HorizontalSlider(sliderRect, workMajors, 1, 6));
                if (workMajors != prev) AESettings.NotifyChanged(true);
                TooltipHandler.TipRegion(sliderRect, "AE_TT_TierRuleWorkMajors".Translate());
            }
        }

        private static Rect TierRuleCellRect(Rect row, int index)
        {
            float cellWidth = (row.width - TierRuleNameWidth - TierRuleCellGap * TierRuleColumns)
                / TierRuleColumns;
            return new Rect(row.x + TierRuleNameWidth + index * (cellWidth + TierRuleCellGap),
                row.y, cellWidth, row.height);
        }

        /// <summary>表头单元格：主标题 + 一行小字释义，悬停给出特质全称，避免只靠英文或缩写。</summary>
        private static void DrawTierRuleHeaderCell(Rect rect, string labelKey, string descKey, string tooltipKey)
        {
            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleCenter,
                font: GameFont.Tiny, color: ColorSectionTitle))
            {
                Widgets.Label(new Rect(rect.x, rect.y + 2f, rect.width, 16f), labelKey.Translate());
                if (!string.IsNullOrEmpty(descKey))
                {
                    using (new UiScope(color: ColorLabelGray))
                    {
                        Widgets.Label(new Rect(rect.x, rect.y + 18f, rect.width, 16f), descKey.Translate());
                    }
                }
            }
            if (!string.IsNullOrEmpty(tooltipKey)) TooltipHandler.TipRegion(rect, tooltipKey.Translate());
        }

        /// <summary>
        /// 档位名列：左侧竖条用档位色，档位字母后追加"王牌/核心/高价值"定位，
        /// 让 S/SS/SSS 不只靠字母与颜色区分。
        /// </summary>
        private static void DrawTierRuleTierName(Rect row, CombatTier tier, Color color)
        {
            Widgets.DrawBoxSolid(new Rect(row.x, row.y + 5f, 3f, TierRuleCheckHeight - 10f), color);

            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft, color: color))
            {
                string tierLabel = tier.ToString();
                Widgets.Label(new Rect(row.x + 8f, row.y, TierRuleNameWidth - 8f, TierRuleCheckHeight),
                    tierLabel);

                string roleKey = GetTierRoleKey(tier);
                if (roleKey != null)
                {
                    float tierWidth = Text.CalcSize(tierLabel).x;
                    using (new UiScope(font: GameFont.Tiny, color: ColorLabelGray))
                    {
                        Widgets.Label(new Rect(row.x + 10f + tierWidth, row.y,
                            Mathf.Max(0f, TierRuleNameWidth - 10f - tierWidth), TierRuleCheckHeight),
                            roleKey.Translate());
                    }
                }
            }
        }

        private static string GetTierRoleKey(CombatTier tier)
        {
            if (tier == CombatTier.SSS) return "AE_CFG_TierRole_SSS";
            if (tier == CombatTier.SS) return "AE_CFG_TierRole_SS";
            if (tier == CombatTier.S) return "AE_CFG_TierRole_S";
            return null;
        }

        /// <summary>
        /// 规则单元格：复选框 + 可点击的整格说明文字。
        /// 规则关闭时文字变灰，便于一眼看出哪些组合当前不参与评级。
        /// </summary>
        private static void DrawTierRuleCell(Rect cell, ref bool enabled, string desc)
        {
            bool prev = enabled;
            Widgets.DrawHighlightIfMouseover(cell);
            Widgets.Checkbox(new Vector2(cell.x, cell.y + Mathf.Floor((TierRuleCheckHeight - 24f) * 0.5f)),
                ref enabled);

            Rect labelRect = new Rect(cell.x + 26f, cell.y,
                Mathf.Max(0f, cell.width - 26f), TierRuleCheckHeight);

            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft,
                font: GameFont.Tiny, color: enabled ? Color.white : ColorLabelGray))
            {
                Widgets.Label(labelRect, desc);
            }

            if (Widgets.ButtonInvisible(labelRect)) enabled = !enabled;
            if (enabled != prev) AESettings.NotifyChanged(true);
            TooltipHandler.TipRegion(cell, "AE_TT_TierRuleCell".Translate());
        }
    }
}