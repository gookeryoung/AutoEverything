using System;
using AutoEverything.Core;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 调度器纯逻辑测试（ADR 0002 D5）：
    /// 到期判断 / 错峰偏移 / 重阶段选择（单到期、多到期取最大、并列顺序、全不逾期）。
    /// </summary>
    public static class SchedulerRulesTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            // IsDue
            Check(SchedulerRules.IsDue(3600, 0, 3600), true, "IsDue 差值恰好等于间隔到期", ref failures, ref total);
            Check(SchedulerRules.IsDue(3599, 0, 3600), false, "IsDue 差值为间隔-1 不到期", ref failures, ref total);
            Check(SchedulerRules.IsDue(50, 100, 60), false, "IsDue tick 回退不到期", ref failures, ref total);
            Check(SchedulerRules.IsDue(100, 0, 0), false, "IsDue interval=0 不到期", ref failures, ref total);
            Check(SchedulerRules.IsDue(100, 0, -60), false, "IsDue interval<0 不到期", ref failures, ref total);

            // StaggerOffsetTicks
            Check(SchedulerRules.StaggerOffsetTicks(300, 0, 1), 150, "单阶段 index=0/count=1 取 interval/2", ref failures, ref total);
            Check(SchedulerRules.StaggerOffsetTicks(301, 0, 1), 150, "奇数 interval 单阶段向下取整", ref failures, ref total);
            Check(SchedulerRules.StaggerOffsetTicks(600, 0, 3), 150, "三阶段 index=0 偏移", ref failures, ref total);
            Check(SchedulerRules.StaggerOffsetTicks(600, 1, 3), 300, "三阶段 index=1 偏移", ref failures, ref total);
            Check(SchedulerRules.StaggerOffsetTicks(600, 2, 3), 450, "三阶段 index=2 偏移", ref failures, ref total);
            Check(SchedulerRules.StaggerOffsetTicks(6000, 0, 3), 1500, "装备默认周期 index=0 偏移", ref failures, ref total);
            Check(SchedulerRules.StaggerOffsetTicks(6000, 1, 3), 3000, "装备默认周期 index=1 偏移", ref failures, ref total);
            Check(SchedulerRules.StaggerOffsetTicks(6000, 2, 3), 4500, "装备默认周期 index=2 偏移", ref failures, ref total);

            // 单调递增且严格落在 (0, interval)
            int intervals = 0;
            int interval = 300;
            while (intervals < 2)
            {
                int prev = 0;
                for (int i = 0; i < 3; i++)
                {
                    int offset = SchedulerRules.StaggerOffsetTicks(interval, i, 3);
                    bool ok = offset > 0 && offset < interval && offset > prev;
                    Check(ok, true, $"Stagger interval={interval} index={i} 单调且落在 (0, interval)", ref failures, ref total);
                    prev = offset;
                }
                interval = 6000;
                intervals++;
            }

            Check(SchedulerRules.StaggerOffsetTicks(0, 0, 3), 0, "Stagger interval<=0 返回 0", ref failures, ref total);
            Check(SchedulerRules.StaggerOffsetTicks(300, 0, 0), 0, "Stagger count<=0 返回 0", ref failures, ref total);

            // SelectHeavyPhase
            Check(SchedulerRules.SelectHeavyPhase(0, 0, 0), -1, "Select 全 0 返回 -1", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(-5, 0, -1), -1, "Select 全不逾期返回 -1", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(10, 0, -1), 0, "Select 仅 work 逾期返回 0", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(-1, 10, -1), 1, "Select 仅 equip 逾期返回 1", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(-1, -1, 10), 2, "Select 仅 carry 逾期返回 2", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(10, 20, 5), 1, "Select 多项逾期取最大（equip）", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(10, 5, 30), 2, "Select 多项逾期取最大（carry）", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(15, 10, 5), 0, "Select 多项逾期取最大（work）", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(10, 10, 10), 0, "Select 三项并列取 work", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(0, 10, 10), 1, "Select equip/carry 并列取 equip", ref failures, ref total);
            Check(SchedulerRules.SelectHeavyPhase(10, 10, 20), 2, "Select 最大唯一时不受并列顺序影响", ref failures, ref total);

            Console.WriteLine($"[SchedulerRules] {total - failures}/{total} passed");
            return failures;
        }

        private static void Check<T>(T actual, T expected, string name, ref int failures, ref int total) where T : IEquatable<T>
        {
            total++;
            if (actual.Equals(expected)) return;
            failures++;
            Console.WriteLine($"  [FAIL] SchedulerRules/{name}: expected={expected}, actual={actual}");
        }
    }
}