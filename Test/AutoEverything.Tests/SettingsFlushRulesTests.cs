using System;
using AutoEverything.Core;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 设置写盘防抖判定纯逻辑测试（S1 设置写盘管线）：
    /// 覆盖未脏 / 窗口内 / 恰好到阈值 / 超过阈值 / force / 同帧连续变更 / 零阈值 / 时钟回退。
    /// </summary>
    public static class SettingsFlushRulesTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            Check(SettingsFlushRules.ShouldFlush(false, 100f, 99f, 0.25f, false), false, "未脏不写", ref failures, ref total);
            Check(SettingsFlushRules.ShouldFlush(false, 100f, 99f, 0.25f, true), false, "未脏时 force 也不写", ref failures, ref total);

            Check(SettingsFlushRules.ShouldFlush(true, 100.1f, 100f, 0.25f, false), false, "静默 0.1s 仍在防抖窗口内", ref failures, ref total);
            Check(SettingsFlushRules.ShouldFlush(true, 100.25f, 100f, 0.25f, false), true, "静默恰好到阈值触发", ref failures, ref total);
            Check(SettingsFlushRules.ShouldFlush(true, 100.5f, 100f, 0.25f, false), true, "静默超过阈值触发", ref failures, ref total);

            Check(SettingsFlushRules.ShouldFlush(true, 100.1f, 100f, 0.25f, true), true, "force 忽略防抖窗口", ref failures, ref total);
            Check(SettingsFlushRules.ShouldFlush(true, 100f, 100f, 0.25f, true), true, "force 同一帧立即落盘", ref failures, ref total);

            // 同帧连续变更：最后一次变更刷新时间戳后，后续帧需重新等待静默阈值
            Check(SettingsFlushRules.ShouldFlush(true, 100.2f, 100.1f, 0.25f, false), false, "同帧连续变更后未满阈值不写", ref failures, ref total);
            Check(SettingsFlushRules.ShouldFlush(true, 100.35f, 100.1f, 0.25f, false), true, "连续变更结束静默满阈值后写一次", ref failures, ref total);

            Check(SettingsFlushRules.ShouldFlush(true, 100f, 100f, 0f, false), true, "零阈值立即落盘", ref failures, ref total);
            Check(SettingsFlushRules.ShouldFlush(true, 99f, 100f, 0.25f, false), false, "时钟回退时非 force 不写", ref failures, ref total);
            Check(SettingsFlushRules.DefaultDebounceSeconds == 0.25f, true, "默认防抖阈值为 0.25s", ref failures, ref total);

            Console.WriteLine($"[SettingsFlushRules] {total - failures}/{total} passed");
            return failures;
        }

        private static void Check<T>(T actual, T expected, string name, ref int failures, ref int total) where T : IEquatable<T>
        {
            total++;
            if (actual.Equals(expected)) return;
            failures++;
            Console.WriteLine($"  [FAIL] SettingsFlushRules/{name}: expected={expected}, actual={actual}");
        }
    }
}