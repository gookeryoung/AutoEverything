using System;
using AutoEverything.UI;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 标签页启用状态圆点纯逻辑（S1 UI 架构整理）：
    /// 6 个标签的启用映射 + 主开关关闭时全部强制灰色。
    /// </summary>
    public static class TabStatusRulesTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            ModuleSwitchState allOff = new ModuleSwitchState();
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Rating, allOff), false, "全关时人员评级灰点", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Person, allOff), false, "全关时分组标记灰点", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Work, allOff), false, "全关时工作自动灰点", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Carry, allOff), false, "全关时自动携带灰点", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Equip, allOff), false, "全关时自动装备灰点", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.General, allOff), false, "主开关关闭时通用调试灰点", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.None, allOff), false, "无效标签返回 false", ref failures, ref total);

            ModuleSwitchState masterOn = new ModuleSwitchState { Enabled = true };
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Rating, masterOn), false, "主开但评级关时评级灰点", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.General, masterOn), true, "主开时通用调试绿点", ref failures, ref total);

            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Rating, masterOn.With(autoTierTag: true)), true, "autoTierTag 点亮人员评级", ref failures, ref total);

            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Person, masterOn.With(groupColonistBarByRole: true)), true, "角色分组点亮分组标记", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Person, masterOn.With(autoMarkPawn: true)), true, "高价值标记点亮分组标记", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Person, masterOn.With(autoTierTag: true)), false, "评级开关不点亮分组标记", ref failures, ref total);

            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Work, masterOn.With(autoWorkEnabled: true)), true, "autoWorkEnabled 点亮工作自动", ref failures, ref total);

            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Carry, masterOn.With(autoCarryEnabled: true)), true, "autoCarryEnabled 点亮自动携带", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Carry, masterOn.With(autoDrugPolicyEnabled: true)), true, "autoDrugPolicyEnabled 点亮自动携带", ref failures, ref total);
            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Carry, masterOn.With(autoEquipEnabled: true)), false, "装备开关不点亮自动携带", ref failures, ref total);

            CheckBool(TabStatusRules.IsTabActive((int)ConfigTab.Equip, masterOn.With(autoEquipEnabled: true)), true, "autoEquipEnabled 点亮自动装备", ref failures, ref total);

            // 主开关关闭时：即使各模块开关为 true，也全部强制灰色
            ModuleSwitchState masterOffAllOn = new ModuleSwitchState
            {
                Enabled = false,
                AutoTierTag = true,
                GroupColonistBarByRole = true,
                AutoMarkPawn = true,
                AutoWorkEnabled = true,
                AutoCarryEnabled = true,
                AutoDrugPolicyEnabled = true,
                AutoEquipEnabled = true
            };
            for (int tab = (int)ConfigTab.Rating; tab <= (int)ConfigTab.General; tab++)
            {
                CheckBool(TabStatusRules.IsTabActive(tab, masterOffAllOn), false,
                    "主开关关闭时标签 " + tab + " 强制灰点", ref failures, ref total);
            }

            Console.WriteLine($"[TabStatusRules] {total - failures}/{total} passed");
            return failures;
        }

        private static void CheckBool(bool actual, bool expected, string name, ref int failures, ref int total)
        {
            total++;
            if (actual == expected) return;
            failures++;
            Console.WriteLine($"  [FAIL] TabStatusRules/{name}: expected={expected}, actual={actual}");
        }
    }
}