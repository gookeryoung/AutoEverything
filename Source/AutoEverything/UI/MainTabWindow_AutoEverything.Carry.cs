using System.Collections.Generic;
using UnityEngine;
using Verse;
using AutoEverything.Core;

namespace AutoEverything.UI
{
    public partial class MainTabWindow_AutoEverything
    {
        // 携带物品网格绘制缓冲（每帧重建，避免反复分配）
        private static readonly List<CarryItemDef> carryItemBuffer = new List<CarryItemDef>();

        // 单项携带数量上限（背包容量有限，超过意义不大）
        private const int CarryItemMaxCount = 10;

        // ===================== 自动携带 =====================

        private static void DrawCarryTab(Listing_Standard l)
        {
            // 启用开关置顶：整页配置都以该开关为前提，不放进卡片区，打开页面即可看到；
            // 未勾选时页面内从属控件灰显（仍显示已保存值），并提示需先开启本开关
            DrawCheckbox(l, "AE_CFG_CarryEnable", ref AESettings.autoCarryEnabled, "AE_TT_AutoCarry");
            bool carryOn = AESettings.autoCarryEnabled;
            string carryTip = carryOn
                ? null
                : "AE_TT_RequiresParentOn".Translate("AE_CFG_CarryEnable".Translate());

            // 周期与全局操作紧跟开关，保持顶部区域紧凑
            using (new UiScope(enabled: carryOn))
            {
                DrawSecondsSlider(l, "AE_CFG_CarryInterval", ref AESettings.carryIntervalTicks, 30, 300,
                    "AE_TT_CarryInterval", carryTip);
                l.Gap(2f);

                // 立即执行 / 恢复默认：并排放置，节省垂直空间
                Rect btnRow = l.GetRect(28f);
                float halfWidth = (btnRow.width - 8f) * 0.5f;
                Rect applyRect = new Rect(btnRow.x, btnRow.y, halfWidth, btnRow.height);
                Rect resetRect = new Rect(btnRow.x + halfWidth + 8f, btnRow.y, halfWidth, btnRow.height);
                if (Widgets.ButtonText(applyRect, "AE_CFG_ApplyCarryNow".Translate()))
                {
                    UiActionQueue.Enqueue(UiAutoAction.Carry);
                }
                if (Widgets.ButtonText(resetRect, "AE_CFG_ResetCarryItems".Translate()))
                {
                    AESettings.ResetCarryItemsToDefault();
                    AESettings.NotifyChanged(false);
                }
                if (!string.IsNullOrEmpty(carryTip))
                {
                    TooltipHandler.TipRegion(applyRect, carryTip);
                    TooltipHandler.TipRegion(resetRect, carryTip);
                }
                else
                {
                    TooltipHandler.TipRegion(resetRect, "AE_TT_ResetCarryItems".Translate());
                }
            }

            // ── 食物 ──
            using (new UiScope(enabled: carryOn))
            using (new SectionScope(l, "AE_CFG_Section_CarryFood".Translate(), carryTip))
            {
                DrawIntSlider(l, "AE_CFG_CarryFoodCount", ref AESettings.carryFoodCount, 0, 20, "AE_TT_CarryFoodCount");
            }

            // ── 成瘾品 ──
            // 本块同时包含"用药方案"（只依赖 autoDrugPolicyEnabled，不受携带开关影响），
            // 所以卡片本身不整体灰显/不挂禁用提示，只把携带物品网格包进 carryOn 作用域
            using (new SectionScope(l, "AE_CFG_Section_CarryDrugs".Translate()))
            {
                using (new UiScope(enabled: carryOn))
                {
                    DrawCarryItemGrid(l, CarryItemKind.Drug, carryTip);
                    DrawRuleText(l, "AE_CFG_CarryDrugHint".Translate());
                }

                // 用药方案作用于成瘾品的实际服用/携带，归入本块；分隔线避免被误认为又一项药品
                l.Gap(4f);
                Rect divider = l.GetRect(1f);
                Widgets.DrawLineHorizontal(divider.x, divider.y, divider.width);
                l.Gap(4f);

                DrawCheckbox(l, "AE_AutoDrugPolicy", ref AESettings.autoDrugPolicyEnabled, "AE_TT_AutoDrugPolicy");
                bool drugOn = AESettings.autoDrugPolicyEnabled;
                string drugTip = drugOn
                    ? null
                    : "AE_TT_RequiresParentOn".Translate("AE_AutoDrugPolicy".Translate());
                l.Gap(2f);
                Rect drugBtnRect = l.GetRect(28f);
                using (new UiScope(enabled: drugOn))
                {
                    if (Widgets.ButtonText(drugBtnRect, "AE_CFG_ApplyDrugNow".Translate()))
                    {
                        UiActionQueue.Enqueue(UiAutoAction.DrugPolicy);
                    }
                    if (!string.IsNullOrEmpty(drugTip))
                    {
                        TooltipHandler.TipRegion(drugBtnRect, drugTip);
                    }
                }
            }

            // ── 强化血清 ──
            using (new UiScope(enabled: carryOn))
            using (new SectionScope(l, "AE_CFG_Section_CarrySerums".Translate(), carryTip))
            {
                DrawCheckbox(l, "AE_CFG_CarrySerumHighValueOnly", ref AESettings.carrySerumHighValueOnly,
                    "AE_TT_CarrySerumHighValueOnly");
                DrawCarryItemGrid(l, CarryItemKind.Serum);
            }
        }

        /// <summary>
        /// 逐项携带数量：两列网格，每项"物品名 xN + 滑条"。
        /// 缺失 Def 的物品（缺 DLC/被 MOD 移除）不显示，避免出现空白行。
        /// </summary>
        private static void DrawCarryItemGrid(Listing_Standard l, CarryItemKind kind,
            string disabledTooltip = null)
        {
            carryItemBuffer.Clear();
            CarryItemDef[] items = CarryItemCatalog.Items;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].Kind != kind) continue;
                if (DefDatabase<ThingDef>.GetNamedSilentFail(items[i].DefName) == null) continue;
                carryItemBuffer.Add(items[i]);
            }

            const float rowHeight = 26f;
            const float gap = 8f;
            for (int i = 0; i < carryItemBuffer.Count; i += 2)
            {
                Rect row = l.GetRect(rowHeight);
                float cellWidth = (row.width - gap) * 0.5f;
                DrawCarryItemCell(new Rect(row.x, row.y, cellWidth, rowHeight), carryItemBuffer[i],
                    disabledTooltip);
                if (i + 1 < carryItemBuffer.Count)
                {
                    DrawCarryItemCell(new Rect(row.x + cellWidth + gap, row.y, cellWidth, rowHeight),
                        carryItemBuffer[i + 1], disabledTooltip);
                }
            }
            l.Gap(4f);
        }

        private static void DrawCarryItemCell(Rect rect, CarryItemDef item, string disabledTooltip = null)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(item.DefName);
            if (def == null) return;

            int count = AESettings.GetCarryItemCount(item.DefName);

            // 标签："物品名 xN"，关闭换行避免中文撑乱两列布局
            Rect labelRect = new Rect(rect.x, rect.y, Mathf.Max(0f, rect.width - 96f), rect.height);
            DrawGrayLabel(labelRect, def.LabelCap + " x" + count);

            Rect sliderRect = new Rect(rect.xMax - 92f, rect.y + 3f, 92f, rect.height - 6f);
            using (new UiScope(enabled: string.IsNullOrEmpty(disabledTooltip)))
            {
                int newCount = Mathf.RoundToInt(Widgets.HorizontalSlider(sliderRect, count, 0, CarryItemMaxCount));
                if (newCount != count)
                {
                    AESettings.SetCarryItemCount(item.DefName, newCount);
                    AESettings.NotifyChanged(false);
                }
            }
            if (!string.IsNullOrEmpty(disabledTooltip))
            {
                TooltipHandler.TipRegion(rect, disabledTooltip);
            }
            else if (GUI.enabled)
            {
                TooltipHandler.TipRegion(labelRect, "AE_TT_CarryItemCount".Translate());
            }
        }
    }
}