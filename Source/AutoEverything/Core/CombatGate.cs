using System.Collections.Generic;
using Verse;

namespace AutoEverything.Core
{
    /// <summary>
    /// 按地图的战斗阻塞集合（ADR 0002 D3）。
    /// <see cref="AutoExecutor"/> 在合并扫描 / 手动触发刷新时写入；
    /// <c>WorkAllocator</c> / <c>CarryAllocator</c> / <c>EquipAllocator</c> 只读，
    /// 避免分配器反向依赖 AutoExecutor 形成命名空间级循环依赖。
    /// 仅当 <see cref="AESettings.skipAutoInCombat"/> 开启时阻塞生效；
    /// 换档/读档时由 <see cref="AutoExecutor.ResetRuntimeState"/> 清空。
    /// </summary>
    internal static class CombatGate
    {
        // 复用静态集合，避免 Tick 路径分配
        private static readonly HashSet<Map> blockedMaps = new HashSet<Map>();

        /// <summary>该地图当前是否因玩家侧战斗信号被阻塞；无地图 Pawn（null）不阻塞。</summary>
        public static bool IsBlocked(Map map)
        {
            return map != null && AESettings.skipAutoInCombat && blockedMaps.Contains(map);
        }

        public static void Add(Map map)
        {
            if (map != null) blockedMaps.Add(map);
        }

        public static void Clear()
        {
            blockedMaps.Clear();
        }
    }
}