using System;
using AutoEverything.AutoEquip;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 服装耐久下限判定测试（纯逻辑）：
    /// 验证「候选件自身达到下限即放行」「低于下限仅从更差换到更好」「紧急替换跳过阈值」。
    /// </summary>
    public static class ApparelDurabilityFloorTests
    {
        private const float Floor = 0.25f;

        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            // 候选达到下限：即便当前有另一件低耐久旧衣，也不应挡住该部位升级（本次修复的主场景）
            Check(0.9f, 0.1f, 0.1f, 1f, false, true, false,
                "穿着低耐久旧衣时，其他部位的正常候选仍放行", ref failures, ref total);

            // 候选达到下限且无冲突件：正常评估
            Check(0.8f, 0.9f, 0.8f, 1f, false, true, false,
                "候选达到下限直接放行", ref failures, ref total);

            // 恰好等于下限：放行
            Check(0.25f, 0.9f, 0.25f, 1f, false, true, false,
                "候选耐久恰好等于下限放行", ref failures, ref total);

            // 候选低于下限且无替换（新增部位）：拦下
            Check(0.2f, 0.8f, 0.2f, 1f, false, false, false,
                "低于下限的候选不主动穿", ref failures, ref total);
            Check(0.2f, 0.1f, 0.1f, 1f, false, false, false,
                "有其他低耐久旧衣时也不新增低于下限的候选", ref failures, ref total);

            // 紧急替换：当前整套最差低于下限，替换后整套最差提升 → 放行且 emergency=true
            Check(0.8f, 0.1f, 0.8f, 0.1f, true, true, true,
                "紧急替换：高耐久候选替换低耐久旧衣放行并跳过阈值", ref failures, ref total);
            Check(0.2f, 0.05f, 0.2f, 0.05f, true, true, true,
                "紧急替换：低于下限但优于更差旧衣仍放行并跳过阈值", ref failures, ref total);

            // 低于下限但替换掉更差旧件且未提升整套最差（另有更差件）：放行但不算 emergency
            Check(0.2f, 0.1f, 0.1f, 0.15f, true, true, false,
                "低于下限但优于被替换旧件：放行且走正常阈值", ref failures, ref total);

            // 低于下限且替换的旧件更好：拦下（不主动换到更低的）
            Check(0.15f, 0.1f, 0.1f, 0.2f, true, false, false,
                "低于下限且比被替换旧件更差：拦下", ref failures, ref total);

            // 当前整套最差恰好等于下限：不算 emergency
            Check(0.9f, 0.25f, 0.9f, 0.25f, true, true, false,
                "当前整套最差等于下限不算紧急替换", ref failures, ref total);

            Console.WriteLine($"[ApparelDurabilityFloor] {total - failures}/{total} passed");
            return failures;
        }

        private static void Check(float candidateDurability, float currentSetDurability,
            float candidateSetDurability, float worstReplacedDurability, bool replacesAny,
            bool expectedAllowed, bool expectedEmergency, string name, ref int failures, ref int total)
        {
            total++;
            bool emergency;
            bool actualAllowed = EquipPolicy.PassesApparelDurabilityFloor(candidateDurability,
                currentSetDurability, candidateSetDurability, worstReplacedDurability, replacesAny,
                Floor, out emergency);
            if (actualAllowed != expectedAllowed || emergency != expectedEmergency)
            {
                failures++;
                Console.WriteLine($"  FAIL {name}: expected allowed={expectedAllowed}, emergency={expectedEmergency}; "
                    + $"actual allowed={actualAllowed}, emergency={emergency}");
            }
        }
    }
}