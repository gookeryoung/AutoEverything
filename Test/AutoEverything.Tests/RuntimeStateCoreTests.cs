using System;
using AutoEverything.Core;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 会话切换判定纯逻辑测试（ADR 0001）：
    /// 覆盖 tick 回退 / 相等 / 前进 / 哨兵负值 / 非法负值边界。
    /// </summary>
    public static class RuntimeStateCoreTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            Check(RuntimeStateCore.IsTickRewound(100, 99), true, "已观测 100 → 当前 99 视为回退", ref failures, ref total);
            Check(RuntimeStateCore.IsTickRewound(100, 100), false, "tick 相等不算回退", ref failures, ref total);
            Check(RuntimeStateCore.IsTickRewound(100, 101), false, "tick 前进不算回退", ref failures, ref total);
            Check(RuntimeStateCore.IsTickRewound(-1, 0), false, "首次观测哨兵 -1 不视为回退", ref failures, ref total);
            Check(RuntimeStateCore.IsTickRewound(-9999, 0), false, "负哨兵 -9999 不视为回退", ref failures, ref total);
            Check(RuntimeStateCore.IsTickRewound(0, 0), false, "开局 0→0 不算回退", ref failures, ref total);
            Check(RuntimeStateCore.IsTickRewound(100, -1), false, "当前 tick 为非法负值时不算回退", ref failures, ref total);
            Check(RuntimeStateCore.IsTickRewound(100, 0), true, "100→0（新局起点）视为回退", ref failures, ref total);

            Console.WriteLine($"[RuntimeStateCore] {total - failures}/{total} passed");
            return failures;
        }

        private static void Check(bool actual, bool expected, string name, ref int failures, ref int total)
        {
            total++;
            if (actual == expected) return;
            failures++;
            Console.WriteLine($"  [FAIL] RuntimeStateCore/{name}: expected={expected}, actual={actual}");
        }
    }
}