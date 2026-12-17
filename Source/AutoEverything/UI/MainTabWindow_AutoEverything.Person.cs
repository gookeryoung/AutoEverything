using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using AutoEverything.Core;
using AutoEverything.RoleEvaluation;
using AutoEverything.AutoMarkPawn;

namespace AutoEverything.UI
{
    public partial class MainTabWindow_AutoEverything
    {
        /// <summary>
        /// 殖民者栏五类角色分组配置（前排/射手/工人/贸易/其他）。
        /// 纯白名单制：只有勾选且命中的条件才计入分组，未命中者归入"其他"；
        /// 分组框支持右键拖拽换序，任一勾选项变化后立即重排殖民者栏。
        /// </summary>
        private static void DrawRoleGroupSection(Listing_Standard l)
        {
            // 分组开关不属于 RoleGroupRules，需单独记录；其余判定参数用规则快照对比
            bool beforeGroup = AESettings.groupColonistBarByRole;
            RoleGroupRules before = RoleGroupRules.FromSettings();

            using (new SectionScope(l, "AE_CFG_Section_RoleGroup".Translate()))
            {
                DrawCheckbox(l, "AE_GroupByRole", ref AESettings.groupColonistBarByRole, "AE_TT_GroupByRole");
                DrawRuleText(l, "AE_CFG_RoleGroup_ForceHint".Translate());

                // 角色条件以表格排布：左侧角色名固定列，右侧条件列等宽对齐，
                // 各角色行的复选框位置完全一致（条件数不足的行留空列，保持列对齐）
                // 前排：食尸鬼 / 格斗者特质 / 格斗专家职位
                bool[] front = { AESettings.groupFrontGhoul, AESettings.groupBrawlerTraitFront, AESettings.groupFrontMeleeSpecialist };
                DrawRoleRow(l, ColorRoleFront, "AE_RoleGroup_Front", front,
                    new[] { "AE_CFG_Front_Ghoul", "AE_CFG_Front_Brawler", "AE_CFG_Front_MeleeSpecialist" },
                    new[] { "AE_TT_Front_Ghoul", "AE_TT_Front_Brawler", "AE_TT_Front_MeleeSpecialist" }, false);
                AESettings.groupFrontGhoul = front[0];
                AESettings.groupBrawlerTraitFront = front[1];
                AESettings.groupFrontMeleeSpecialist = front[2];

                // 射手：射击专家职位 / 乱开枪特质
                bool[] shooter = { AESettings.groupShooterSpecialist, AESettings.groupTriggerHappyShooter };
                DrawRoleRow(l, ColorRoleShooter, "AE_RoleGroup_Shooter", shooter,
                    new[] { "AE_CFG_Shooter_Specialist", "AE_CFG_Shooter_TriggerHappy" },
                    new[] { "AE_TT_Shooter_Specialist", "AE_TT_Shooter_TriggerHappy" }, true);
                AESettings.groupShooterSpecialist = shooter[0];
                AESettings.groupTriggerHappyShooter = shooter[1];

                // 工人：无法施暴 / 生产专家职位 / 工作狂特质 / 神经质特质 / 生产兴趣双火
                bool[] worker = { AESettings.groupWorkerPacifist, AESettings.groupWorkerProductionSpecialist,
                    AESettings.groupIndustriousWorker, AESettings.groupNeuroticWorker,
                    AESettings.groupCraftingPassionWorker };
                DrawRoleRow(l, ColorRoleWorker, "AE_RoleGroup_Worker", worker,
                    new[] { "AE_CFG_Worker_Pacifist", "AE_CFG_Worker_ProductionSpecialist",
                        "AE_CFG_Worker_Industrious", "AE_CFG_Worker_Neurotic", "AE_CFG_Worker_CraftingMajor" },
                    new[] { "AE_TT_Worker_Pacifist", "AE_TT_Worker_ProductionSpecialist",
                        "AE_TT_Worker_Industrious", "AE_TT_Worker_Neurotic", "AE_TT_Worker_CraftingMajor" }, false);
                AESettings.groupWorkerPacifist = worker[0];
                AESettings.groupWorkerProductionSpecialist = worker[1];
                AESettings.groupIndustriousWorker = worker[2];
                AESettings.groupNeuroticWorker = worker[3];
                AESettings.groupCraftingPassionWorker = worker[4];

                // 贸易：道德家职位 / 俊俏/沉鱼落雁特质 / 社交兴趣双火
                bool[] trade = { AESettings.groupTradeMoralist, AESettings.groupBeautyTrade, AESettings.groupSocialPassionTrade };
                DrawRoleRow(l, ColorRoleTrade, "AE_RoleGroup_Trade", trade,
                    new[] { "AE_CFG_Trade_Moralist", "AE_CFG_Trade_Beauty", "AE_CFG_Trade_SocialMajor" },
                    new[] { "AE_TT_Trade_Moralist", "AE_TT_Trade_Beauty", "AE_TT_Trade_SocialMajor" }, true);
                AESettings.groupTradeMoralist = trade[0];
                AESettings.groupBeautyTrade = trade[1];
                AESettings.groupSocialPassionTrade = trade[2];

                l.Gap(2f);

                DrawRuleText(l, "AE_CFG_RoleGroupRule_Order".Translate());
                // 备用排序入口：拖拽之外用上移/下移按钮调整，小屏或拖拽不便时也能完成排序
                DrawRoleGroupOrderRows(l);
                DrawRuleText(l, "AE_CFG_RoleGroupRule_Other".Translate());
                DrawRuleText(l, "AE_CFG_RoleGroupRule_Drag".Translate());
            }

            // 开关或任一判定条件变化 → 立即重排殖民者栏
            if (beforeGroup != AESettings.groupColonistBarByRole
                || before.DiffersFrom(RoleGroupRules.FromSettings()))
            {
                AESettings.OnGroupByRoleChanged();
            }
        }

        /// <summary>
        /// 分组显示顺序列表：每行 = 色条 + 角色名 + 上移/下移按钮。
        /// 与殖民者栏右键拖拽共用同一份 roleGroupOrder，"其他"固定最后且按钮禁用。
        /// </summary>
        private static void DrawRoleGroupOrderRows(Listing_Standard l)
        {
            List<int> order = AESettings.roleGroupOrder;
            if (order == null || order.Count == 0) return;

            const float RowHeight = 24f;
            const float ButtonWidth = 50f;
            const float ButtonGap = 4f;

            Rect titleRow = l.GetRect(20f);
            DrawGrayLabel(titleRow, "AE_CFG_RoleGroupOrder_Title".Translate());
            TooltipHandler.TipRegion(titleRow, "AE_TT_RoleGroupOrder".Translate());

            for (int i = 0; i < order.Count; i++)
            {
                RoleGroup role = (RoleGroup)order[i];
                Rect row = l.GetRect(RowHeight);
                if ((i & 1) == 1) Widgets.DrawBoxSolid(row, ColorRowAlt);

                // 左侧色条与殖民者栏分组框边框同色，便于对照
                Widgets.DrawBoxSolid(new Rect(row.x, row.y + 4f, 3f, row.height - 8f), GetRoleGroupColor(role));

                float labelWidth = row.width - (ButtonWidth * 2f + ButtonGap) - 12f;
                Rect labelRect = new Rect(row.x + 8f, row.y, labelWidth, row.height);
                using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft))
                {
                    Widgets.Label(labelRect, GetRoleGroupLabelKey(role).Translate());
                }

                bool isOther = role == RoleGroup.Other;
                bool canUp = !isOther && i > 0;
                // "其他"必须固定在最后：禁止与"其他"交换
                bool canDown = !isOther && i + 1 < order.Count && order[i + 1] != (int)RoleGroup.Other;

                Rect upRect = new Rect(row.xMax - ButtonWidth * 2f - ButtonGap, row.y + 1f,
                    ButtonWidth, row.height - 2f);
                Rect downRect = new Rect(row.xMax - ButtonWidth, row.y + 1f,
                    ButtonWidth, row.height - 2f);

                using (new UiScope(enabled: canUp))
                {
                    if (Widgets.ButtonText(upRect, "AE_CFG_RoleGroupOrder_Up".Translate()))
                        AESettings.SwapRoleGroupOrder(i, i - 1);
                }
                using (new UiScope(enabled: canDown))
                {
                    if (Widgets.ButtonText(downRect, "AE_CFG_RoleGroupOrder_Down".Translate()))
                        AESettings.SwapRoleGroupOrder(i, i + 1);
                }
            }
        }

        private static Color GetRoleGroupColor(RoleGroup role)
        {
            switch (role)
            {
                case RoleGroup.Front: return ColorRoleFront;
                case RoleGroup.Shooter: return ColorRoleShooter;
                case RoleGroup.Worker: return ColorRoleWorker;
                case RoleGroup.Trade: return ColorRoleTrade;
                default: return new Color(0.60f, 0.60f, 0.60f);
            }
        }

        private static string GetRoleGroupLabelKey(RoleGroup role)
        {
            switch (role)
            {
                case RoleGroup.Front: return "AE_RoleGroup_Front";
                case RoleGroup.Shooter: return "AE_RoleGroup_Shooter";
                case RoleGroup.Worker: return "AE_RoleGroup_Worker";
                case RoleGroup.Trade: return "AE_RoleGroup_Trade";
                default: return "AE_RoleGroup_Other";
            }
        }

        /// <summary>分组标记页：角色分组块在上，头像标识规则块居中，高价值自动标记块在下。</summary>
        private static void DrawPersonTab(Listing_Standard l)
        {
            DrawRoleGroupSection(l);
            l.Gap(8f);
            DrawRoleIconRuleSection(l);
            l.Gap(8f);
            DrawHighValueMarkSection(l);
        }

        // 头像标识规则行：显示开关 + 图标 + 名称 + 白名单条件列
        private const float IconRuleRowHeight = 28f;
        private const float IconRuleIconSize = 20f;
        private const float IconRuleNameWidth = 150f;
        private const int IconRuleColumns = 5;
        private const float IconRuleCellGap = 6f;

        /// <summary>
        /// 头像标识规则：4 个图标（坚韧/远程/工人/贸易），每个图标一个显示开关 + 白名单条件列。
        /// 白名单制：勾选且命中任一条件即显示该图标；工人图标已合并原"手工"图标。
        /// </summary>
        private static void DrawRoleIconRuleSection(Listing_Standard l)
        {
            bool changed = false;
            using (new SectionScope(l, "AE_CFG_Section_RoleIconRules".Translate()))
            {
                // 坚韧：只有单一条件，不提供子选项
                changed |= DrawRoleIconRuleRow(l, RoleIconDef.RoleIconType.Tough, ColorLabelGray,
                    "AE_RoleIcon_Tough", ref AESettings.showRoleIconTough, false,
                    null, null, "AE_RoleIconCond_Tough");

                // 远程：射击专家 / 乱开枪 / 射击双火 / 射击单火
                bool[] ranged = { AESettings.iconRangedShootingSpecialist, AESettings.iconRangedTriggerHappy,
                    AESettings.iconRangedShootingMajor, AESettings.iconRangedShootingMinor };
                changed |= DrawRoleIconRuleRow(l, RoleIconDef.RoleIconType.Ranged, ColorRoleShooter,
                    "AE_RoleIcon_Ranged", ref AESettings.showRoleIconRanged, true, ranged,
                    new[] { "AE_RoleIconCond_ShootingSpecialist", "AE_RoleIconCond_TriggerHappy",
                        "AE_RoleIconCond_ShootingMajor", "AE_RoleIconCond_ShootingMinor" }, null);
                AESettings.iconRangedShootingSpecialist = ranged[0];
                AESettings.iconRangedTriggerHappy = ranged[1];
                AESettings.iconRangedShootingMajor = ranged[2];
                AESettings.iconRangedShootingMinor = ranged[3];

                // 工人：无法施暴 / 生产专家 / 工作狂 / 神经质 / 生产双火（原手工条件并入）
                bool[] worker = { AESettings.iconWorkerPacifist, AESettings.iconWorkerProductionSpecialist,
                    AESettings.iconWorkerIndustrious, AESettings.iconWorkerNeurotic, AESettings.iconWorkerCraftingMajor };
                changed |= DrawRoleIconRuleRow(l, RoleIconDef.RoleIconType.Worker, ColorRoleWorker,
                    "AE_RoleIcon_Worker", ref AESettings.showRoleIconWorker, false, worker,
                    new[] { "AE_RoleIconCond_Pacifist", "AE_RoleIconCond_ProductionSpecialist",
                        "AE_RoleIconCond_Industrious", "AE_RoleIconCond_Neurotic", "AE_RoleIconCond_CraftingMajor" }, null);
                AESettings.iconWorkerPacifist = worker[0];
                AESettings.iconWorkerProductionSpecialist = worker[1];
                AESettings.iconWorkerIndustrious = worker[2];
                AESettings.iconWorkerNeurotic = worker[3];
                AESettings.iconWorkerCraftingMajor = worker[4];

                // 贸易：道德家 / 俊俏 / 社交双火 / 社交等级 ≥ 8
                bool[] trader = { AESettings.iconTraderMoralist, AESettings.iconTraderBeauty,
                    AESettings.iconTraderSocialMajor, AESettings.iconTraderSocialLevel8 };
                changed |= DrawRoleIconRuleRow(l, RoleIconDef.RoleIconType.Trader, ColorRoleTrade,
                    "AE_RoleIcon_Trader", ref AESettings.showRoleIconTrader, true, trader,
                    new[] { "AE_RoleIconCond_Moralist", "AE_RoleIconCond_Beauty",
                        "AE_RoleIconCond_SocialMajor", "AE_RoleIconCond_SocialLevel8" }, null);
                AESettings.iconTraderMoralist = trader[0];
                AESettings.iconTraderBeauty = trader[1];
                AESettings.iconTraderSocialMajor = trader[2];
                AESettings.iconTraderSocialLevel8 = trader[3];

                // 伤痕标识：头像右下角竖条，1 条 = 1 处永久疤痕/缺失部位，超过 3 处只画 3 条
                l.Gap(2f);
                bool prevScarBars = AESettings.showScarBars;
                DrawCheckbox(l, "AE_RoleIcon_ScarBars", ref AESettings.showScarBars, "AE_TT_ScarBars");
                if (AESettings.showScarBars != prevScarBars)
                {
                    // 伤痕条数缓存与显示开关解耦，但开关切换时清一次避免旧缓存残留
                    ScarMarkDef.ClearCache();
                }

                DrawRuleText(l, "AE_CFG_RoleIconRules_Hint".Translate());
            }

            // 条件变化会改变判定掩码，缓存必须立即清空，否则最迟 2500 tick 后才生效；
            // 不属于评级判定参数，不清评级缓存
            if (changed)
            {
                AESettings.NotifyChanged(false);
                RoleIconDef.ClearIconCache();
            }
        }

        /// <summary>
        /// 单行图标规则。values 为 null 时只画一行说明文字（坚韧图标无子条件）。
        /// 返回该行是否有配置变化。
        /// </summary>
        private static bool DrawRoleIconRuleRow(Listing_Standard l, RoleIconDef.RoleIconType type, Color color,
            string nameKey, ref bool enabled, bool alternate,
            bool[] values, string[] labelKeys, string descKey)
        {
            Rect row = l.GetRect(IconRuleRowHeight);
            if (alternate) Widgets.DrawBoxSolid(row, ColorRowAlt);

            bool changed = false;
            bool prevEnabled = enabled;
            Widgets.Checkbox(new Vector2(row.x, row.y + Mathf.Floor((row.height - 24f) * 0.5f)), ref enabled);
            if (enabled != prevEnabled) changed = true;

            Rect iconRect = new Rect(row.x + 26f, row.y + (row.height - IconRuleIconSize) * 0.5f,
                IconRuleIconSize, IconRuleIconSize);
            using (new UiScope(color: RoleIconDef.IconColor))
            {
                GUI.DrawTexture(iconRect, RoleIconTextures.Get(type), ScaleMode.ScaleToFit);
            }

            Rect nameRect = new Rect(iconRect.xMax + 6f, row.y, IconRuleNameWidth - 46f, row.height);
            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft,
                color: enabled ? color : ColorLabelGray))
            {
                Widgets.Label(nameRect, nameKey.Translate());
            }

            if (values != null)
            {
                float cellWidth = (row.width - IconRuleNameWidth - IconRuleCellGap * (IconRuleColumns - 1))
                    / IconRuleColumns;
                for (int i = 0; i < values.Length && i < IconRuleColumns; i++)
                {
                    Rect cell = new Rect(row.x + IconRuleNameWidth + i * (cellWidth + IconRuleCellGap),
                        row.y, cellWidth, row.height);
                    bool prev = values[i];
                    DrawCheckboxCell(cell, labelKeys[i], ref values[i], null);
                    if (values[i] != prev) changed = true;
                }
            }
            else if (descKey != null)
            {
                using (new UiScope(wordWrap: false, font: GameFont.Tiny, color: ColorLabelGray))
                {
                    Widgets.Label(new Rect(row.x + IconRuleNameWidth, row.y,
                        Mathf.Max(0f, row.xMax - row.x - IconRuleNameWidth), row.height), descKey.Translate());
                }
            }

            // Tooltip 只挂在左侧开关区域：整行挂提示会再次暗示"整行可点"
            TooltipHandler.TipRegion(new Rect(row.x, row.y, IconRuleNameWidth, row.height),
                "AE_TT_RoleIconToggle".Translate());
            return changed;
        }

        // ===================== 高价值自动（并入分组标记页） =====================

        private static void DrawHighValueMarkSection(Listing_Standard l)
        {
            using (new SectionScope(l, "AE_CFG_Section_MarkSwitch".Translate()))
            {
                bool prevAutoMark = AESettings.autoMarkPawn;
                DrawCheckbox(l, "AE_AutoMarkPawn", ref AESettings.autoMarkPawn, "AE_TT_AutoMarkPawn");
                DrawCheckbox(l, "AE_CFG_MarkNotify", ref AESettings.markNotifyMessage, "AE_TT_MarkNotify");
                bool prevScope = AESettings.markIncludeNonPlayer;
                DrawCheckbox(l, "AE_CFG_MarkIncludeNonPlayer", ref AESettings.markIncludeNonPlayer, "AE_TT_MarkIncludeNonPlayer");
                // 勾选状态或扫描范围变化后立即重扫描（延迟到下一 tick 逻辑路径执行）：
                // 让消息列表马上反映新的扫描范围
                if (AESettings.autoMarkPawn != prevAutoMark || AESettings.markIncludeNonPlayer != prevScope)
                {
                    UiActionQueue.Enqueue(UiAutoAction.Mark);
                }
                l.Gap(2f);

                Rect btnRect = l.GetRect(28f);
                if (Widgets.ButtonText(btnRect, "AE_CFG_ScanMarkNow".Translate()))
                {
                    UiActionQueue.Enqueue(UiAutoAction.Mark);
                }
            }

            using (new SectionScope(l, "AE_CFG_Section_MarkRules".Translate()))
            {
                DrawTierSelector(l, "AE_CFG_MarkTier", AESettings.markHighValueTier,
                    "AE_TT_MarkTier", tier =>
                    {
                        AESettings.markHighValueTier = tier;
                        // 高价值档位同时影响 S 档判定展示（血清携带等），归入评级规则缓存失效
                        AESettings.NotifyChanged(true);
                    });
            }

            l.Gap(4f);
            using (new UiScope(font: GameFont.Tiny, color: ColorLabelGray))
            {
                l.Label("AE_CFG_MarkRulesHint".Translate());
            }
        }
    }
}