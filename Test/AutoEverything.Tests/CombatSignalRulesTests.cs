using System;
using AutoEverything.Core;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 玩家侧战斗信号判定纯逻辑测试（ADR 0002 D1）：
    /// 覆盖征召 / 非狩猎 alwaysShowWeapon / 狩猎豁免 / 全否 / 征召优先于狩猎豁免。
    /// </summary>
    public static class CombatSignalRulesTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            Check(CombatSignalRules.IsCombatJob(true, false, false), true, "非狩猎 alwaysShowWeapon 算战斗", ref failures, ref total);
            Check(CombatSignalRules.IsCombatJob(true, true, false), false, "狩猎 alwaysShowWeapon 不算战斗", ref failures, ref total);
            Check(CombatSignalRules.IsCombatJob(false, false, false), false, "三项全否不算战斗", ref failures, ref total);
            Check(CombatSignalRules.IsCombatJob(false, true, false), false, "仅狩猎不算战斗", ref failures, ref total);
            Check(CombatSignalRules.IsCombatJob(false, false, true), true, "已征召即算战斗", ref failures, ref total);
            Check(CombatSignalRules.IsCombatJob(true, false, true), true, "征召+非狩猎 Job 算战斗", ref failures, ref total);
            Check(CombatSignalRules.IsCombatJob(true, true, true), true, "征召+狩猎仍算战斗", ref failures, ref total);
            Check(CombatSignalRules.IsCombatJob(false, true, true), true, "征召+狩猎（非 alwaysShowWeapon）仍算战斗", ref failures, ref total);

            Console.WriteLine($"[CombatSignalRules] {total - failures}/{total} passed");
            return failures;
        }

        private static void Check(bool actual, bool expected, string name, ref int failures, ref int total)
        {
            total++;
            if (actual == expected) return;
            failures++;
            Console.WriteLine($"  [FAIL] CombatSignalRules/{name}: expected={expected}, actual={actual}");
        }
    }
}