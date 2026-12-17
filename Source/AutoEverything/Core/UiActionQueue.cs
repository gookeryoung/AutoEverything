using System;

namespace AutoEverything.Core
{
    /// <summary>
    /// 延迟执行的 UI 重动作位标（ADR 无，S1 UI 架构整理）：
    /// 位值越小越先执行，固定顺序 Tier → Work → Mark → Carry → Equip → DrugPolicy。
    /// </summary>
    [Flags]
    internal enum UiAutoAction
    {
        None = 0,
        Tier = 1 << 0,
        Work = 1 << 1,
        Mark = 1 << 2,
        Carry = 1 << 3,
        Equip = 1 << 4,
        DrugPolicy = 1 << 5,
        All = Tier | Work | Mark | Carry | Equip | DrugPolicy
    }

    /// <summary>
    /// UI 延迟动作队列（纯状态，不依赖 Verse/UnityEngine，便于单测）：
    /// OnGUI 回调只置位，由 <see cref="AutoExecutor.TryTick"/> 每 tick 在游戏逻辑路径取出一个执行，
    /// 避免在控件回调里直接全图扫描/派发 Job；重复点击同一动作自动去重。
    /// </summary>
    internal static class UiActionQueue
    {
        private static int pendingMask;

        public static void Enqueue(UiAutoAction action)
        {
            pendingMask |= (int)(action & UiAutoAction.All);
        }

        /// <summary>取出并清除当前最低位的待执行动作（每 tick 只消费一个，避免同 tick 连发多个重动作）。</summary>
        public static bool TryDequeue(out UiAutoAction action)
        {
            int mask = pendingMask & (int)UiAutoAction.All;
            if (mask == 0)
            {
                action = UiAutoAction.None;
                return false;
            }
            int lowestBit = mask & -mask;
            action = (UiAutoAction)lowestBit;
            pendingMask = mask & ~lowestBit;
            return true;
        }

        public static void Clear()
        {
            pendingMask = 0;
        }
    }
}