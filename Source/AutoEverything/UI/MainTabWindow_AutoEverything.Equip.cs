using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using AutoEverything.Core;
using AutoEverything.AutoEquip;

namespace AutoEverything.UI
{
    public partial class MainTabWindow_AutoEverything
    {
        // ===================== 自动装备 =====================

        // 角色名与角色分组页共用翻译键，保证两处显示一致
        private static readonly string[] EquipRoleKeys =
        {
            "AE_RoleGroup_Front", "AE_RoleGroup_Shooter", "AE_RoleGroup_Worker",
            "AE_RoleGroup_Trade", "AE_RoleGroup_Other"
        };

        private static readonly Color[] EquipRoleColors =
        {
            ColorRoleFront, ColorRoleShooter, ColorRoleWorker, ColorRoleTrade, ColorLabelGray
        };

        /// <summary>
        /// 自动装备页：角色白名单表单 + 武器优先级 + 着装范围说明。
        /// 白名单是唯一入口，未勾选的类别不会被自动装备。
        /// 依赖灰显：
        /// - autoEquipEnabled 关闭 → 除本开关与"立即装备"外全部灰显；
        /// - autoEquipArmor 关闭 → 战斗/工作双档案、裸体主义者例外、评分预设、护甲最低耐久、护甲最远距离灰显。
        /// </summary>
        private static void DrawEquipTab(Listing_Standard l)
        {
            bool prevEnabled = AESettings.autoEquipEnabled;
            DrawCheckbox(l, "AE_CFG_EquipEnable", ref AESettings.autoEquipEnabled, "AE_TT_AutoEquip");
            if (!prevEnabled && AESettings.autoEquipEnabled)
            {
                // 勾选后延迟到下一 tick 逻辑路径执行一轮装备
                UiActionQueue.Enqueue(UiAutoAction.Equip);
            }
            bool equipOn = AESettings.autoEquipEnabled;
            string equipTip = equipOn
                ? null
                : "AE_TT_RequiresParentOn".Translate("AE_CFG_EquipEnable".Translate());

            using (new UiScope(enabled: equipOn))
            {
                DrawCheckbox(l, "AE_CFG_EquipAllowLodgers", ref AESettings.equipAllowQuestLodgers,
                    "AE_TT_EquipAllowLodgers", equipTip);
                DrawSecondsSlider(l, "AE_CFG_EquipInterval", ref AESettings.equipIntervalTicks, 30, 300,
                    "AE_TT_EquipInterval", equipTip);
            }
            l.Gap(2f);

            // 立即装备 / 恢复默认：并排放置；"立即装备"不受父开关限制，始终可点
            Rect btnRow = l.GetRect(28f);
            float halfWidth = (btnRow.width - 8f) * 0.5f;
            Rect applyRect = new Rect(btnRow.x, btnRow.y, halfWidth, btnRow.height);
            Rect resetRect = new Rect(btnRow.x + halfWidth + 8f, btnRow.y, halfWidth, btnRow.height);
            if (Widgets.ButtonText(applyRect, "AE_CFG_ApplyEquipNow".Translate()))
            {
                UiActionQueue.Enqueue(UiAutoAction.Equip);
            }
            using (new UiScope(enabled: equipOn))
            {
                if (Widgets.ButtonText(resetRect, "AE_CFG_ResetEquipRules".Translate()))
                {
                    AESettings.ResetEquipRulesToDefault();
                    AESettings.NotifyChanged(false);
                }
            }
            if (!string.IsNullOrEmpty(equipTip))
            {
                TooltipHandler.TipRegion(applyRect, equipTip);
                TooltipHandler.TipRegion(resetRect, equipTip);
            }
            else
            {
                TooltipHandler.TipRegion(resetRect, "AE_TT_ResetEquipRules".Translate());
            }

            using (new UiScope(enabled: equipOn))
            using (new SectionScope(l, "AE_CFG_Section_EquipRoles".Translate(), equipTip))
            {
                DrawEquipRoleHeader(l);
                for (int role = 0; role < EquipRules.RoleCount; role++)
                {
                    EquipRoleRule rule = AESettings.GetEquipRoleRule(role);
                    bool changed = DrawEquipRoleRow(l, role, ref rule);
                    if (changed)
                    {
                        AESettings.SetEquipRoleRule(role, rule);
                        AESettings.NotifyChanged(false);
                    }
                }
                DrawRuleText(l, "AE_CFG_EquipRoleHint".Translate());
            }

            using (new UiScope(enabled: equipOn))
            using (new SectionScope(l, "AE_CFG_Section_EquipPriority".Translate(), equipTip))
            {
                DrawEquipQualitySelector(l);
                DrawIntSlider(l, "AE_CFG_EquipMinImprovement", ref AESettings.equipMinImprovementPct,
                    0, 50, "AE_TT_EquipMinImprovement");
                DrawIntSlider(l, "AE_CFG_EquipMaxThrownKinds", ref AESettings.equipMaxThrownKinds,
                    0, 4, "AE_TT_EquipMaxThrownKinds");
                DrawRuleText(l, "AE_CFG_EquipPriorityHint".Translate());
            }

            using (new UiScope(enabled: equipOn))
            using (new SectionScope(l, "AE_CFG_Section_EquipApparel".Translate(), equipTip))
            {
                DrawCheckbox(l, "AE_CFG_EquipArmor", ref AESettings.autoEquipArmor, "AE_TT_EquipArmor");
                bool armorOn = AESettings.autoEquipArmor;
                string armorTip = equipOn && !armorOn
                    ? "AE_TT_RequiresParentOn".Translate("AE_CFG_EquipArmor".Translate())
                    : null;

                using (new UiScope(enabled: armorOn))
                {
                    DrawCheckbox(l, "AE_CFG_EquipCombatProfile", ref AESettings.equipCombatProfileEnabled,
                        "AE_TT_EquipCombatProfile", armorTip);
                    DrawCheckbox(l, "AE_CFG_EquipNudistException", ref AESettings.equipArmorNudistException,
                        "AE_TT_EquipNudistException", armorTip);
                    DrawEquipArmorPresetSelector(l, armorTip);
                    DrawIntSlider(l, "AE_CFG_EquipArmorDurability", ref AESettings.equipMinApparelDurabilityPct,
                        0, 90, "AE_TT_EquipArmorDurability", false, 1, armorTip);
                    DrawIntSlider(l, "AE_CFG_EquipArmorDistance", ref AESettings.equipArmorMaxDistance,
                        5, 80, "AE_TT_EquipArmorDistance", false, 1, armorTip);
                }
                DrawRuleText(l, "AE_CFG_EquipApparelHint".Translate());
                DrawRuleText(l, "AE_CFG_EquipSidearmHint".Translate());
            }
        }

        private static void DrawEquipArmorPresetSelector(Listing_Standard l, string disabledTooltip = null)
        {
            Rect rect = l.GetRect(28f);
            string label = "AE_CFG_EquipArmorPreset".Translate() + ": "
                + ("AE_EquipPreset_" + AESettings.equipArmorPreset).Translate();
            if (Widgets.ButtonText(rect, label))
            {
                List<FloatMenuOption> options = new List<FloatMenuOption>();
                for (int p = (int)ApparelPreset.Balanced; p <= (int)ApparelPreset.Light; p++)
                {
                    ApparelPreset local = (ApparelPreset)p;
                    options.Add(new FloatMenuOption(("AE_EquipPreset_" + local).Translate(),
                        () =>
                        {
                            AESettings.equipArmorPreset = local;
                            AESettings.NotifyChanged(false);
                        }));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
            if (!string.IsNullOrEmpty(disabledTooltip))
                TooltipHandler.TipRegion(rect, disabledTooltip);
            else if (GUI.enabled)
                TooltipHandler.TipRegion(rect, "AE_TT_EquipArmorPreset".Translate());
        }

        private static void DrawEquipRoleHeader(Listing_Standard l)
        {
            Rect row = l.GetRect(20f);
            float cellWidth = (row.width - RoleNameWidth - RoleCellGap * 4f) / 4f;
            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleCenter,
                font: GameFont.Tiny, color: ColorLabelGray))
            {
                string[] headers =
                {
                    "AE_CFG_EquipMelee", "AE_CFG_EquipRanged", "AE_CFG_EquipThrown", "AE_CFG_EquipSidearms"
                };
                for (int i = 0; i < headers.Length; i++)
                {
                    Rect cell = new Rect(row.x + RoleNameWidth + i * (cellWidth + RoleCellGap),
                        row.y, cellWidth, row.height);
                    Widgets.Label(cell, headers[i].Translate());
                }
            }
        }

        private static bool DrawEquipRoleRow(Listing_Standard l, int role, ref EquipRoleRule rule)
        {
            Rect row = l.GetRect(RoleRowHeight);
            if ((role & 1) == 1) Widgets.DrawBoxSolid(row, ColorRowAlt);

            Widgets.DrawBoxSolid(new Rect(row.x, row.y + 5f, 3f, row.height - 10f), EquipRoleColors[role]);
            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft))
            {
                Widgets.Label(new Rect(row.x + 8f, row.y, RoleNameWidth - 8f, row.height),
                    EquipRoleKeys[role].Translate());
            }

            float cellWidth = (row.width - RoleNameWidth - RoleCellGap * 4f) / 4f;
            bool changed = false;

            Rect meleeCell = new Rect(row.x + RoleNameWidth, row.y, cellWidth, RoleRowHeight);
            bool melee = rule.Melee;
            Widgets.Checkbox(new Vector2(meleeCell.center.x - 12f, meleeCell.y + 1f), ref melee, 24f);
            if (GUI.enabled) TooltipHandler.TipRegion(meleeCell, "AE_TT_EquipMelee".Translate());
            if (melee != rule.Melee) { rule.Melee = melee; changed = true; }

            Rect rangedCell = new Rect(meleeCell.x + cellWidth + RoleCellGap, row.y, cellWidth, RoleRowHeight);
            bool ranged = rule.Ranged;
            Widgets.Checkbox(new Vector2(rangedCell.center.x - 12f, rangedCell.y + 1f), ref ranged, 24f);
            if (GUI.enabled) TooltipHandler.TipRegion(rangedCell, "AE_TT_EquipRanged".Translate());
            if (ranged != rule.Ranged) { rule.Ranged = ranged; changed = true; }

            Rect thrownCell = new Rect(rangedCell.x + cellWidth + RoleCellGap, row.y, cellWidth, RoleRowHeight);
            bool thrown = rule.Thrown;
            Widgets.Checkbox(new Vector2(thrownCell.center.x - 12f, thrownCell.y + 1f), ref thrown, 24f);
            if (GUI.enabled) TooltipHandler.TipRegion(thrownCell, "AE_TT_EquipThrown".Translate());
            if (thrown != rule.Thrown) { rule.Thrown = thrown; changed = true; }

            // 副武器数量：− / 数值 / + 步进控件（0..MaxSidearms），替代原点击循环按钮，
            // 玩家可明确看到上下限与当前值，到达边界时对应按钮灰显
            Rect sidearmCell = new Rect(thrownCell.x + cellWidth + RoleCellGap, row.y + 1f,
                cellWidth, RoleRowHeight - 2f);
            const float stepWidth = 24f;
            const float valueWidth = 36f;
            const float stepGap = 4f;
            float totalWidth = stepWidth * 2f + valueWidth + stepGap * 2f;
            float groupX = sidearmCell.center.x - totalWidth * 0.5f;
            Rect minusRect = new Rect(groupX, sidearmCell.y, stepWidth, sidearmCell.height);
            Rect valueRect = new Rect(minusRect.xMax + stepGap, sidearmCell.y, valueWidth, sidearmCell.height);
            Rect plusRect = new Rect(valueRect.xMax + stepGap, sidearmCell.y, stepWidth, sidearmCell.height);

            using (new UiScope(enabled: rule.Sidearms > 0))
            {
                if (Widgets.ButtonText(minusRect, "−"))
                {
                    rule.Sidearms = Mathf.Max(0, rule.Sidearms - 1);
                    changed = true;
                }
            }
            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleCenter))
            {
                Widgets.Label(valueRect, rule.Sidearms.ToString());
            }
            using (new UiScope(enabled: rule.Sidearms < EquipRules.MaxSidearms))
            {
                if (Widgets.ButtonText(plusRect, "+"))
                {
                    rule.Sidearms = Mathf.Min(EquipRules.MaxSidearms, rule.Sidearms + 1);
                    changed = true;
                }
            }
            if (GUI.enabled) TooltipHandler.TipRegion(sidearmCell, "AE_TT_EquipSidearms".Translate());

            return changed;
        }

        private static void DrawEquipQualitySelector(Listing_Standard l)
        {
            Rect rect = l.GetRect(28f);
            string label = "AE_CFG_EquipMinQuality".Translate() + ": "
                + ("AE_Quality_" + AESettings.equipMinQuality).Translate();
            if (Widgets.ButtonText(rect, label))
            {
                List<FloatMenuOption> options = new List<FloatMenuOption>();
                for (int q = (int)QualityCategory.Awful; q <= (int)QualityCategory.Legendary; q++)
                {
                    QualityCategory local = (QualityCategory)q;
                    options.Add(new FloatMenuOption(("AE_Quality_" + local).Translate(),
                        () =>
                        {
                            AESettings.equipMinQuality = local;
                            AESettings.NotifyChanged(false);
                        }));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
            if (GUI.enabled) TooltipHandler.TipRegion(rect, "AE_TT_EquipMinQuality".Translate());
        }
    }
}