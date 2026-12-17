namespace AutoEverything.Core
{
    /// <summary>
    /// 调度器到期判定、首次错峰偏移与重阶段选择纯逻辑（ADR 0002 D5）。
    /// 只依赖基础类型，便于单元测试（H4）。
    /// </summary>
    public static class SchedulerRules
    {
        /// <summary>阶段是否到期：interval &lt;= 0 视为配置无效不到期；tick 回退（差值为负）不到期。</summary>
        public static bool IsDue(int tick, int lastTick, int interval)
        {
            return interval > 0 && tick - lastTick >= interval;
        }

        /// <summary>
        /// 首次初始化错位偏移：i=0..count-1，返回值落在 (0, interval) 且单调递增。
        /// 前提：interval &gt; 1 且 count &gt; 0（生产侧调用周期下限 300，满足前提）；
        /// 非法入参返回 0（不偏移）。
        /// </summary>
        public static int StaggerOffsetTicks(int interval, int index, int count)
        {
            if (interval <= 0 || count <= 0) return 0;
            if (index < 0) index = 0;
            if (index >= count) index = count - 1;
            return (int)((long)interval * (index + 1) / (count + 1));
        }

        /// <summary>
        /// 选择一个到期重阶段：返回 0=work、1=equip、2=carry、-1=无到期重阶段。
        /// 逾期 tick 最大者优先（传参须为正数才视为到期），并列固定顺序 work &gt; equip &gt; carry。
        /// </summary>
        public static int SelectHeavyPhase(int workOverdue, int equipOverdue, int carryOverdue)
        {
            if (workOverdue <= 0 && equipOverdue <= 0 && carryOverdue <= 0) return -1;
            if (workOverdue > 0 && workOverdue >= equipOverdue && workOverdue >= carryOverdue) return 0;
            if (equipOverdue > 0 && equipOverdue >= carryOverdue) return 1;
            return carryOverdue > 0 ? 2 : -1;
        }
    }
}