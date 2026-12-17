namespace AutoEverything.Core
{
    /// <summary>
    /// 设置写盘防抖判定纯逻辑（S1 设置变更写盘管线）。
    /// 只依赖基础类型，便于单元测试（H4）。
    /// </summary>
    public static class SettingsFlushRules
    {
        /// <summary>停止变更后静默时长的默认阈值（秒）。</summary>
        public const float DefaultDebounceSeconds = 0.25f;

        /// <summary>
        /// 是否需要执行落盘：
        /// - 未置脏不写（force 也不写，避免无变更时产生磁盘 IO）；
        /// - force 忽略防抖静默时长（窗口关闭时立即落盘）；
        /// - 否则需距最后一次变更的静默时长达到阈值（含恰好等于）。
        /// </summary>
        public static bool ShouldFlush(bool dirty, float nowSeconds, float lastChangeSeconds, float debounceSeconds, bool force)
        {
            if (!dirty) return false;
            if (force) return true;
            return nowSeconds - lastChangeSeconds >= debounceSeconds;
        }
    }
}