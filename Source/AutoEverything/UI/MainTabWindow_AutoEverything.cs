using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using AutoEverything.Core;

namespace AutoEverything.UI
{
    /// <summary>
    /// 底部主按钮【自动】对应的配置窗口。
    ///
    /// 设计目标：把原本分散在"Mod 选项 + 殖民者检视 ITab 底部勾选框"的配置，
    /// 统一收拢到玩家高频入口（底部主按钮，位于"世界"右侧），
    /// 并按功能分标签页展示各自的"判定配置项"——这些配置直接参与判定规则计算。
    ///
    /// 文件结构（partial 按页拆分，主文件只保留入口/标签栏/生命周期/共享绘制工具）：
    /// - MainTabWindow_AutoEverything.Rating.cs：人员评级页
    /// - MainTabWindow_AutoEverything.Person.cs：分组标记页（角色分组 + 头像标识规则 + 高价值标记）
    /// - MainTabWindow_AutoEverything.Work.cs：工作自动页
    /// - MainTabWindow_AutoEverything.Carry.cs：自动携带页（含用药方案配置块）
    /// - MainTabWindow_AutoEverything.Equip.cs：自动装备页
    /// - MainTabWindow_AutoEverything.General.cs：通用调试页
    ///
    /// 持久化：所有字段均为 AESettings 静态字段（ModSettings），
    /// 修改后内存值立即生效；写盘与评级缓存失效统一走 AESettings.NotifyChanged / FlushSettings 管线：
    /// 连续修改（拖动滑块）期间不写盘，停止修改 ≥0.25s 后写一次，关闭窗口时强制立即落盘；
    /// 仅评级判定相关参数变化时清空评级缓存，新规则在下次评级计算时生效。
    /// 重动作（立即评级/重配工作/扫描标记/携带/装备/用药）只在控件回调里入队 UiActionQueue，
    /// 由 AutoExecutor.TryTick 在游戏逻辑路径每 tick 取出一个执行，避免 OnGUI 期间全图扫描/派发 Job。
    /// </summary>
    public partial class MainTabWindow_AutoEverything : MainTabWindow
    {
        // 当前标签页（static：关闭再打开保持上次位置）
        private static ConfigTab currentTab = ConfigTab.Rating;

        // ScrollView 滚动位置与内容高度缓存：
        // 内容高度按上一帧实际绘制高度更新，避免新增配置项时底部被裁剪
        private static Vector2 scrollPos = Vector2.zero;
        private static float cachedContentHeight = ConfigTabLayout.DefaultContentHeight;
        private static ConfigTab cachedHeightTab = ConfigTab.None;

        // 标签栏绘制顺序：高价值自动已并入分组标记页，不再单独占一个标签
        private static readonly ConfigTab[] TabOrder =
        {
            ConfigTab.Rating, ConfigTab.Person, ConfigTab.Work, ConfigTab.Carry,
            ConfigTab.Equip, ConfigTab.General
        };

        private static readonly Color ColorLabelGray = new Color(0.70f, 0.70f, 0.70f);
        internal static readonly Color ColorSectionTitle = new Color(0.88f, 0.88f, 0.92f);
        internal static readonly Color ColorSectionBg = new Color(0.18f, 0.20f, 0.22f, 0.45f);
        // 配置块卡片：边框 + 隔行底色，让相邻配置块在视觉上明确分离
        internal static readonly Color ColorSectionBorder = new Color(0.52f, 0.56f, 0.62f, 0.85f);
        private static readonly Color ColorRowAlt = new Color(1f, 1f, 1f, 0.035f);

        // 标签页状态圆点颜色
        private static readonly Color ColorTabStatusOn = new Color(0.45f, 0.85f, 0.50f);

        // 角色标题颜色：与殖民者栏分组框边框颜色保持一致，便于玩家对照
        private static readonly Color ColorRoleFront = new Color(0.85f, 0.30f, 0.25f);
        private static readonly Color ColorRoleShooter = new Color(0.90f, 0.70f, 0.20f);
        private static readonly Color ColorRoleWorker = new Color(0.35f, 0.70f, 0.40f);
        private static readonly Color ColorRoleTrade = new Color(0.65f, 0.50f, 0.85f);

        // 角色表格列宽：左侧角色名列固定，右侧五个条件列等宽（分组页与装备页共用）
        private const float RoleRowHeight = 26f;
        private const float RoleNameWidth = 76f;
        private const int RoleConditionColumns = 5;
        private const float RoleCellGap = 6f;

        public override Vector2 InitialSize
        {
            get { return new Vector2(920f, 640f); }
        }

        /// <summary>
        /// 每次打开窗口都回到顶部。
        /// scrollPos 是静态缓存（用于关闭再打开保持位置），但人员自动页内容较长，
        /// 若玩家上次滚到中下部，再次打开会看不到顶部的"殖民者栏角色分组"及前排条件，
        /// 表现为"分组选项消失"。因此打开时强制复位滚动与高度缓存。
        /// </summary>
        public override void PreOpen()
        {
            base.PreOpen();
            scrollPos = Vector2.zero;
            cachedHeightTab = ConfigTab.None;
            cachedContentHeight = ConfigTabLayout.DefaultContentHeight;
            AESettings.InvalidateCustomTierRoster();
        }

        public override void DoWindowContents(Rect inRect)
        {
            // 顶部标签栏
            const float TabHeight = 32f;
            Rect tabBarRect = new Rect(inRect.x, inRect.y, inRect.width, TabHeight);
            DrawTabBar(tabBarRect);

            // 内容区：标签栏下方
            Rect contentRect = new Rect(inRect.x, tabBarRect.yMax + 6f,
                inRect.width, inRect.height - TabHeight - 6f);

            // 主开关关闭时给出提示，但不隐藏配置（玩家仍可调整后一键开启）
            if (!AESettings.enabled)
            {
                Rect warnRect = new Rect(contentRect.x, contentRect.y, contentRect.width, 24f);
                using (new UiScope(wordWrap: false, color: new Color(1f, 0.72f, 0.55f)))
                {
                    Widgets.Label(warnRect, "AE_CFG_MasterDisabled".Translate());
                }
                contentRect.y += 28f;
                contentRect.height -= 28f;
            }

            // 标签切换时重置滚动与高度缓存（不同标签内容量差异大）
            if (ConfigTabLayout.ShouldResetScroll((int)cachedHeightTab, (int)currentTab))
            {
                cachedHeightTab = currentTab;
                scrollPos = Vector2.zero;
                // 首帧按视口高度起算，随后由实际绘制高度取代，避免沿用其他标签的旧高度
                cachedContentHeight = ConfigTabLayout.ComputeContentHeight(0f, contentRect.height);
                // 切入评级页时刷新自定义评级名册缓存（ADR 0003：不每帧全量扫描 Pawn）
                if (currentTab == ConfigTab.Rating) AESettings.InvalidateCustomTierRoster();
            }

            Rect viewRect = new Rect(0f, 0f, contentRect.width - 16f, cachedContentHeight);
            Widgets.BeginScrollView(contentRect, ref scrollPos, viewRect);

            Listing_Standard l = new Listing_Standard();
            // 强制单列：Listing 在内容超出传入矩形高度时会自动新开一列（横向排到 x 更大的位置），
            // 而滚动视图只显示第一列宽度，超出的配置项会被画到屏幕外——曾表现为
            // "人员自动页切到其他标签再切回后，前排/射手/工人/贸易选项消失"。
            // 分列还会让 CurHeight 只返回最后一列高度，使高度缓存越滚越小。
            l.maxOneColumn = true;
            l.Begin(viewRect);

            switch (currentTab)
            {
                case ConfigTab.Rating:
                    DrawRatingTab(l);
                    break;
                case ConfigTab.Person:
                    DrawPersonTab(l);
                    break;
                case ConfigTab.Work:
                    DrawWorkTab(l);
                    break;
                case ConfigTab.Carry:
                    DrawCarryTab(l);
                    break;
                case ConfigTab.Equip:
                    DrawEquipTab(l);
                    break;
                default:
                    DrawGeneralTab(l);
                    break;
            }

            l.End();
            // 单列布局下 CurHeight 即真实内容总高度，一帧即可收敛，不再震荡
            cachedContentHeight = ConfigTabLayout.ComputeContentHeight(l.CurHeight, contentRect.height);
            Widgets.EndScrollView();

            // 防抖写盘：连续拖动滑块期间不写盘，停止修改 ≥0.25s 后写一次；
            // 评级缓存按脏标在落盘时清空（仅评级判定参数变化才清）
            AESettings.FlushSettings(false);
        }

        /// <summary>
        /// 窗口关闭时强制落盘：防抖窗口内尚未写入的变更立即写一次，避免关窗丢配置。
        /// </summary>
        public override void PostClose()
        {
            AESettings.FlushSettings(true);
            base.PostClose();
        }

        // ===================== 标签栏 =====================

        private void DrawTabBar(Rect rect)
        {
            int count = TabOrder.Length;
            float gap = 4f;
            float width = (rect.width - gap * (count - 1)) / count;
            ModuleSwitchState state = BuildModuleSwitchState();

            for (int i = 0; i < count; i++)
            {
                ConfigTab tab = TabOrder[i];
                Rect btnRect = new Rect(rect.x + i * (width + gap), rect.y, width, rect.height);
                string label = GetTabLabelKey(tab).Translate();

                if (Widgets.ButtonText(btnRect, label))
                {
                    currentTab = tab;
                }
                // 选中态：半透明高亮 + 边框（按钮自身背景不透明，必须绘制在按钮之后才可见）
                if (currentTab == tab)
                {
                    Widgets.DrawHighlightSelected(btnRect);
                    Widgets.DrawBox(btnRect, 1);
                }

                // 标签启用状态圆点：文案后绘制（启用=绿色 ●，关闭=灰色 ○；主开关关闭强制灰色）
                bool active = TabStatusRules.IsTabActive((int)tab, state);
                float labelWidth = Text.CalcSize(label).x;
                Rect dotRect = new Rect(btnRect.center.x + labelWidth * 0.5f + 4f,
                    btnRect.y, 20f, btnRect.height);
                using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft,
                    color: active ? ColorTabStatusOn : ColorLabelGray))
                {
                    Widgets.Label(dotRect, active ? "●" : "○");
                }

                string tip = !state.Enabled
                    ? "AE_TT_TabStatusMasterOff".Translate()
                    : (active ? "AE_TT_TabStatusOn" : "AE_TT_TabStatusOff").Translate(label);
                TooltipHandler.TipRegion(btnRect, tip);
            }
        }

        private static ModuleSwitchState BuildModuleSwitchState()
        {
            return new ModuleSwitchState
            {
                Enabled = AESettings.enabled,
                AutoTierTag = AESettings.autoTierTag,
                GroupColonistBarByRole = AESettings.groupColonistBarByRole,
                AutoMarkPawn = AESettings.autoMarkPawn,
                AutoWorkEnabled = AESettings.autoWorkEnabled,
                AutoCarryEnabled = AESettings.autoCarryEnabled,
                AutoDrugPolicyEnabled = AESettings.autoDrugPolicyEnabled,
                AutoEquipEnabled = AESettings.autoEquipEnabled
            };
        }

        private static string GetTabLabelKey(ConfigTab tab)
        {
            switch (tab)
            {
                case ConfigTab.Rating: return "AE_CFG_Tab_Rating";
                case ConfigTab.Person: return "AE_CFG_Tab_Person";
                case ConfigTab.Work: return "AE_CFG_Tab_Work";
                case ConfigTab.Carry: return "AE_CFG_Tab_Carry";
                case ConfigTab.Equip: return "AE_CFG_Tab_Equip";
                default: return "AE_CFG_Tab_General";
            }
        }

        // ===================== 共享绘制工具 =====================

        /// <summary>
        /// 勾选框：统一关闭换行（中文超宽不撑乱布局）+ 挂 Tooltip，
        /// 值变化时走统一变更管线（本面板内所有单独勾选框均非评级判定参数，不清评级缓存）。
        /// disabledTooltip 非空时在控件上覆盖显示（用于父开关关闭的灰显从属控件）。
        /// </summary>
        private static void DrawCheckbox(Listing_Standard l, string labelKey, ref bool value,
            string tooltipKey, string disabledTooltip = null)
        {
            Rect rect = l.GetRect(24f);
            bool prev = value;
            using (new UiScope(wordWrap: false))
            {
                Widgets.CheckboxLabeled(rect, labelKey.Translate(), ref value);
                if (!string.IsNullOrEmpty(disabledTooltip))
                    TooltipHandler.TipRegion(rect, disabledTooltip);
                else if (tooltipKey != null && GUI.enabled)
                    TooltipHandler.TipRegion(rect, tooltipKey.Translate());
            }
            if (value != prev) AESettings.NotifyChanged(false);
        }

        /// <summary>
        /// 单行滑条基础行：左侧"标签: 数值"，右侧滑条（可按需预留 −/+ 按钮位置）。
        /// 标签宽度按内容自适应，但最多占 60%，保证滑条仍有可操作宽度。
        /// </summary>
        private static Rect DrawSliderRow(Listing_Standard l, string label, string tooltipKey,
            string disabledTooltip, bool reserveStepButtons, out Rect minusRect, out Rect plusRect)
        {
            const float StepButtonWidth = 22f;
            const float StepButtonGap = 2f;
            const float SliderButtonGap = 6f;

            Rect row = l.GetRect(24f);
            float labelWidth = Mathf.Min(Text.CalcSize(label).x + 6f, row.width * 0.6f);
            Rect labelRect = new Rect(row.x, row.y, labelWidth, row.height);
            DrawGrayLabel(labelRect, label);
            if (!string.IsNullOrEmpty(disabledTooltip))
                TooltipHandler.TipRegion(row, disabledTooltip);
            else if (tooltipKey != null && GUI.enabled)
                TooltipHandler.TipRegion(labelRect, tooltipKey.Translate());

            float sliderX = row.x + labelWidth + 12f;
            if (reserveStepButtons)
            {
                float buttonsWidth = StepButtonWidth * 2f + StepButtonGap;
                float buttonsX = row.xMax - buttonsWidth;
                minusRect = new Rect(buttonsX, row.y + 1f, StepButtonWidth, row.height - 2f);
                plusRect = new Rect(minusRect.xMax + StepButtonGap, row.y + 1f, StepButtonWidth, row.height - 2f);
                float sliderRight = buttonsX - SliderButtonGap;
                return new Rect(sliderX, row.y + 4f, Mathf.Max(60f, sliderRight - sliderX), row.height - 8f);
            }

            minusRect = default(Rect);
            plusRect = default(Rect);
            return new Rect(sliderX, row.y + 4f, Mathf.Max(60f, row.xMax - sliderX), row.height - 8f);
        }

        /// <summary>
        /// 整数滑块：单行"标签: 数值" + 右侧滑条 + −/+ 精调按钮（步长默认 1）。
        /// </summary>
        private static void DrawIntSlider(Listing_Standard l, string labelKey, ref int value,
            int min, int max, string tooltipKey, bool affectsTierRules = false,
            int step = 1, string disabledTooltip = null)
        {
            Rect minusRect, plusRect;
            Rect sliderRect = DrawSliderRow(l, labelKey.Translate() + ": " + value, tooltipKey,
                disabledTooltip, true, out minusRect, out plusRect);

            int prev = value;
            int newValue = Mathf.RoundToInt(Widgets.HorizontalSlider(sliderRect, value, min, max));

            using (new UiScope(enabled: newValue > min))
            {
                if (Widgets.ButtonText(minusRect, "−")) newValue = Mathf.Max(min, newValue - step);
            }
            using (new UiScope(enabled: newValue < max))
            {
                if (Widgets.ButtonText(plusRect, "+")) newValue = Mathf.Min(max, newValue + step);
            }

            value = newValue;
            if (value != prev) AESettings.NotifyChanged(affectsTierRules);
        }

        /// <summary>
        /// 秒数滑块：界面显示秒，底层存 tick（*60），便于玩家理解触发周期；
        /// −/+ 按钮步长 10 秒。
        /// </summary>
        private static void DrawSecondsSlider(Listing_Standard l, string labelKey, ref int ticks,
            int minSec, int maxSec, string tooltipKey, string disabledTooltip = null)
        {
            const int StepSeconds = 10;
            int sec = Mathf.RoundToInt(ticks / 60f);
            Rect minusRect, plusRect;
            Rect sliderRect = DrawSliderRow(l, labelKey.Translate() + ": " + sec + "s", tooltipKey,
                disabledTooltip, true, out minusRect, out plusRect);

            int newSec = Mathf.RoundToInt(Widgets.HorizontalSlider(sliderRect, sec, minSec, maxSec));

            using (new UiScope(enabled: newSec > minSec))
            {
                if (Widgets.ButtonText(minusRect, "−")) newSec = Mathf.Max(minSec, newSec - StepSeconds);
            }
            using (new UiScope(enabled: newSec < maxSec))
            {
                if (Widgets.ButtonText(plusRect, "+")) newSec = Mathf.Min(maxSec, newSec + StepSeconds);
            }

            if (newSec != sec)
            {
                ticks = newSec * 60;
                AESettings.NotifyChanged(false);
            }
        }

        /// <summary>
        /// 浮点滑块：用于连续数值配置。
        /// </summary>
        private static void DrawFloatSlider(Listing_Standard l, string labelKey, ref float value,
            float min, float max, string format, string tooltipKey)
        {
            Rect minusRect, plusRect;
            Rect sliderRect = DrawSliderRow(l, labelKey.Translate() + ": " + value.ToString(format), tooltipKey,
                null, false, out minusRect, out plusRect);
            float prev = value;
            value = Widgets.HorizontalSlider(sliderRect, value, min, max);
            if (!Mathf.Approximately(value, prev)) AESettings.NotifyChanged(false);
        }

        /// <summary>
        /// 档位选择按钮：点击弹出 FloatMenu 从 SSS 到 X 倒序选择。
        /// 选择回调在下一帧执行，由 onPick 调 AESettings.NotifyChanged 置脏，统一写盘管线负责落盘。
        /// </summary>
        private static void DrawTierSelector(Listing_Standard l, string labelKey, CombatTier current,
            string tooltipKey, Action<CombatTier> onPick)
        {
            Rect rect = l.GetRect(28f);
            if (Widgets.ButtonText(rect, labelKey.Translate() + ": " + current))
            {
                List<FloatMenuOption> options = new List<FloatMenuOption>();
                for (int t = (int)CombatTier.SSS; t >= (int)CombatTier.X; t--)
                {
                    CombatTier local = (CombatTier)t;
                    options.Add(new FloatMenuOption(
                        local + " - " + ("AE_Tier_" + local).Translate(),
                        () => onPick(local)));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
            if (tooltipKey != null) TooltipHandler.TipRegion(rect, tooltipKey.Translate());
        }

        /// <summary>
        /// 判定准则说明文字：灰色小字，按内容自动换行并预留高度（长文本不截断）。
        /// </summary>
        private static void DrawRuleText(Listing_Standard l, string text)
        {
            using (new UiScope(font: GameFont.Tiny, color: ColorLabelGray))
            {
                float height = Text.CalcHeight(text, l.ColumnWidth);
                Rect rect = l.GetRect(height);
                Widgets.Label(rect, text);
            }
            l.Gap(2f);
        }

        /// <summary>
        /// 角色条件行：一行 = 一个角色，角色名为首列，条件勾选项依次排入固定列。
        /// 与殖民者栏分组框同色的竖条用于对照。
        /// </summary>
        private static void DrawRoleRow(Listing_Standard l, Color color, string roleKey,
            bool[] values, string[] labelKeys, string[] tooltipKeys, bool alternate)
        {
            Rect row = l.GetRect(RoleRowHeight);
            if (alternate) Widgets.DrawBoxSolid(row, ColorRowAlt);

            // 角色名列
            Widgets.DrawBoxSolid(new Rect(row.x, row.y + 5f, 3f, row.height - 10f), color);
            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft, color: color))
            {
                Widgets.Label(new Rect(row.x + 8f, row.y, RoleNameWidth - 8f, row.height), roleKey.Translate());
            }

            float cellWidth = (row.width - RoleNameWidth - RoleCellGap * RoleConditionColumns)
                / RoleConditionColumns;
            for (int i = 0; i < values.Length && i < RoleConditionColumns; i++)
            {
                Rect cell = new Rect(row.x + RoleNameWidth + i * (cellWidth + RoleCellGap),
                    row.y, cellWidth, row.height);
                DrawCheckboxCell(cell, labelKeys[i], ref values[i],
                    tooltipKeys != null && i < tooltipKeys.Length ? tooltipKeys[i] : null);
            }
        }

        /// <summary>
        /// 单行多列勾选框：等宽分列形成表格，用于布尔规则并排展示。
        /// </summary>
        private static void DrawCheckboxRow(Listing_Standard l, string[] labelKeys, bool[] values,
            string[] tooltipKeys, bool affectsTierRules = false)
        {
            Rect row = l.GetRect(RoleRowHeight);
            int count = labelKeys.Length;
            const float gap = 8f;
            float width = (row.width - gap * (count - 1)) / count;

            for (int i = 0; i < count; i++)
            {
                Rect cell = new Rect(row.x + i * (width + gap), row.y, width, row.height);
                DrawCheckboxCell(cell, labelKeys[i], ref values[i],
                    tooltipKeys != null && i < tooltipKeys.Length ? tooltipKeys[i] : null, affectsTierRules);
            }
        }

        /// <summary>
        /// 单元格勾选框：复选框本体 + 可点击的标签文字（不含右侧空白）。
        /// 原生 CheckboxLabeled 只有 24x24 复选框本体可点击，中文标签较长时
        /// 玩家点在文字上会"勾选不到"；这里手动绘制，并让"复选框 + 文字"可点击，
        /// 空白区域保持不可点，避免误触发本格左侧的复选框。
        /// </summary>
        private static void DrawCheckboxCell(Rect cell, string labelKey, ref bool value, string tooltipKey,
            bool affectsTierRules = false)
        {
            bool prev = value;
            Widgets.DrawHighlightIfMouseover(cell);
            Widgets.Checkbox(new Vector2(cell.x, cell.y + Mathf.Floor((cell.height - 24f) * 0.5f)),
                ref value);

            string label = labelKey.Translate();
            // 命中区只覆盖复选框和实际文字宽度：整格右侧空白不再可点，
            // 否则玩家点在空白处会切换本格左侧的复选框，看起来像"点到了别的项"
            float textWidth = Text.CalcSize(label).x + 6f;
            Rect labelRect = new Rect(cell.x + 26f, cell.y,
                Mathf.Min(Mathf.Max(0f, cell.width - 26f), textWidth), cell.height);
            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft))
            {
                Widgets.Label(new Rect(cell.x + 26f, cell.y, Mathf.Max(0f, cell.width - 26f), cell.height), label);
            }

            if (Widgets.ButtonInvisible(labelRect))
            {
                value = !value;
            }

            if (!string.IsNullOrEmpty(tooltipKey))
            {
                TooltipHandler.TipRegion(cell, tooltipKey.Translate());
            }
            if (value != prev) AESettings.NotifyChanged(affectsTierRules);
        }

        /// <summary>
        /// 灰色单行标签：关闭换行并垂直居中，避免中文超宽换行撑乱布局。
        /// </summary>
        private static void DrawGrayLabel(Rect rect, string text)
        {
            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft, color: ColorLabelGray))
            {
                Widgets.Label(rect, text);
            }
        }
    }
}