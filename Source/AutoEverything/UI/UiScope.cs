using System;
using UnityEngine;
using Verse;

namespace AutoEverything.UI
{
    /// <summary>
    /// GUI/文本状态作用域：构造时快照 Text.WordWrap、Text.Anchor、Text.Font、GUI.color、GUI.enabled，
    /// Dispose 时统一恢复进入前的值（修正手写恢复时把字体写死为 GameFont.Small 的问题）。
    /// 可选参数为 null 时保持当前值不变；enabled 与当前 GUI.enabled 取与，嵌套禁用不会互相解除。
    /// </summary>
    internal struct UiScope : IDisposable
    {
        private readonly bool prevWordWrap;
        private readonly TextAnchor prevAnchor;
        private readonly GameFont prevFont;
        private readonly Color prevColor;
        private readonly bool prevEnabled;

        public UiScope(bool enabled = true, bool? wordWrap = null, TextAnchor? anchor = null,
            GameFont? font = null, Color? color = null)
        {
            prevWordWrap = Text.WordWrap;
            prevAnchor = Text.Anchor;
            prevFont = Text.Font;
            prevColor = GUI.color;
            prevEnabled = GUI.enabled;

            if (wordWrap.HasValue) Text.WordWrap = wordWrap.Value;
            if (anchor.HasValue) Text.Anchor = anchor.Value;
            if (font.HasValue) Text.Font = font.Value;
            if (color.HasValue) GUI.color = color.Value;
            GUI.enabled = prevEnabled && enabled;
        }

        public void Dispose()
        {
            Text.WordWrap = prevWordWrap;
            Text.Anchor = prevAnchor;
            Text.Font = prevFont;
            GUI.color = prevColor;
            GUI.enabled = prevEnabled;
        }
    }

    /// <summary>
    /// 配置卡片作用域：构造时记录几何并缩进/收窄列宽，Dispose 时描边并恢复列宽与缩进。
    /// 替代旧的 BeginSection/EndSection 与静态几何字段，支持异常/提前 return 时安全复位，
    /// 并可携带禁用态 Tooltip（覆盖整个卡片区域，含其内已灰显的从属控件）。
    /// </summary>
    internal struct SectionScope : IDisposable
    {
        private const float SectionIndent = 10f;

        private readonly Listing_Standard l;
        private readonly float topY;
        private readonly float leftX;
        private readonly float fullWidth;
        private readonly string disabledTooltip;

        public SectionScope(Listing_Standard l, string title, string disabledTooltip = null)
        {
            this.l = l;
            this.disabledTooltip = disabledTooltip;

            l.Gap(8f);
            topY = l.CurHeight;
            // GetRect(0) 只用于读取当前左边界，不推进布局（maxOneColumn 下不会新开列）
            leftX = l.GetRect(0f).x;
            fullWidth = l.ColumnWidth;
            l.Indent(SectionIndent);
            l.ColumnWidth = ConfigTabLayout.ComputeSectionInnerWidth(fullWidth, SectionIndent);

            Rect titleRect = l.GetRect(22f);
            Widgets.DrawBoxSolid(titleRect, MainTabWindow_AutoEverything.ColorSectionBg);
            using (new UiScope(wordWrap: false, anchor: TextAnchor.MiddleLeft,
                color: MainTabWindow_AutoEverything.ColorSectionTitle))
            {
                Widgets.Label(new Rect(titleRect.x + 4f, titleRect.y, titleRect.width - 4f, titleRect.height),
                    "• " + title);
            }
            l.Gap(4f);
        }

        public void Dispose()
        {
            l.Gap(4f);
            float bx, by, bw, bh;
            ConfigTabLayout.ComputeSectionBorder(leftX, topY, fullWidth, l.CurHeight,
                out bx, out by, out bw, out bh);
            Rect border = new Rect(bx, by, bw, bh);
            using (new UiScope(color: MainTabWindow_AutoEverything.ColorSectionBorder))
            {
                Widgets.DrawBox(border, 1);
            }
            // 禁用态提示最后注册：覆盖卡片内从属控件原有 Tooltip，统一提示"先开启父开关"
            if (!string.IsNullOrEmpty(disabledTooltip))
                TooltipHandler.TipRegion(border, disabledTooltip);

            l.ColumnWidth = fullWidth;
            l.Outdent(SectionIndent);
            l.Gap(6f);
        }
    }
}