using UnityEngine;
using Verse;
using AutoEverything.Core;

namespace AutoEverything.UI
{
    public partial class MainTabWindow_AutoEverything
    {
        // ===================== 工作自动 =====================

        private static void DrawWorkTab(Listing_Standard l)
        {
            // 角色分组配置已统一收拢到分组标记页，此处只提示入口，避免同一份配置重复出现
            DrawRuleText(l, "AE_CFG_RoleGroup_MovedHint".Translate());

            using (new SectionScope(l, "AE_CFG_Section_WorkSwitch".Translate()))
            {
                DrawCheckbox(l, "AE_AutoWorkConfig", ref AESettings.autoWorkEnabled, "AE_TT_AutoWorkConfig");
                l.Gap(2f);
                Rect btnRect = l.GetRect(28f);
                if (Widgets.ButtonText(btnRect, "AE_CFG_ApplyWorkNow".Translate()))
                {
                    UiActionQueue.Enqueue(UiAutoAction.Work);
                }
            }

            using (new SectionScope(l, "AE_CFG_Section_WorkRules".Translate()))
            {
                DrawIntSlider(l, "AE_CFG_MaxCoreWorkCount", ref AESettings.maxCoreWorkCount, 1, 6, "AE_TT_MaxCoreWorkCount");
                DrawIntSlider(l, "AE_CFG_SkillFloorHighLevel", ref AESettings.skillFloorHighLevel, 0, 20, "AE_TT_SkillFloor");
                DrawIntSlider(l, "AE_CFG_SkillFloorMidLevel", ref AESettings.skillFloorMidLevel, 0, 20, "AE_TT_SkillFloor");
                DrawCheckbox(l, "AE_CFG_ResearchDowngrade", ref AESettings.researchServiceDowngrade, "AE_TT_ResearchDowngrade");
                DrawSecondsSlider(l, "AE_CFG_WorkInterval", ref AESettings.workIntervalTicks, 30, 300, "AE_TT_WorkInterval");
                DrawCheckbox(l, "AE_CFG_SkipInCombat", ref AESettings.skipAutoInCombat, "AE_TT_SkipInCombat");
            }

            l.Gap(4f);
            using (new UiScope(font: GameFont.Tiny, color: ColorLabelGray))
            {
                l.Label("AE_CFG_WorkRulesHint".Translate());
            }
        }
    }
}