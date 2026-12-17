using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using AutoEverything.AutoWork;
using AutoEverything.AutoMarkPawn;
using AutoEverything.AutoCarry;
using AutoEverything.AutoDrugPolicy;
using AutoEverything.AutoEquip;
using AutoEverything.RoleEvaluation;

namespace AutoEverything.Core
{
    /// <summary>
    /// 全局自动执行器：事件驱动工作重配、周期触发人员评级、事件驱动高价值标记扫描、周期触发自动携带。
    ///
    /// 设计模式：静态门控模式，
    /// 由 Harmony TickManager.DoSingleTick Postfix 每 tick 调用 TryTick()，内部静态门控每 60 tick 检查一次。
    /// 不再依赖 Pawn 上的 ThingComp（CompGearManager 已移除，避免与其他装备管理类 MOD 冲突）；
    /// 也不再注入 GameComponent（组件随存档持久化，卸载 MOD 后旧存档依赖残留类型）——
    /// 旧存档中残留的 AutoEverythingGameComponent 仍会调用本方法，60 tick 门控保证幂等。
    ///
    /// 触发条件：
    /// - 工作重配（事件 + 周期）：殖民者数量变化时标记待触发；ITab 勾选时立即触发（弹消息框）；
    ///   每 3600 tick（约 1 分钟）周期触发一次，避免长期无人员变动时分配过时
    ///   工作重配需战斗过滤：SetPriority 会取消当前 Job，战斗中执行可能打断手术
    /// - 评级（周期 + 事件）：每 3000 tick 周期触发；殖民者数量增加时立即触发
    ///   周期/事件触发仅更新 Nick 前缀（评级变化时），不重排殖民者栏——避免覆盖玩家手动排序；
    ///   玩家主动触发（ITab 勾选/点排序按钮）才按默认排序重排；
    ///   若开启了殖民者栏角色分组则不重排（只置脏让分组自愈），保留玩家组内拖拽顺序
    /// - 高价值标记（事件 + 殖民者栏绘制）：人类单位数量增加时扫描新增高价值目标并弹消息；
    ///   角色定位图标在殖民者栏固定位置由 Harmony ColonistBarColonistDrawer.DrawColonist Postfix 绘制
    ///   （基于特质组合判定，无评级缓存依赖），无需周期触发
    /// - 自动携带（周期 + ITab 触发）：每 6000 tick（约 100 秒）周期触发；
    ///   ITab 勾选时立即触发。需战斗过滤避免战斗中离开战位；医疗守卫避免打断手术/休养
    /// - 自动装备（周期 + 事件 + ITab 触发）：周期由配置决定（默认 6000 tick）；
    ///   武器/服装生成或销毁时由 Harmony 标记脏标；派发 Equip/Wear/TakeInventory Job，需战斗过滤
    /// - ITab 勾选：玩家在面板勾选时立即触发一次（弹消息框反馈，含完整目标列表）
    ///
    /// 首次初始化守卫：work.lastTick 等 &lt; 0 时设为当前 tick，不触发执行，
    /// 避免存档加载后立即执行造成卡顿。
    ///
    /// 注：AutoFood/AutoDrug 模块已移除（与其他 MOD 冲突），相关 foodDrug 阶段状态与信仰检测逻辑同步删除。
    /// 注：旧 AutoEquipment 模块因“全图贪心 + 跨殖民者扒装”效果不理想已移除；
    /// 新 AutoEquip 模块改为白名单 + 角色分组 + 换装阈值，默认关闭。
    /// </summary>
    internal static class AutoExecutor
    {
        // 周期触发间隔：3000 tick ≈ 50 秒
        private const int ExecuteInterval = 3000;

        // 殖民者数量检查间隔：60 tick ≈ 1 秒
        private const int CheckInterval = 60;

        // 工作重配冷却：2500 tick ≈ 42 秒
        // 殖民者数量变化后延迟触发，避免战斗中连续死亡连锁触发工作重配打断医疗 Job
        private const int ReallocCooldown = 2500;

        // 工作重配周期：由【自动】面板配置（默认 3600 tick ≈ 1 分钟），下限 300 tick 防误设
        private static int WorkExecuteInterval
        {
            get { return Math.Max(300, AESettings.workIntervalTicks); }
        }

        // 自动携带周期：由【自动】面板配置（默认 6000 tick ≈ 100 秒），下限 300 tick 防误设
        private static int CarryExecuteInterval
        {
            get { return Math.Max(300, AESettings.carryIntervalTicks); }
        }

        // 自动装备周期：由【自动】面板配置（默认 6000 tick ≈ 100 秒），下限 1800 tick 防误设
        private static int EquipExecuteInterval
        {
            get { return AESettings.ClampEquipInterval(AESettings.equipIntervalTicks); }
        }

        // 袭击换装窗口内的补齐节奏：5 秒一件，避免凑齐整套要等 100 秒 × 件数
        private const int CombatArmingInterval = 300;

        // 用药方案周期：与评级周期一致（3000 tick ≈ 50 秒）
        // 评级变化才会改变对应政策，复用评级周期避免独立计时
        private const int DrugPolicyInterval = ExecuteInterval;

        // 阶段状态：把 lastTick + pending 打包为 struct，集中管理各自动阶段的状态
        // work：工作重配（事件触发 ReallocCooldown 冷却 + 周期触发 WorkExecuteInterval 间隔，均需战斗过滤）
        // carry：自动携带（周期触发 CarryExecuteInterval 间隔，需战斗过滤）
        // equip：自动装备（周期 + 事件脏标触发，需战斗过滤——Equip/Wear 会取消当前 Job）
        // drugPolicy：用药方案（事件触发 + 周期触发 DrugPolicyInterval 间隔，无战斗过滤——不取消 Job）
        // tier：评级（周期 ExecuteInterval 触发，无 pending——非事件驱动）
        private struct PhaseState
        {
            public int lastTick;
            public bool pending;
        }

        private static PhaseState work = new PhaseState { lastTick = -9999 };
        private static PhaseState carry = new PhaseState { lastTick = -9999 };
        private static PhaseState equip = new PhaseState { lastTick = -9999 };
        private static PhaseState drugPolicy = new PhaseState { lastTick = -9999 };
        private static int lastTierTick = -9999;
        private static int lastCheckTick = -9999;
        // 注：Mark 无周期触发——角色定位图标在殖民者栏固定位置由 Harmony
        // ColonistBarColonistDrawer.DrawColonist Postfix 绘制（调用 RoleIconDef.GetRoleIcons，
        // 基于特质组合判定，无评级缓存依赖）。
        // Mark 触发条件：人类单位数量增加（事件）+ ITab 勾选切换（玩家主动）。

        // 殖民者数量缓存：-1 = 首次只记录不触发（用于工作重配与评级事件检测）
        private static int lastColonistCount = -1;

        // 全人类单位数量缓存：-1 = 首次只记录不触发（用于高价值标记事件检测）
        // 计数覆盖全部人类like 单位（不区分扫描范围），范围过滤由 PawnMarker.IsMarkableTarget 负责
        private static int lastAllHumanlikeCount = -1;

        // 玩家侧战斗信号阻塞的地图集合由 <see cref="CombatGate"/> 持有（ADR 0002）：
        // 由合并扫描写入，手动触发前强制刷新；仅当 AESettings.skipAutoInCombat 开启时生效。

        // 最近一次合并扫描的"地图上是否存在敌对单位"结果（仅自动装备+战斗档案开启时更新）
        private static bool anyHostileSpawned;

        // Mark 扫描复用缓冲区（避免 Tick 路径 new List<>() 触发 GC）
        private static readonly List<Pawn> allMarkedBuffer = new List<Pawn>();
        private static readonly List<Pawn> newlyMarkedBuffer = new List<Pawn>();

        // 错误去重 salt
        private const int WorkErrorSalt = 0xA200;
        private const int TierErrorSalt = 0xA300;
        private const int CarryErrorSalt = 0xA400;
        private const int MarkErrorSalt = 0xA500;
        private const int DrugPolicyErrorSalt = 0xA600;
        private const int EquipErrorSalt = 0xA700;

        /// <summary>
        /// 复位全部运行时静态状态到新进程首次进入游戏时的初值（由 <see cref="RuntimeState"/> 在会话切换时调用）。
        /// 只做字段赋值与集合 Clear，不访问 Verse 运行时对象，测试进程可直接调用。
        /// </summary>
        internal static void ResetRuntimeState()
        {
            work = new PhaseState { lastTick = -9999, pending = false };
            carry = new PhaseState { lastTick = -9999, pending = false };
            equip = new PhaseState { lastTick = -9999, pending = false };
            drugPolicy = new PhaseState { lastTick = -9999, pending = false };
            lastTierTick = -9999;
            lastCheckTick = -9999;
            lastColonistCount = -1;
            lastAllHumanlikeCount = -1;
            CombatGate.Clear();
            anyHostileSpawned = false;
            UiActionQueue.Clear();
            allMarkedBuffer.Clear();
            newlyMarkedBuffer.Clear();
        }

        /// <summary>
        /// 由 <see cref="AutoEverythingGameComponent"/>.Tick 每 tick 调用。
        /// 静态门控：每 60 tick 检查一次殖民者数量变化与周期触发。
        /// </summary>
        public static void TryTick()
        {
            // 会话切换检测/重置必须早于主开关提前返回与 60 tick 门控：
            // 换档后旧局的计时器/计数/缓存不能带入新局，且主开关关闭时同样需要复位
            RuntimeState.EnsureCurrentSession();

            // 旧存档自定义评级迁移（ADR 0003）：必须在会话重置之后、Current.Game 存在时执行；
            // 旧列表清空后本调用立即返回，不产生周期开销
            AESettings.TryMigrateLegacyCustomTiers();

            // 消费 UI 延迟动作（每 tick 最多一个，固定顺序 Tier→Work→Mark→Carry→Equip→DrugPolicy）：
            // 必须在主开关提前返回之前执行，与既有手动触发不受主开关限制的行为保持一致
            ConsumeDeferredUiAction();

            // 主开关（底部【自动】面板）：关闭时所有自动阶段静默跳过
            if (!AESettings.enabled) return;

            int tick = Find.TickManager.TicksGame;

            if (tick - lastCheckTick < CheckInterval) return;
            lastCheckTick = tick;

            // 首次初始化守卫：重阶段按 StaggerOffsetTicks 错位起点（ADR 0002 D5），
            // 避免运行到公倍数 tick 时多个重阶段同帧执行；clamp ≥0 保持"未初始化哨兵为负"的判定语义。
            // 首跑仍不会早于各自的完整周期（tick - lastTick 初始差值 < interval）。
            if (work.lastTick < 0)
            {
                work.lastTick = Math.Max(0, tick - SchedulerRules.StaggerOffsetTicks(WorkExecuteInterval, 0, 3));
                equip.lastTick = Math.Max(0, tick - SchedulerRules.StaggerOffsetTicks(EquipExecuteInterval, 1, 3));
                carry.lastTick = Math.Max(0, tick - SchedulerRules.StaggerOffsetTicks(CarryExecuteInterval, 2, 3));
                drugPolicy.lastTick = tick;
                lastTierTick = tick;
                lastColonistCount = PawnsFinder.AllMaps_FreeColonists.Count;
                lastAllHumanlikeCount = SweepWorldSignals(false, false);
                return;
            }

            // 殖民者数量变化检测前置：仅取殖民者列表计数（不遍历全图），用于判定是否需要战斗信号
            int currentCount = PawnsFinder.AllMaps_FreeColonists.Count;
            bool colonistIncreased = currentCount > lastColonistCount;

            // 信号需求惰性计算：无待判定阶段时不计算玩家侧战斗信号与敌对存在标志
            bool needHostileSignal = AESettings.autoEquipEnabled && AESettings.equipCombatProfileEnabled;
            bool needCombatSignal = needHostileSignal
                || (work.pending && tick - work.lastTick >= ReallocCooldown)
                || tick - work.lastTick >= WorkExecuteInterval
                || tick - carry.lastTick >= CarryExecuteInterval
                || (AESettings.autoEquipEnabled
                    && (equip.pending || EquipAllocator.IsDirty
                        || tick - equip.lastTick >= EquipExecuteInterval
                        || tick - equip.lastTick >= CombatArmingInterval))
                || (colonistIncreased
                    && (tick - work.lastTick >= ReallocCooldown || AESettings.autoEquipEnabled));

            // 合并扫描（ADR 0002）：本检查周期仅遍历一次 AllPawnsSpawned，
            // 同时产出人类like 计数、玩家侧战斗信号（按地图）与敌对存在标志
            int currentHumanlikeCount = SweepWorldSignals(needCombatSignal, needHostileSignal);

            // 殖民者数量变化检测（驱动工作重配与评级）
            if (currentCount != lastColonistCount)
            {
                bool isIncrease = currentCount > lastColonistCount;
                lastColonistCount = currentCount;
                if (isIncrease)
                {
                    // 评级立即触发：Nick 前缀更新（仅编辑 Nick 不取消 Job，安全）
                    ExecuteTier(tick, showMessage: false);
                    // 用药方案立即触发：新增殖民者需分配对应评级政策
                    // 不需战斗过滤——分配 DrugPolicy 不取消 Job
                    drugPolicy.pending = true;
                    // 新增殖民者需要装备，标记待触发；实际执行仍需战斗过滤
                    equip.pending = true;
                }
                work.pending = true;
            }

            // 全人类单位数量变化检测（驱动高价值标记扫描）
            // 范围比殖民者广：包含奴隶/囚犯/敌对/中立/野生，任一新增都可能引入新高价值目标
            if (currentHumanlikeCount != lastAllHumanlikeCount)
            {
                bool isHumanlikeIncrease = currentHumanlikeCount > lastAllHumanlikeCount;
                lastAllHumanlikeCount = currentHumanlikeCount;
                if (isHumanlikeIncrease && AESettings.autoMarkPawn)
                {
                    // 新增人类单位：扫描并通知新发现的高价值目标
                    // resetTracking=false：仅通知首次出现的高价值目标，已通知过的不再重复弹消息
                    ExecuteMark(tick, showMessage: true, resetTracking: false);
                }
            }

            // 战斗档案（默认关闭）：每 60 tick 汇报一次"地图上是否有敌对单位"（信号来自同一次合并扫描）
            if (needHostileSignal)
                EquipAllocator.NotifyRaidState(anyHostileSpawned, tick);
            else
                EquipAllocator.NotifyRaidState(false, tick);

            bool combatArming = EquipAllocator.CombatArmingActive;

            // 重阶段到期与逾期量（ADR 0002 D5）：到期阶段逾期量至少为 1，未到期为 -1
            int workElapsed = tick - work.lastTick;
            int workOverdue = -1;
            if (work.pending && workElapsed >= ReallocCooldown)
                workOverdue = Math.Max(1, workElapsed - ReallocCooldown);
            if (workElapsed >= WorkExecuteInterval)
                workOverdue = Math.Max(workOverdue, Math.Max(1, workElapsed - WorkExecuteInterval));

            int equipOverdue = -1;
            if (AESettings.autoEquipEnabled)
            {
                int equipElapsed = tick - equip.lastTick;
                if (equip.pending || EquipAllocator.IsDirty)
                    equipOverdue = Math.Max(1, equipElapsed);
                int equipInterval = combatArming ? CombatArmingInterval : EquipExecuteInterval;
                if (equipElapsed >= equipInterval)
                    equipOverdue = Math.Max(equipOverdue, Math.Max(1, equipElapsed - equipInterval));
            }

            int carryElapsed = tick - carry.lastTick;
            int carryOverdue = carryElapsed >= CarryExecuteInterval
                ? Math.Max(1, carryElapsed - CarryExecuteInterval)
                : -1;

            // 战斗阻塞（ADR 0002）：仅全部地图被阻塞时暂停重阶段（部分阻塞由分配器按地图跳过）；
            // 未执行的阶段保持到期状态，解除后立即补跑；袭击换装窗口（默认关闭）例外放行装备
            if (AllMapsCombatBlocked())
            {
                workOverdue = -1;
                carryOverdue = -1;
                if (!combatArming) equipOverdue = -1;
            }

            // 每检查周期最多执行一个重阶段：逾期最大者优先，并列按 work → equip → carry
            int heavyPhase = SchedulerRules.SelectHeavyPhase(workOverdue, equipOverdue, carryOverdue);
            if (heavyPhase == 0)
            {
                work.pending = false;
                ExecuteWork(tick, showMessage: false);
            }
            else if (heavyPhase == 1)
            {
                ExecuteEquip(tick, showMessage: false);
            }
            else if (heavyPhase == 2)
            {
                ExecuteCarry(tick, showMessage: false);
            }

            // 周期触发：仅评级（Mark 无周期——Postfix 每帧自检）
            if (tick - lastTierTick >= ExecuteInterval)
                ExecuteTier(tick, showMessage: false);

            // 用药方案触发：事件待触发 或 周期触发
            // 不需战斗过滤——分配 DrugPolicy 不会取消 Job，可在战斗中安全执行
            // 设计意图：评级变化时立即重分配政策，让殖民者尽快获得对应评级药品配置
            if (drugPolicy.pending || tick - drugPolicy.lastTick >= DrugPolicyInterval)
                ExecuteDrugPolicy(tick, showMessage: false);
        }

        /// <summary>
        /// 消费一个 UI 延迟动作并分发到对应手动触发入口（由 <see cref="TryTick"/> 每 tick 调用一次）。
        /// 队列为空时直接返回；TryDequeue 已保证固定优先级与去重。
        /// </summary>
        private static void ConsumeDeferredUiAction()
        {
            UiAutoAction action;
            if (!UiActionQueue.TryDequeue(out action)) return;
            switch (action)
            {
                case UiAutoAction.Tier:
                    TriggerTierNow();
                    break;
                case UiAutoAction.Work:
                    TriggerWorkNow();
                    break;
                case UiAutoAction.Mark:
                    TriggerMarkNow();
                    break;
                case UiAutoAction.Carry:
                    TriggerCarryNow();
                    break;
                case UiAutoAction.Equip:
                    TriggerEquipNow();
                    break;
                case UiAutoAction.DrugPolicy:
                    TriggerDrugPolicyNow();
                    break;
            }
        }

        /// <summary>
        /// ITab 勾选时调用：立即执行工作重配并弹消息框。
        /// 与携带/装备一致受战斗暂停约束：先刷新战斗信号，全部地图被阻塞时弹提示并拒绝执行，
        /// 避免 SetPriority 取消医疗/战斗中的 Job；部分阻塞时只处理未阻塞地图。
        /// </summary>
        public static void TriggerWorkNow()
        {
            RefreshCombatSignals();
            if (AllMapsCombatBlocked())
            {
                Messages.Message("AE_AutoWork_SkippedInCombat".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }
            ExecuteWork(Find.TickManager.TicksGame, showMessage: true);
        }

        /// <summary>
        /// ITab 勾选时调用：立即执行人员评级并弹消息框。
        /// </summary>
        public static void TriggerTierNow()
        {
            ExecuteTier(Find.TickManager.TicksGame, showMessage: true);
        }

        /// <summary>
        /// ITab 勾选切换时调用：立即执行全局重扫描并弹消息框。
        /// resetTracking=true：清空已通知集合，所有当前高价值单位都视为"新发现"并列入消息。
        /// 注：取消勾选（autoMarkPawn=false）也会调用本方法——ExecuteMark 检测开关后静默返回，
        /// 星标由 Harmony Postfix 实时检查开关自动停止绘制。
        /// </summary>
        public static void TriggerMarkNow()
        {
            ExecuteMark(Find.TickManager.TicksGame, showMessage: true, resetTracking: true);
        }

        /// <summary>
        /// ITab 勾选时调用：立即执行自动携带分配并弹消息框。
        /// 注：手动触发也受战斗过滤约束——战斗中派发 TakeInventory Job 会让殖民者离开战位导致伤亡。
        /// 若战斗中调用，弹提示消息但不执行分配。
        /// </summary>
        public static void TriggerCarryNow()
        {
            RefreshCombatSignals();
            if (AllMapsCombatBlocked())
            {
                Messages.Message("AE_AutoCarry_SkippedInCombat".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }
            ExecuteCarry(Find.TickManager.TicksGame, showMessage: true);
        }

        /// <summary>
        /// ITab 勾选时调用：立即执行自动装备并弹消息框。
        /// 与自动携带一致，战斗中跳过，避免殖民者离开战位。
        /// </summary>
        public static void TriggerEquipNow()
        {
            RefreshCombatSignals();
            if (AllMapsCombatBlocked())
            {
                Messages.Message("AE_AutoEquip_SkippedInCombat".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }
            ExecuteEquip(Find.TickManager.TicksGame, showMessage: true);
        }

        /// <summary>
        /// ITab 勾选时调用：立即执行用药方案分配并弹消息框。
        /// 不需战斗过滤——分配 DrugPolicy 不取消 Job。
        /// </summary>
        public static void TriggerDrugPolicyNow()
        {
            ExecuteDrugPolicy(Find.TickManager.TicksGame, showMessage: true);
        }

        private static void ExecuteWork(int tick, bool showMessage)
        {
            work.lastTick = tick;
            if (!AESettings.autoWorkEnabled) return;

            try
            {
                int n = WorkAllocator.ReallocateAll();
                AEDebug.Log(() => $"[AutoExecutor] 工作自动配置: {n} 个殖民者 (tick={tick})");
                if (showMessage)
                    Messages.Message("AE_GlobalWorkReallocateResult".Translate(n), MessageTypeDefOf.TaskCompletion);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 工作自动配置失败: " + ex.Message, WorkErrorSalt);
            }
        }

        private static void ExecuteTier(int tick, bool showMessage)
        {
            lastTierTick = tick;
            if (!AESettings.autoTierTag) return;

            try
            {
                // 周期/事件触发(showMessage=false)：仅更新 Nick 前缀，不重排殖民者栏
                // ——避免每 3000 tick 覆盖玩家手动调整的殖民者栏顺序
                // 玩家主动触发(showMessage=true，ITab 勾选)：调 ApplyTierTagsWithDefaultSort 重排
                int n = showMessage
                    ? AESettings.ApplyTierTagsWithDefaultSort()
                    : AESettings.ApplyTierTagsToAllPawns();
                AEDebug.Log(() => $"[AutoExecutor] 人员自动评级: {n} 个殖民者 (tick={tick}, sort={showMessage})");
                if (showMessage)
                    Messages.Message("AE_TierTag_ApplyResult".Translate(n), MessageTypeDefOf.TaskCompletion);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 人员自动评级失败: " + ex.Message, TierErrorSalt);
            }
        }

        private static void ExecuteMark(int tick, bool showMessage, bool resetTracking)
        {
            // 取消勾选（autoMarkPawn=false）：静默返回。
            // 星标由 Harmony Postfix 实时检查开关自动停止绘制；notifiedMarkedIds 在下次勾选时由 resetTracking=true 清空。
            if (!AESettings.autoMarkPawn) return;

            try
            {
                // 扫描所有地图的高价值单位，更新 notifiedMarkedIds 跟踪集合
                // resetTracking=true 时清空跟踪集合，所有当前高价值单位都视为"新发现"
                PawnMarker.ScanAndMark(allMarkedBuffer, newlyMarkedBuffer, resetTracking);

                if (showMessage && AESettings.markNotifyMessage)
                {
                    if (resetTracking)
                    {
                        // ITab 勾选切换（玩家主动触发）：始终弹消息，列出当前所有高价值单位
                        string msg = PawnMarker.FormatMessage(allMarkedBuffer, "AE_AutoMarkPawn_FullScan");
                        Messages.Message(msg, MessageTypeDefOf.TaskCompletion);
                    }
                    else if (newlyMarkedBuffer.Count > 0)
                    {
                        // 人员变动触发：仅当有新发现的高价值目标时弹消息（避免无新高价值时刷屏）
                        string msg = PawnMarker.FormatMessage(newlyMarkedBuffer, "AE_AutoMarkPawn_NewFound");
                        Messages.Message(msg, MessageTypeDefOf.TaskCompletion);
                    }
                }

                if (AEDebug.IsActive)
                {
                    int allCount = allMarkedBuffer.Count;
                    int newCount = newlyMarkedBuffer.Count;
                    AEDebug.Log(() => $"[AutoExecutor] 高价值标记扫描: 全部={allCount} 新增={newCount} (tick={tick}, reset={resetTracking})");
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 高价值标记扫描失败: " + ex.Message, MarkErrorSalt);
            }
        }

        private static void ExecuteCarry(int tick, bool showMessage)
        {
            carry.lastTick = tick;
            if (!AESettings.autoCarryEnabled) return;

            try
            {
                int n = CarryAllocator.ReallocateAll();
                AEDebug.Log(() => $"[AutoExecutor] 自动携带分配: {n} 个殖民者 (tick={tick})");
                if (showMessage)
                    Messages.Message("AE_AutoCarry_Result".Translate(n), MessageTypeDefOf.TaskCompletion);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 自动携带分配失败: " + ex.Message, CarryErrorSalt);
            }
        }

        private static void ExecuteEquip(int tick, bool showMessage)
        {
            equip.lastTick = tick;
            equip.pending = false;
            // 周期路径只在开关开启时被调用；手动“立即装备”允许在开关关闭时预览/执行一次
            if (!AESettings.autoEquipEnabled && !showMessage) return;

            try
            {
                int n = EquipAllocator.ReallocateAll(showMessage, showMessage);
                AEDebug.Log(() => $"[AutoExecutor] 自动装备: {n} 个殖民者 (tick={tick})");
                if (showMessage)
                {
                    // 手动触发时逐条输出具体变更，便于玩家确认谁换了什么；
                    // 消息框只附带前 3 条摘要（超出提示总条数），避免超长刷屏（S1 UI 交互）
                    IReadOnlyList<string> details = EquipAllocator.LastDetails;
                    if (details.Count == 0)
                    {
                        Log.Message("[AutoEverything] 立即装备：本轮无变更");
                        Messages.Message("AE_AutoEquip_Result".Translate(n), MessageTypeDefOf.TaskCompletion);
                    }
                    else
                    {
                        for (int i = 0; i < details.Count; i++)
                            Log.Message("[AutoEverything] 立即装备：" + details[i]);
                        int shown = Math.Min(3, details.Count);
                        string preview = details[0];
                        for (int i = 1; i < shown; i++)
                            preview += "\n" + details[i];
                        if (details.Count > shown)
                            preview += "\n" + "AE_AutoEquip_ResultDetailsMore".Translate(details.Count);
                        Messages.Message("AE_AutoEquip_ResultDetails".Translate(n, preview),
                            MessageTypeDefOf.TaskCompletion);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 自动装备失败: " + ex.Message, EquipErrorSalt);
            }
        }

        private static void ExecuteDrugPolicy(int tick, bool showMessage)
        {
            drugPolicy.lastTick = tick;
            drugPolicy.pending = false;
            if (!AESettings.autoDrugPolicyEnabled) return;

            try
            {
                int n = AutoDrugPolicyManager.ReassignAll();
                AEDebug.Log(() => $"[AutoExecutor] 用药方案分配: {n} 个殖民者变更政策 (tick={tick})");
                if (showMessage)
                    Messages.Message("AE_AutoDrugPolicy_Result".Translate(n), MessageTypeDefOf.TaskCompletion);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 用药方案分配失败: " + ex.Message, DrugPolicyErrorSalt);
            }
        }

        /// <summary>
        /// 该地图当前是否因玩家侧战斗信号被阻塞（ADR 0002；仅 skipAutoInCombat 开启时生效）。
        /// </summary>
        public static bool IsMapCombatBlocked(Map map)
        {
            return CombatGate.IsBlocked(map);
        }

        /// <summary>
        /// 当前是否存在地图且全部地图都被战斗阻塞（ADR 0002 C4）：
        /// skipAutoInCombat 关闭或无地图时返回 false；部分阻塞返回 false（由分配器按地图跳过）。
        /// </summary>
        private static bool AllMapsCombatBlocked()
        {
            if (!AESettings.skipAutoInCombat) return false;
            List<Map> maps = Find.Maps;
            if (maps == null || maps.Count == 0) return false;
            bool anyMap = false;
            for (int i = 0; i < maps.Count; i++)
            {
                Map map = maps[i];
                if (map == null) continue;
                anyMap = true;
                if (!CombatGate.IsBlocked(map)) return false;
            }
            return anyMap;
        }

        /// <summary>
        /// 手动触发前强制刷新玩家侧战斗信号（ADR 0002）：同步一次全图扫描，只更新 CombatGate，
        /// 不修改敌对存在标志与人类like 计数缓存。
        /// </summary>
        private static void RefreshCombatSignals()
        {
            SweepWorldSignals(true, false);
        }

        /// <summary>
        /// 合并扫描（ADR 0002 D4）：单次遍历全部地图的已生成 Pawn，同时产出
        /// - 可管理人类like 数量（高价值标记人员变动检测）；
        /// - 玩家侧战斗信号 → blockedMaps（仅 skipAutoInCombat 开启且 needCombatSignal 时重算）；
        /// - 地图上是否存在敌对单位 → anyHostileSpawned（仅 needHostileSignal 时更新）。
        /// 玩家侧战斗信号判定与 ContextDetector 一致：只统计玩家阵营人类like，
        /// 已征召或执行非狩猎 alwaysShowWeapon Job 才阻塞所在地图。
        /// </summary>
        private static int SweepWorldSignals(bool needCombatSignal, bool needHostileSignal)
        {
            bool scanCombat = needCombatSignal && AESettings.skipAutoInCombat;
            if (scanCombat || !AESettings.skipAutoInCombat)
                CombatGate.Clear();

            int humanlikeCount = 0;
            bool hostileFound = false;
            Faction playerFaction = Faction.OfPlayer;
            List<Map> maps = Find.Maps;
            if (maps != null)
            {
                for (int m = 0; m < maps.Count; m++)
                {
                    Map map = maps[m];
                    if (map == null || map.mapPawns == null) continue;

                    IReadOnlyList<Pawn> allPawns = map.mapPawns.AllPawnsSpawned;
                    bool mapBlocked = false;
                    for (int i = 0; i < allPawns.Count; i++)
                    {
                        Pawn p = allPawns[i];
                        if (p == null) continue;

                        if (!p.Dead && PawnSuitabilityChecker.CanManageGear(p))
                            humanlikeCount++;

                        if (scanCombat && !mapBlocked && !p.Dead && !p.Downed
                            && p.Faction == playerFaction && p.RaceProps.Humanlike)
                        {
                            Job job = p.CurJob;
                            bool alwaysShowWeapon = job != null && job.def != null && job.def.alwaysShowWeapon;
                            bool isHunting = ContextDetector.IsHunting(p);
                            if (CombatSignalRules.IsCombatJob(alwaysShowWeapon, isHunting, p.Drafted))
                                mapBlocked = true;
                        }

                        if (needHostileSignal && !hostileFound && !p.Dead && !p.Downed
                            && p.HostileTo(playerFaction))
                            hostileFound = true;
                    }

                    if (mapBlocked) CombatGate.Add(map);
                }
            }

            if (needHostileSignal) anyHostileSpawned = hostileFound;
            return humanlikeCount;
        }
    }
}
