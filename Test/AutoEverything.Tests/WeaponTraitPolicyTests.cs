using System;
using AutoEverything.AutoEquip;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 武器特性归类测试（纯逻辑）：
    /// 纯装饰特性不计入特化判断与价格排序；有非装饰属性修正或玩法效果的特性均算战斗特性，
    /// 只要存在战斗特性即为特化武器（即使价值总和为 0 或负数）。
    /// </summary>
    public static class WeaponTraitPolicyTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            Check(WeaponTraitPolicy.IsCombatTrait(new WeaponTraitSignals()), false,
                "空信号不算战斗特性", ref failures, ref total);

            WeaponTraitSignals cosmetic = new WeaponTraitSignals { Value = 100f };
            Check(WeaponTraitPolicy.IsCombatTrait(cosmetic), false,
                "纯装饰特性（仅美观/市价）不算战斗特性", ref failures, ref total);

            WeaponTraitSignals statOnly = new WeaponTraitSignals { HasNonCosmeticStatModifier = true, Value = 50f };
            Check(WeaponTraitPolicy.IsCombatTrait(statOnly), true,
                "非装饰属性修正算战斗特性", ref failures, ref total);

            WeaponTraitSignals effectOnly = new WeaponTraitSignals { HasGameplayEffect = true, Value = 500f };
            Check(WeaponTraitPolicy.IsCombatTrait(effectOnly), true,
                "玩法效果（装备偏移/状态/想法/技能/Worker）算战斗特性", ref failures, ref total);

            // 只带装饰特性：不置位、不计值
            float value = 0f;
            bool hasCombat = false;
            WeaponTraitPolicy.Accumulate(cosmetic, ref value, ref hasCombat);
            Check(hasCombat, false, "累积装饰特性后 hasCombatTrait 仍为 false", ref failures, ref total);
            Check(value, 0f, "累积装饰特性不增加价值", ref failures, ref total);

            // 混合：装饰 + 好特性 + 负特性
            WeaponTraitPolicy.Accumulate(cosmetic, ref value, ref hasCombat);
            WeaponTraitPolicy.Accumulate(new WeaponTraitSignals { HasNonCosmeticStatModifier = true, Value = 50f },
                ref value, ref hasCombat);
            WeaponTraitPolicy.Accumulate(new WeaponTraitSignals { HasGameplayEffect = true, Value = -600f },
                ref value, ref hasCombat);
            Check(hasCombat, true, "含战斗特性即为特化", ref failures, ref total);
            Check(value, -550f, "装饰特性不计值，战斗特性价值按正负累加", ref failures, ref total);

            // 价值为 0 的战斗特性（如只改预热/射程倍率的特性）仍算特化
            float zeroValue = 0f;
            bool zeroCombat = false;
            WeaponTraitPolicy.Accumulate(new WeaponTraitSignals { HasNonCosmeticStatModifier = true, Value = 0f },
                ref zeroValue, ref zeroCombat);
            Check(zeroCombat, true, "价值为 0 的战斗特性仍算特化", ref failures, ref total);
            Check(zeroValue, 0f, "价值累加为 0", ref failures, ref total);

            Console.WriteLine($"[WeaponTraitPolicy] {total - failures}/{total} passed");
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

    /// <summary>候选武器有效性测试（纯逻辑）：一般武器战斗评分必须为正，特化武器豁免。</summary>
    public static class WeaponViabilityTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            Check(EquipPolicy.IsViableWeapon(false, 0f), false, "一般武器 0 分无效", ref failures, ref total);
            Check(EquipPolicy.IsViableWeapon(false, -3f), false, "一般武器负分无效", ref failures, ref total);
            Check(EquipPolicy.IsViableWeapon(false, 0.1f), true, "一般武器正分有效", ref failures, ref total);
            Check(EquipPolicy.IsViableWeapon(true, 0f), true, "特化武器 0 分有效", ref failures, ref total);
            Check(EquipPolicy.IsViableWeapon(true, -5f), true, "特化武器负分有效", ref failures, ref total);

            WeaponScoreInput current = new WeaponScoreInput { CombatScore = 20f, TechRank = 3, DefName = "A" };
            WeaponScoreInput zeroCandidate = new WeaponScoreInput { CombatScore = 0f, TechRank = 5, DefName = "B" };
            Check(EquipPolicy.ShouldSwapWeapon(current, zeroCandidate, 10f), false,
                "换装判断同样拒绝 0 分一般候选", ref failures, ref total);

            Console.WriteLine($"[WeaponViability] {total - failures}/{total} passed");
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