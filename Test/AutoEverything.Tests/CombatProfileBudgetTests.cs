using System;
using AutoEverything.AutoEquip;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 战斗档案换装预算测试（纯逻辑）：
    /// 预算按「切入战斗档案」计数，同一战斗档案内多件护甲/服装逐件补齐不重复消耗。
    /// </summary>
    public static class CombatProfileBudgetTests
    {
        private const int Work = (int)ApparelProfile.Work;
        private const int Cold = (int)ApparelProfile.Cold;
        private const int Combat = (int)ApparelProfile.Combat;
        private const int Max = 2;

        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            // 计数口径
            Check(EquipPolicy.CountsAsCombatSwitch(false, Work, Combat), true,
                "首次装备即战斗档案：计一次切入", ref failures, ref total);
            Check(EquipPolicy.CountsAsCombatSwitch(true, Work, Combat), true,
                "工作→战斗：计一次切入", ref failures, ref total);
            Check(EquipPolicy.CountsAsCombatSwitch(true, Cold, Combat), true,
                "严寒→战斗：计一次切入", ref failures, ref total);
            Check(EquipPolicy.CountsAsCombatSwitch(true, Combat, Combat), false,
                "战斗→战斗（补齐下一件）：不重复计数", ref failures, ref total);

            // 可用性口径
            Check(EquipPolicy.CanUseCombatProfile(true, Combat, Combat, 2, Max), true,
                "已入战斗档案且预算用尽：仍可补齐整套", ref failures, ref total);
            Check(EquipPolicy.CanUseCombatProfile(true, Combat, Combat, 0, Max), true,
                "已入战斗档案：继续换件不受预算限制", ref failures, ref total);
            Check(EquipPolicy.CanUseCombatProfile(true, Work, Combat, 1, Max), true,
                "工作档案、已用 1 次：可切入战斗", ref failures, ref total);
            Check(EquipPolicy.CanUseCombatProfile(true, Work, Combat, 2, Max), false,
                "工作档案、预算用尽：本轮不再切入战斗", ref failures, ref total);
            Check(EquipPolicy.CanUseCombatProfile(false, Work, Combat, 0, Max), true,
                "尚无档案、预算未用：可切入战斗", ref failures, ref total);
            Check(EquipPolicy.CanUseCombatProfile(false, Work, Combat, 2, Max), false,
                "尚无档案但预算用尽：不可切入战斗", ref failures, ref total);

            // 三件套护甲流程模拟：第 1 件切入计 1，第 2/3 件不再计数且始终可用
            int switches = 0;
            bool hasStored = false;
            int stored = Work;
            bool canUse = EquipPolicy.CanUseCombatProfile(hasStored, stored, Combat, switches, Max);
            Check(canUse, true, "三件套-第 1 件前可切入", ref failures, ref total);
            if (EquipPolicy.CountsAsCombatSwitch(hasStored, stored, Combat)) switches++;
            hasStored = true;
            stored = Combat;
            for (int piece = 2; piece <= 3; piece++)
            {
                canUse = EquipPolicy.CanUseCombatProfile(hasStored, stored, Combat, switches, Max);
                Check(canUse, true, "三件套-第 " + piece + " 件前仍可用", ref failures, ref total);
                if (EquipPolicy.CountsAsCombatSwitch(hasStored, stored, Combat)) switches++;
            }
            Check(switches, 1, "三件套只消耗 1 次切入预算", ref failures, ref total);

            // 一轮袭击内完整切换两次（战斗→工作→战斗）后预算用尽
            switches = 0;
            hasStored = false;
            stored = Work;
            if (EquipPolicy.CountsAsCombatSwitch(hasStored, stored, Combat)) switches++;
            hasStored = true; stored = Combat;               // 第 1 次切入
            stored = Work;                                    // 中途切回工作
            Check(EquipPolicy.CanUseCombatProfile(true, stored, Combat, switches, Max), true,
                "第 2 次切入前仍有预算", ref failures, ref total);
            if (EquipPolicy.CountsAsCombatSwitch(true, stored, Combat)) switches++;
            stored = Combat;                                  // 第 2 次切入
            stored = Work;
            Check(EquipPolicy.CanUseCombatProfile(true, stored, Combat, switches, Max), false,
                "第 3 次切入被预算拦截", ref failures, ref total);

            Console.WriteLine($"[CombatProfileBudget] {total - failures}/{total} passed");
            return failures;
        }

        private static void Check<T>(T actual, T expected, string name, ref int failures, ref int total)
        {
            total++;
            if (!Equals(actual, expected))
            {
                failures++;
                Console.WriteLine($"  FAIL {name}: expected {expected}, actual {actual}");
            }
        }
    }
}