namespace AutoEverything.Core
{
    /// <summary>
    /// 会话切换判定纯逻辑（不引用 Verse/RimWorld 类型，便于单元测试）。
    ///
    /// 主判据是 <see cref="RuntimeState"/> 中的 Current.Game 引用比较；
    /// 本函数只兜底"同一 Game 引用内 tick 回退"（调试时间跳变等）的情况。
    /// </summary>
    internal static class RuntimeStateCore
    {
        /// <summary>
        /// 已观测 tick 为有效值且当前 tick 更小，视为会话重来。
        /// 首次观测（lastObservedTick &lt; 0）或非法负值不算回退，避免开局误触发。
        /// </summary>
        public static bool IsTickRewound(int lastObservedTick, int currentTick)
        {
            return lastObservedTick >= 0 && currentTick >= 0 && currentTick < lastObservedTick;
        }
    }
}