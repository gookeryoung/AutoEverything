using System;
using AutoEverything.RoleEvaluation;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 温度情境滞回状态机测试（纯逻辑）：
    /// 验证“不含衣物的固有舒适区间”判据阈值与进入/退出对称滞回行为。
    /// </summary>
    public static class GearContextCoreTests
    {
        private const float Min = 16f;
        private const float Max = 26f;

        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            failures += RunDesiredContextTests(ref total);
            failures += RunSustainTests(ref total);
            failures += RunExitHysteresisTests(ref total);
            failures += RunTransitionTests(ref total);
            failures += RunIdReuseTests(ref total);

            Console.WriteLine($"[GearContextCore] {total - failures}/{total} passed");
            return failures;
        }

        private static int RunDesiredContextTests(ref int total)
        {
            int failures = 0;
            CheckContext(GearContextCore.DesiredTemperatureContext(20f, Min, Max), GearContext.Normal,
                "舒适区间内 → 无温度情境", ref failures, ref total);
            CheckContext(GearContextCore.DesiredTemperatureContext(11f, Min, Max), GearContext.Normal,
                "恰好等于下限-5 不触发寒冷", ref failures, ref total);
            CheckContext(GearContextCore.DesiredTemperatureContext(10.9f, Min, Max), GearContext.Cold,
                "低于下限-5 → 寒冷", ref failures, ref total);
            CheckContext(GearContextCore.DesiredTemperatureContext(31f, Min, Max), GearContext.Normal,
                "恰好等于上限+5 不触发炎热", ref failures, ref total);
            CheckContext(GearContextCore.DesiredTemperatureContext(31.1f, Min, Max), GearContext.Hot,
                "高于上限+5 → 炎热", ref failures, ref total);
            return failures;
        }

        private static int RunSustainTests(ref int total)
        {
            int failures = 0;
            // 初始状态：仅记录待定目标，不立即生效
            TemperatureContextState state = GearContextCore.Advance(default(TemperatureContextState),
                GearContext.Cold, 100);
            CheckContext(state.Active, GearContext.Normal, "首次进入寒冷不立即生效", ref failures, ref total);
            CheckInt(state.PendingSinceTick, 100, "首次进入从当前 tick 起算", ref failures, ref total);

            state = GearContextCore.Advance(state, GearContext.Cold, 100 + GearContextCore.TempSustainTicks - 1);
            CheckContext(state.Active, GearContext.Normal, "未满 2500 tick 仍不生效", ref failures, ref total);

            state = GearContextCore.Advance(state, GearContext.Cold, 100 + GearContextCore.TempSustainTicks);
            CheckContext(state.Active, GearContext.Cold, "连续满 2500 tick 进入寒冷", ref failures, ref total);

            // 中途回暖会重置计时
            TemperatureContextState broken = GearContextCore.Advance(default(TemperatureContextState),
                GearContext.Cold, 0);
            broken = GearContextCore.Advance(broken, GearContext.Cold, 1000);
            broken = GearContextCore.Advance(broken, GearContext.Normal, 2000);
            broken = GearContextCore.Advance(broken, GearContext.Cold, 2100);
            broken = GearContextCore.Advance(broken, GearContext.Cold, 2100 + GearContextCore.TempSustainTicks - 1);
            CheckContext(broken.Active, GearContext.Normal, "中途回暖后重新计时", ref failures, ref total);
            broken = GearContextCore.Advance(broken, GearContext.Cold, 2100 + GearContextCore.TempSustainTicks);
            CheckContext(broken.Active, GearContext.Cold, "重新计时满 2500 tick 才进入寒冷", ref failures, ref total);
            return failures;
        }

        private static int RunExitHysteresisTests(ref int total)
        {
            int failures = 0;
            TemperatureContextState cold = EnterState(GearContext.Cold, 0);

            // 回暖不足 2500 tick：保持寒冷
            cold = GearContextCore.Advance(cold, GearContext.Normal, 3000);
            cold = GearContextCore.Advance(cold, GearContext.Normal, 3000 + GearContextCore.TempSustainTicks - 1);
            CheckContext(cold.Active, GearContext.Cold, "回暖未满 2500 tick 仍保持寒冷", ref failures, ref total);

            // 短暂再次变冷会重置退出计时
            cold = GearContextCore.Advance(cold, GearContext.Cold, 6000);
            cold = GearContextCore.Advance(cold, GearContext.Normal, 6100);
            cold = GearContextCore.Advance(cold, GearContext.Normal, 6100 + GearContextCore.TempSustainTicks - 1);
            CheckContext(cold.Active, GearContext.Cold, "退出计时被打断后重新计算", ref failures, ref total);

            cold = GearContextCore.Advance(cold, GearContext.Normal, 6100 + GearContextCore.TempSustainTicks);
            CheckContext(cold.Active, GearContext.Normal, "持续回暖满 2500 tick 退出寒冷", ref failures, ref total);

            // 炎热侧对称
            TemperatureContextState hot = EnterState(GearContext.Hot, 0);
            hot = GearContextCore.Advance(hot, GearContext.Normal, 3000);
            hot = GearContextCore.Advance(hot, GearContext.Normal, 3000 + GearContextCore.TempSustainTicks - 1);
            CheckContext(hot.Active, GearContext.Hot, "转凉未满 2500 tick 仍保持炎热", ref failures, ref total);
            hot = GearContextCore.Advance(hot, GearContext.Normal, 3000 + GearContextCore.TempSustainTicks);
            CheckContext(hot.Active, GearContext.Normal, "持续转凉满 2500 tick 退出炎热", ref failures, ref total);
            return failures;
        }

        private static int RunTransitionTests(ref int total)
        {
            int failures = 0;
            // 寒冷 → 炎热直切同样需要连续 2500 tick
            TemperatureContextState state = EnterState(GearContext.Cold, 0);
            state = GearContextCore.Advance(state, GearContext.Hot, 5000);
            state = GearContextCore.Advance(state, GearContext.Hot, 5000 + GearContextCore.TempSustainTicks - 1);
            CheckContext(state.Active, GearContext.Cold, "寒→热未满 2500 tick 保持原情境", ref failures, ref total);
            state = GearContextCore.Advance(state, GearContext.Hot, 5000 + GearContextCore.TempSustainTicks);
            CheckContext(state.Active, GearContext.Hot, "寒→热连续满 2500 tick 切换", ref failures, ref total);
            return failures;
        }

        private static int RunIdReuseTests(ref int total)
        {
            int failures = 0;
            TemperatureContextState state = EnterState(GearContext.Cold, 0);
            // 超过复用防御窗口未访问：视为新 Pawn，清除残留的寒冷状态
            int expireTick = state.LastTouchTick
                + GearContextCore.IdReuseGuardWindow + GearContextCore.TempSustainTicks + 1;
            state = GearContextCore.Advance(state, GearContext.Normal, expireTick);
            CheckContext(state.Active, GearContext.Normal, "ID 复用窗口后清除旧情境", ref failures, ref total);
            CheckInt(state.PendingSinceTick, expireTick, "ID 复用窗口后重新计时", ref failures, ref total);
            return failures;
        }

        /// <summary>构造一个已进入指定温度情境的状态（初始 tick=0，满 2500 tick 后生效）。</summary>
        private static TemperatureContextState EnterState(GearContext desired, int startTick)
        {
            TemperatureContextState state = GearContextCore.Advance(default(TemperatureContextState),
                desired, startTick);
            return GearContextCore.Advance(state, desired, startTick + GearContextCore.TempSustainTicks);
        }

        private static void CheckContext(GearContext actual, GearContext expected, string name,
            ref int failures, ref int total)
        {
            total++;
            if (actual != expected)
            {
                failures++;
                Console.WriteLine($"  FAIL {name}: expected {expected}, actual {actual}");
            }
        }

        private static void CheckInt(int actual, int expected, string name, ref int failures, ref int total)
        {
            total++;
            if (actual != expected)
            {
                failures++;
                Console.WriteLine($"  FAIL {name}: expected {expected}, actual {actual}");
            }
        }
    }
}