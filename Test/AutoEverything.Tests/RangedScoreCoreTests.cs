using System;
using AutoEverything.AutoEquip;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 远程武器评分核心测试（纯逻辑）：
    /// 命中率取属性最终值后的权重差异、伤害/穿甲不再重复乘算、连发特性修正与角色权重。
    /// </summary>
    public static class RangedScoreCoreTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            // 连发特性修正
            EquipPolicy.AdjustBurst(3, 10, 1f, 1f, out int burst, out int ticks);
            Check(burst, 3, "无特性时连发数不变", ref failures, ref total);
            Check(ticks, 10, "无特性时间隔不变", ref failures, ref total);

            EquipPolicy.AdjustBurst(3, 10, 1.5f, 1f, out burst, out ticks);
            Check(burst, 5, "连发倍率 1.5：3→Ceil(4.5)=5", ref failures, ref total);

            EquipPolicy.AdjustBurst(3, 10, 1f, 2f, out burst, out ticks);
            Check(ticks, 5, "射速倍率 2：间隔 10→5", ref failures, ref total);

            EquipPolicy.AdjustBurst(3, 10, 1.5f, 2f, out burst, out ticks);
            Check(burst, 5, "连发与射速同时修正-连发", ref failures, ref total);
            Check(ticks, 5, "连发与射速同时修正-间隔", ref failures, ref total);

            EquipPolicy.AdjustBurst(1, 0, 1f, 1f, out burst, out ticks);
            Check(burst, 1, "单发武器连发数为 1", ref failures, ref total);
            Check(ticks, 0, "单发武器间隔为 0", ref failures, ref total);

            // 命中率：原版武器命中定义在属性上，取最终值后必须真正影响评分
            float lowAcc = Score("low");
            float highAcc = Score("high");
            Check(highAcc > lowAcc, true, "高命中武器评分高于低命中武器", ref failures, ref total);

            // 角色权重：射手偏中远距离，非射手偏近距离
            float touchHeavy = ScoreByRole(0.9f, 0.2f, 0.2f, 0.2f, true);
            float longHeavy = ScoreByRole(0.2f, 0.2f, 0.2f, 0.9f, true);
            float touchHeavyOther = ScoreByRole(0.9f, 0.2f, 0.2f, 0.2f, false);
            float longHeavyOther = ScoreByRole(0.2f, 0.2f, 0.2f, 0.9f, false);
            Check(longHeavy > touchHeavy, true, "射手：远距命中权重高于贴脸命中", ref failures, ref total);
            Check(touchHeavyOther > longHeavyOther, true, "非射手：贴脸命中权重高于远距命中", ref failures, ref total);

            // 连发修正实际提升评分
            float single = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, false, false);
            float burst5 = EquipPolicy.ComputeRangedScoreCore(10f, 5, 5, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, false, false);
            Check(burst5 > single, true, "连发修正后评分提升", ref failures, ref total);

            // 伤害线性：不再乘 DamageMultiplier 由调用方负责，核心公式只按传入 damage 计
            float d10 = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, false, false);
            float d20 = EquipPolicy.ComputeRangedScoreCore(20f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, false, false);
            Check(Near(d20, d10 * 2f), true, "伤害翻倍评分翻倍", ref failures, ref total);

            // 穿甲加成
            float noAp = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, false, false);
            float withAp = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 2f, false, false);
            Check(Near(withAp - noAp, 1f), true, "穿甲每 1 点加 0.5 分", ref failures, ref total);

            // 预热与射程
            float fastWarmup = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 0.5f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, false, false);
            float slowWarmup = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 2f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, false, false);
            Check(fastWarmup > slowWarmup, true, "预热短评分更高", ref failures, ref total);

            float shortRange = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 10f, 0f, false, false);
            float longRange = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 40f, 0f, false, false);
            Check(longRange > shortRange, true, "射程更远评分更高", ref failures, ref total);

            // 角色倍率
            float shooter = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, true, false);
            float front = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, false, true);
            float other = EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.6f, 0.6f, 0.6f, 0.6f, 25f, 0f, false, false);
            Check(shooter > other && other > front, true, "射手 1.25 倍、前排 0.5 倍", ref failures, ref total);

            Console.WriteLine($"[RangedScoreCore] {total - failures}/{total} passed");
            return failures;
        }

        private static float Score(string kind)
        {
            if (kind == "low")
                return EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.2f, 0.2f, 0.2f, 0.2f, 25f, 0f, false, false);
            return EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, 0.9f, 0.9f, 0.9f, 0.9f, 25f, 0f, false, false);
        }

        private static float ScoreByRole(float touch, float shortA, float medium, float longA, bool shooter)
        {
            return EquipPolicy.ComputeRangedScoreCore(10f, 1, 0, 1f, 1f, touch, shortA, medium, longA, 25f, 0f,
                shooter, false);
        }

        private static bool Near(float a, float b)
        {
            return Math.Abs(a - b) < 0.001f;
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