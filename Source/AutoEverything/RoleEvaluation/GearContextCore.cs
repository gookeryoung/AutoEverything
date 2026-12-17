namespace AutoEverything.RoleEvaluation
{
    /// <summary>
    /// 单个 Pawn 的温度情境滞回状态（纯数据）。
    /// <c>Normal</c> 在这里表示“无温度情境”。
    /// </summary>
    public struct TemperatureContextState
    {
        public bool Initialized;
        public GearContext Active;
        public GearContext Pending;
        public int PendingSinceTick;
        public int LastTouchTick;
    }

    /// <summary>
    /// 温度情境判定与滞回状态机（纯逻辑，不依赖 RimWorld 运行时，便于单测）。
    ///
    /// 设计口径：
    /// - 判据使用「不含当前衣物」的固有舒适区间（与穿着无关），避免穿上保暖/散热衣物后
    ///   舒适区间被拉宽、情境立刻翻回，再脱掉又翻回的换装死循环；
    /// - 进入与退出对称滞回：目标情境需连续保持 <see cref="TempSustainTicks"/> 才切换，
    ///   不再“进入要 42 秒、退出立刻生效”，避免在门槛附近或进出室内时来回切档案。
    /// </summary>
    public static class GearContextCore
    {
        /// <summary>温度情境切换所需的最短持续时间（2500 tick ≈ 42 秒）。</summary>
        public const int TempSustainTicks = 2500;

        /// <summary>thingIDNumber 复用防御窗口（6000 tick ≈ 100 秒）。</summary>
        public const int IdReuseGuardWindow = 6000;

        /// <summary>超出舒适区间多少度才开始计入寒冷/炎热情境（℃）。</summary>
        public const float TempDangerMargin = 5f;

        /// <summary>按环境温度与固有舒适区间给出期望的温度情境；舒适区间附近返回 Normal。</summary>
        public static GearContext DesiredTemperatureContext(float ambientTemp, float baseComfortMin,
            float baseComfortMax)
        {
            if (ambientTemp < baseComfortMin - TempDangerMargin) return GearContext.Cold;
            if (ambientTemp > baseComfortMax + TempDangerMargin) return GearContext.Hot;
            return GearContext.Normal;
        }

        /// <summary>
        /// 推进单个 Pawn 的温度情境状态机。
        /// 目标情境变化会重置计时；连续保持满 <see cref="TempSustainTicks"/> 后 Active 才切换到目标。
        /// 状态过期（长时间未访问，可能 ID 被复用）时按全新 Pawn 重新开始计时。
        /// </summary>
        public static TemperatureContextState Advance(TemperatureContextState state, GearContext desired, int tick)
        {
            if (!state.Initialized
                || tick - state.LastTouchTick > IdReuseGuardWindow + TempSustainTicks)
            {
                state = new TemperatureContextState
                {
                    Initialized = true,
                    Active = GearContext.Normal,
                    Pending = desired,
                    PendingSinceTick = tick,
                    LastTouchTick = tick
                };
                return state;
            }

            state.LastTouchTick = tick;
            if (state.Pending != desired)
            {
                state.Pending = desired;
                state.PendingSinceTick = tick;
            }
            else if (state.Active != desired && tick - state.PendingSinceTick >= TempSustainTicks)
            {
                state.Active = desired;
            }
            return state;
        }
    }
}