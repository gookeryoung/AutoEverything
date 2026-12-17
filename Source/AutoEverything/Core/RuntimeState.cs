using RimWorld;
using Verse;
using AutoEverything.AutoDrugPolicy;
using AutoEverything.AutoEquip;
using AutoEverything.AutoMarkPawn;
using AutoEverything.RoleEvaluation;

namespace AutoEverything.Core
{
    /// <summary>
    /// 运行时状态生命周期入口：换档/读档/新开局时统一重置各模块的进程级静态状态。
    ///
    /// 判定（与 ColonistBarRoleGrouping.ResetIfGameChanged 同一先例）：
    /// - Current.Game 引用变化：读档/开新局都会创建新的 Game 实例
    /// - tick 回退（RuntimeStateCore.IsTickRewound）：同一 Game 引用内的调试时间跳变兜底
    ///
    /// 调用点：<see cref="AutoExecutor.TryTick"/> 第一行，早于主开关提前返回与 60 tick 门控，
    /// 保证重置先于任何模块读取旧状态；旧存档残留 AutoEverythingGameComponent 的双路调用幂等。
    ///
    /// 不触碰 ModSettings 持久字段与存档字段（只清内存静态状态）。
    /// </summary>
    internal static class RuntimeState
    {
        private static Game lastGame;
        private static int lastObservedTick = -1;

        /// <summary>
        /// 确保当前游戏会话的运行时状态属于当前 Game。返回 true 表示已执行一次全量重置。
        /// </summary>
        public static bool EnsureCurrentSession()
        {
            Game game = Current.Game;
            if (game == null) return false;

            TickManager tickManager = Find.TickManager;
            if (tickManager == null) return false;

            int tick = tickManager.TicksGame;
            bool changed = !ReferenceEquals(game, lastGame)
                || RuntimeStateCore.IsTickRewound(lastObservedTick, tick);
            if (changed)
            {
                lastGame = game;
                AutoExecutor.ResetRuntimeState();
                TierCacheService.ResetRuntimeState();
                PawnMarker.ResetRuntimeState();
                EquipAllocator.ResetRuntimeState();
                RoleIconDef.ResetRuntimeState();
                ScarMarkDef.ResetRuntimeState();
                ContextDetector.ResetRuntimeState();
                AESettings.ResetRuntimeCaches();
                AutoDrugPolicyManager.ResetInitialization();
                AEDebug.Log(() => $"[AutoEverything] 会话切换：已重置运行时状态 (tick={tick})");
            }
            lastObservedTick = tick;
            return changed;
        }
    }
}