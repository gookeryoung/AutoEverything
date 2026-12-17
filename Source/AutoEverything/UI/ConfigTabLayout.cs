namespace AutoEverything.UI
{
    /// <summary>配置窗口标签页（顺序与标签栏绘制顺序一致；None 仅用于滚动复位缓存初值）。</summary>
    internal enum ConfigTab
    {
        None = -1,
        Rating = 0,
        Person = 1,
        Work = 2,
        Carry = 3,
        Equip = 4,
        General = 5
    }

    /// <summary>标签状态圆点所需的模块开关快照（纯数据，不依赖 AESettings）。</summary>
    internal struct ModuleSwitchState
    {
        public bool Enabled;
        public bool AutoTierTag;
        public bool GroupColonistBarByRole;
        public bool AutoMarkPawn;
        public bool AutoWorkEnabled;
        public bool AutoCarryEnabled;
        public bool AutoDrugPolicyEnabled;
        public bool AutoEquipEnabled;

        public ModuleSwitchState With(
            bool? enabled = null,
            bool? autoTierTag = null,
            bool? groupColonistBarByRole = null,
            bool? autoMarkPawn = null,
            bool? autoWorkEnabled = null,
            bool? autoCarryEnabled = null,
            bool? autoDrugPolicyEnabled = null,
            bool? autoEquipEnabled = null)
        {
            return new ModuleSwitchState
            {
                Enabled = enabled ?? Enabled,
                AutoTierTag = autoTierTag ?? AutoTierTag,
                GroupColonistBarByRole = groupColonistBarByRole ?? GroupColonistBarByRole,
                AutoMarkPawn = autoMarkPawn ?? AutoMarkPawn,
                AutoWorkEnabled = autoWorkEnabled ?? AutoWorkEnabled,
                AutoCarryEnabled = autoCarryEnabled ?? AutoCarryEnabled,
                AutoDrugPolicyEnabled = autoDrugPolicyEnabled ?? AutoDrugPolicyEnabled,
                AutoEquipEnabled = autoEquipEnabled ?? AutoEquipEnabled
            };
        }
    }

    /// <summary>
    /// 标签页启用状态圆点纯逻辑：主开关关闭时全部强制灰色；
    /// 否则按各模块开关映射（分组标记 = 角色分组 || 高价值标记；自动携带 = 携带 || 用药方案）。
    /// </summary>
    internal static class TabStatusRules
    {
        public static bool IsTabActive(int tab, ModuleSwitchState state)
        {
            if (!state.Enabled) return false;
            switch ((ConfigTab)tab)
            {
                case ConfigTab.Rating:
                    return state.AutoTierTag;
                case ConfigTab.Person:
                    return state.GroupColonistBarByRole || state.AutoMarkPawn;
                case ConfigTab.Work:
                    return state.AutoWorkEnabled;
                case ConfigTab.Carry:
                    return state.AutoCarryEnabled || state.AutoDrugPolicyEnabled;
                case ConfigTab.Equip:
                    return state.AutoEquipEnabled;
                case ConfigTab.General:
                    return true;
                default:
                    return false;
            }
        }
    }

    /// <summary>
    /// 【自动】配置窗口滚动视图的纯布局计算（不依赖 UnityEngine / 游戏运行时，便于单元测试）。
    ///
    /// 背景（RimWorld 1.6 反编译确认）：Listing.GetRect 在内容高度超出 Begin 传入的矩形时
    /// 会调用 NewColumnIfNeeded 自动"新开一列"（curX 右移、curY 归零）。
    /// 而滚动视图只显示第一列宽度，第二列会被画到可见区域之外——
    /// 表现为"人员自动页切到其他标签再切回来后，前排/射手/工人/贸易选项消失"。
    /// 且分列后 CurHeight 只返回最后一列高度，高度缓存随之变小，形成"越画越少"的震荡。
    ///
    /// 因此：单列绘制必须靠 maxOneColumn 关闭自动分列，内容高度只用于滚动范围。
    /// </summary>
    public static class ConfigTabLayout
    {
        /// <summary>内容底部留白：避免最后一行紧贴滚动视图底边。</summary>
        public const float BottomPadding = 40f;

        /// <summary>高度缓存初值：打开窗口/切换标签的首帧使用，随后由实际绘制高度取代。</summary>
        public const float DefaultContentHeight = 620f;

        /// <summary>
        /// 计算滚动视图的内容高度。
        /// 取"单列累计高度 + 底部留白"，并保证不小于视口高度——
        /// 内容比视口矮时不应出现无意义的滚动条范围。
        /// </summary>
        public static float ComputeContentHeight(float singleColumnHeight, float viewportHeight)
        {
            float content = singleColumnHeight + BottomPadding;
            if (content < viewportHeight) content = viewportHeight;
            if (content < 0f) content = 0f;
            return content;
        }

        /// <summary>标签页是否发生变化：变化时必须复位滚动位置并重建高度缓存。</summary>
        public static bool ShouldResetScroll(int cachedTab, int currentTab)
        {
            return cachedTab != currentTab;
        }

        /// <summary>Section 卡片外框计算（纯逻辑，供 SectionScope 描边与单测使用；负高度安全兜底为 0）。</summary>
        internal static void ComputeSectionBorder(float leftX, float topY, float fullWidth, float currentHeight,
            out float x, out float y, out float width, out float height)
        {
            x = leftX;
            y = topY;
            width = fullWidth;
            height = currentHeight - topY;
            if (height < 0f) height = 0f;
        }

        /// <summary>Section 内容列宽（纯逻辑：整幅宽度两侧各缩进 indent；结果不小于 0）。</summary>
        internal static float ComputeSectionInnerWidth(float fullWidth, float indent)
        {
            float inner = fullWidth - indent * 2f;
            return inner < 0f ? 0f : inner;
        }
    }
}
