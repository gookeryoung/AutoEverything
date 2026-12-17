using System;
using AutoEverything.Core;

namespace AutoEverything.Tests
{
    /// <summary>
    /// UiActionQueue 纯逻辑契约（S1 UI 架构整理）：
    /// 入队/去重/固定优先级出队/空队列/Clear 复位。
    /// </summary>
    public static class UiActionQueueTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            UiActionQueue.Clear();
            UiAutoAction action;
            CheckBool(UiActionQueue.TryDequeue(out action), false, "空队列 TryDequeue 返回 false", ref failures, ref total);
            CheckInt((int)action, (int)UiAutoAction.None, "空队列 action 为 None", ref failures, ref total);

            UiActionQueue.Enqueue(UiAutoAction.Work);
            CheckBool(UiActionQueue.TryDequeue(out action), true, "入队 Work 后可取出", ref failures, ref total);
            CheckInt((int)action, (int)UiAutoAction.Work, "取出的动作是 Work", ref failures, ref total);
            CheckBool(UiActionQueue.TryDequeue(out action), false, "取出后队列为空", ref failures, ref total);

            // 去重：同一动作重复入队只执行一次
            UiActionQueue.Enqueue(UiAutoAction.Equip);
            UiActionQueue.Enqueue(UiAutoAction.Equip);
            CheckBool(UiActionQueue.TryDequeue(out action), true, "重复入队后首次可取出", ref failures, ref total);
            CheckInt((int)action, (int)UiAutoAction.Equip, "重复入队取出的动作是 Equip", ref failures, ref total);
            CheckBool(UiActionQueue.TryDequeue(out action), false, "重复入队已去重只执行一次", ref failures, ref total);

            // 固定顺序：Tier → Work → Mark → Carry → Equip → DrugPolicy
            UiActionQueue.Clear();
            UiActionQueue.Enqueue(UiAutoAction.DrugPolicy);
            UiActionQueue.Enqueue(UiAutoAction.Equip);
            UiActionQueue.Enqueue(UiAutoAction.Carry);
            UiActionQueue.Enqueue(UiAutoAction.Mark);
            UiActionQueue.Enqueue(UiAutoAction.Work);
            UiActionQueue.Enqueue(UiAutoAction.Tier);
            UiAutoAction[] expected =
            {
                UiAutoAction.Tier, UiAutoAction.Work, UiAutoAction.Mark,
                UiAutoAction.Carry, UiAutoAction.Equip, UiAutoAction.DrugPolicy
            };
            for (int i = 0; i < expected.Length; i++)
            {
                CheckBool(UiActionQueue.TryDequeue(out action), true, "顺序出队第 " + i + " 个可取出", ref failures, ref total);
                CheckInt((int)action, (int)expected[i], "顺序出队第 " + i + " 个为 " + expected[i], ref failures, ref total);
            }
            CheckBool(UiActionQueue.TryDequeue(out action), false, "全部取出后为空", ref failures, ref total);

            // 组合位标：一次入队多个动作按低位优先拆分
            UiActionQueue.Clear();
            UiActionQueue.Enqueue(UiAutoAction.Tier | UiAutoAction.Mark | UiAutoAction.DrugPolicy);
            CheckBool(UiActionQueue.TryDequeue(out action), true, "组合位标首次可取出", ref failures, ref total);
            CheckInt((int)action, (int)UiAutoAction.Tier, "组合位标先取 Tier", ref failures, ref total);
            CheckBool(UiActionQueue.TryDequeue(out action), true, "组合位标第二次可取出", ref failures, ref total);
            CheckInt((int)action, (int)UiAutoAction.Mark, "组合位标再取 Mark", ref failures, ref total);
            CheckBool(UiActionQueue.TryDequeue(out action), true, "组合位标第三次可取出", ref failures, ref total);
            CheckInt((int)action, (int)UiAutoAction.DrugPolicy, "组合位标最后取 DrugPolicy", ref failures, ref total);

            // None 不入队；Clear 清空
            UiActionQueue.Enqueue(UiAutoAction.None);
            CheckBool(UiActionQueue.TryDequeue(out action), false, "Enqueue(None) 不产生待执行动作", ref failures, ref total);
            UiActionQueue.Enqueue(UiAutoAction.Work);
            UiActionQueue.Clear();
            CheckBool(UiActionQueue.TryDequeue(out action), false, "Clear 清空待执行动作", ref failures, ref total);

            Console.WriteLine($"[UiActionQueue] {total - failures}/{total} passed");
            return failures;
        }

        private static void CheckBool(bool actual, bool expected, string name, ref int failures, ref int total)
        {
            total++;
            if (actual == expected) return;
            failures++;
            Console.WriteLine($"  [FAIL] UiActionQueue/{name}: expected={expected}, actual={actual}");
        }

        private static void CheckInt(int actual, int expected, string name, ref int failures, ref int total)
        {
            total++;
            if (actual == expected) return;
            failures++;
            Console.WriteLine($"  [FAIL] UiActionQueue/{name}: expected={expected}, actual={actual}");
        }
    }
}