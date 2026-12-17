using System.Collections.Generic;
using RimWorld;
using Verse;
using AutoEverything.Core;
using AutoEverything.AutoEquip;

namespace AutoEverything.RoleEvaluation
{
    public enum GearContext
    {
        Normal,
        Combat,
        Work,
        Hunting,
        Cold,
        Hot
    }

    public static class ContextDetector
    {
        // 每个 Pawn 的温度情境滞回状态（Active / Pending / 计时），见 GearContextCore
        private static readonly Dictionary<int, TemperatureContextState> tempStates =
            new Dictionary<int, TemperatureContextState>();

        /// <summary>
        /// 复位运行时状态：换档/读档/新开局时由 <see cref="RuntimeState"/> 调用。
        /// 滞回状态按 thingIDNumber 键，旧局的冷/热切换进度不能带入新局。
        /// </summary>
        internal static void ResetRuntimeState()
        {
            tempStates.Clear();
        }

        /// <summary>
        /// 判定 Pawn 当前的装备情境。目前仅自动装备的服装档案选择会读取（Cold/Hot/Work）。
        /// </summary>
        public static GearContext GetContext(Pawn pawn)
        {
            if (pawn == null) return GearContext.Normal;

            // 食尸鬼直接返回 Normal：其 CurJob 可能是"等待"类被误判为 Work，显示"工作中"会误导玩家
            if (DLCCompat.IsGhoul(pawn)) return GearContext.Normal;

            // 征召中或正在逃跑：战斗情境
            if (pawn.Drafted)
                return LogContextIfChanged(pawn, GearContext.Combat, "已征召");

            // 狩猎工作
            if (IsHunting(pawn))
                return LogContextIfChanged(pawn, GearContext.Hunting, "狩猎工作中");

            // 战斗 Job（未征召反击）：AttackStatic/AttackMelee/UseVerbOnThing/Wait_Combat 等
            // alwaysShowWeapon=true 的 Job（非狩猎）都是战斗相关，应归为 Combat 情境
            if (pawn.CurJob != null && pawn.CurJob.def.alwaysShowWeapon)
                return LogContextIfChanged(pawn, GearContext.Combat, $"战斗={pawn.CurJob.def.defName}");

            // 温度检测：判据用「不含当前衣物」的固有舒适区间，避免衣物绝缘反过来改变情境（穿上保暖衣→
            // 舒适区间变宽→情境立刻跳回工作→又换回护甲→42 秒后再受冻的循环）；
            // 进入与退出对称滞回（GearContextCore：目标情境连续保持 2500 tick 才切换）。
            if (pawn.Map != null)
            {
                float ambientTemp = pawn.AmbientTemperature;
                float baseMin;
                float baseMax;
                ApparelScorer.GetBaseComfortRange(pawn, out baseMin, out baseMax);
                int tick = Find.TickManager.TicksGame;
                int pawnId = pawn.thingIDNumber;

                GearContext desired = GearContextCore.DesiredTemperatureContext(ambientTemp, baseMin, baseMax);
                TemperatureContextState state;
                tempStates.TryGetValue(pawnId, out state);
                state = GearContextCore.Advance(state, desired, tick);
                tempStates[pawnId] = state;

                if (state.Active == GearContext.Cold)
                    return LogContextIfChanged(pawn, GearContext.Cold,
                        $"环境={ambientTemp:F1}C, 基础舒适下限={baseMin:F1}C");
                if (state.Active == GearContext.Hot)
                    return LogContextIfChanged(pawn, GearContext.Hot,
                        $"环境={ambientTemp:F1}C, 基础舒适上限={baseMax:F1}C");
            }

            // 工作中
            if (pawn.CurJob != null && !pawn.CurJob.def.alwaysShowWeapon)
                return LogContextIfChanged(pawn, GearContext.Work, $"工作={pawn.CurJob.def.defName}");

            return LogContextIfChanged(pawn, GearContext.Normal, null);
        }

        private static GearContext LogContextIfChanged(Pawn pawn, GearContext newContext, string reason)
        {
            // 情境检测完成：debug 模式下输出（接受重复日志，简化代码，去重字典已移除）
            if (AEDebug.IsActive) AEDebug.Log(() => $"[AutoEverything] {pawn.LabelShort} 情境: {newContext}"
                + (reason != null ? $" ({reason})" : ""));
            return newContext;
        }

        public static bool IsHunting(Pawn pawn)
        {
            if (pawn?.CurJob == null) return false;
            return pawn.CurJob.def == JobDefOf.Hunt
                || pawn.CurJob.def == JobDefOf.PredatorHunt;
        }
    }
}
