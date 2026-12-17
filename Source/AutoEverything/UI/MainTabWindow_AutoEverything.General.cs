using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using AutoEverything.Core;

namespace AutoEverything.UI
{
    public partial class MainTabWindow_AutoEverything
    {
        // ===================== 通用与调试 =====================

        private static void DrawGeneralTab(Listing_Standard l)
        {
            using (new SectionScope(l, "AE_CFG_Section_General".Translate()))
            {
                DrawCheckbox(l, "AE_Enabled", ref AESettings.enabled, "AE_TT_Enabled");
                DrawCheckbox(l, "AE_DebugLogging", ref AESettings.debugLogging, "AE_DebugLogging_Desc");
            }

            using (new SectionScope(l, "AE_CFG_Section_ColonistBar".Translate()))
            {
                // 默认排序方式：按钮点开 FloatMenu 选择
                Rect sortRect = l.GetRect(28f);
                if (Widgets.ButtonText(sortRect,
                        "AE_DefaultSortMode".Translate() + ": " + ("AE_SortMode_" + AESettings.defaultSortMode).Translate()))
                {
                    List<FloatMenuOption> options = new List<FloatMenuOption>();
                    foreach (ColonistBarSortMode mode in Enum.GetValues(typeof(ColonistBarSortMode)))
                    {
                        // 已废弃模式仅用于旧存档兼容，不进入 UI
                        if (mode == ColonistBarSortMode.ByCombatValue) continue;
                        ColonistBarSortMode local = mode;
                        options.Add(new FloatMenuOption(("AE_SortMode_" + local).Translate(), () =>
                        {
                            AESettings.defaultSortMode = local;
                            AESettings.NotifyChanged(false);
                        }));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
                TooltipHandler.TipRegion(sortRect, "AE_TT_DefaultSortMode".Translate());
            }

            l.Gap(6f);
            using (new UiScope(font: GameFont.Tiny, color: ColorLabelGray))
            {
                l.Label("AE_CFG_GeneralHint".Translate());
            }
        }
    }
}