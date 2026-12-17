using System;
using AutoEverything.AutoEquip;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 最低品质门槛测试（纯逻辑）：特化武器不受最低品质限制，一般武器/服装按品质档位过滤。
    /// 品质档位枚举值与 RimWorld.QualityCategory 一致：Awful=0, Poor=1, Normal=2, Good=3, Excellent=4, Masterwork=5, Legendary=6。
    /// </summary>
    public static class EquipQualityFloorTests
    {
        private const int Normal = 2;
        private const int Excellent = 4;

        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            Check(true, 0, 4, true, "特化武器无品质组件（Awful）也不受门槛限制", ref failures, ref total);
            Check(true, 2, Excellent, true, "特化武器低于门槛仍放行", ref failures, ref total);
            Check(false, 2, Excellent, false, "一般武器低于门槛被过滤", ref failures, ref total);
            Check(false, 4, Excellent, true, "一般武器恰好达到门槛放行", ref failures, ref total);
            Check(false, 6, Excellent, true, "一般武器高于门槛放行", ref failures, ref total);
            Check(false, 0, 0, true, "门槛为 Awful(0) 时所有一般武器放行", ref failures, ref total);

            Console.WriteLine($"[EquipQualityFloor] {total - failures}/{total} passed");
            return failures;
        }

        
        private static void Check(bool isSpecial, int qualityRank, int minQualityRank,
            bool expected, string name, ref int failures, ref int total)
        {
            total++;
            bool actual = EquipPolicy.PassesQualityFloor(isSpecial, qualityRank, minQualityRank);
            if (actual != expected)
            {
                failures++;
                Console.WriteLine($"  FAIL {name}: expected {expected}, actual {actual}");
            }
        }
    }
}