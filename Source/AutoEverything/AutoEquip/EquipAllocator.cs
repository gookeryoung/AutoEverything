using System;
using System.Collections.Generic;
using AutoEverything.Core;
using AutoEverything.RoleEvaluation;
using RimWorld;
using Verse;
using Verse.AI;

namespace AutoEverything.AutoEquip
{
    /// <summary>
    /// 自动装备分配器：扫描地图上的可用武器/服装，为每个殖民者挑选并派发一个装备 Job。
    ///
    /// 安全边界：
    /// - 只取地图上已生成、未禁用、未被预留的物品，不扒其他殖民者身上的装备；
    /// - 每个 Pawn 每轮最多派发一个 Job，避免互相覆盖；
    /// - 战斗、医疗、仪式、睡眠、玩家强制 Job 等状态直接跳过；
    /// - 战斗过滤按地图阻塞（ADR 0002）：收集候选与 Pawn 时跳过 <see cref="CombatGate.IsBlocked"/> 的地图。
    /// </summary>
    public static class EquipAllocator
    {
        private const int ErrorSalt = 0xA940;

        private static readonly List<ThingWithComps> WeaponCandidates = new List<ThingWithComps>();
        private static readonly List<Apparel> ApparelCandidates = new List<Apparel>();
        private static readonly List<Pawn> PawnBuffer = new List<Pawn>();
        private static readonly List<Apparel> ConflictBuffer = new List<Apparel>();
        private static readonly List<ThingDef> InventoryDefBuffer = new List<ThingDef>();
        private static readonly List<string> DetailLines = new List<string>();
        private static readonly Comparison<Pawn> PawnTierComparison = ComparePawnTier;

        /// <summary>
        /// 复位运行时状态：换档/读档/新开局时由 <see cref="RuntimeState"/> 调用。
        /// 档案字典按 thingIDNumber 键，旧局的冷却/换装次数/当前档案不能带入新局。
        /// </summary>
        internal static void ResetRuntimeState()
        {
            IsDirty = false;
            detailCollecting = false;
            DetailLines.Clear();
            raidActive = false;
            lastHostileTick = -99999;
            CombatArmingActive = false;
            LastProfileSwitchTick.Clear();
            CombatSwitchCount.Clear();
            ActiveProfile.Clear();
        }

        /// <summary>本轮是否收集逐条变更说明（手动“立即装备”或调试日志开启时为 true）。</summary>
        private static bool detailCollecting;

        public static volatile bool IsDirty;

        /// <summary>最近一次 ReallocateAll 的逐条变更说明（“殖民者 + 做了什么”），便于玩家查看。</summary>
        public static IReadOnlyList<string> LastDetails { get { return DetailLines; } }

        /// <summary>物品生成/销毁时由 Harmony 调用，标记下一轮需要重算。</summary>
        public static void MarkDirty(Thing thing)
        {
            if (!AESettings.autoEquipEnabled || thing == null || thing.def == null) return;
            if (thing.def.IsWeapon || thing.def.IsApparel) IsDirty = true;
        }

        /// <summary>
        /// 返回本轮实际派发 Job 的 Pawn 数量。
        /// collectDetails=true 时把每个 Pawn 的具体变更（换了什么、从什么换成什么）写入 LastDetails。
        /// </summary>
        public static int ReallocateAll(bool force = false, bool collectDetails = false)
        {
            IsDirty = false;
            DetailLines.Clear();
            detailCollecting = collectDetails;
            if (!AESettings.autoEquipEnabled && !force) return 0;
            if (Find.Maps == null || Find.Maps.Count == 0) return 0;

            try
            {
                CollectCandidates();
                CollectPawns();
                if (PawnBuffer.Count == 0) return 0;

                ApparelScorer.BeginRound();
                PawnBuffer.Sort(PawnTierComparison);

                int dispatched = 0;
                bool apparelOnly = !force && CombatArmingActive;
                for (int i = 0; i < PawnBuffer.Count; i++)
                {
                    Pawn pawn = PawnBuffer[i];
                    if (apparelOnly && !CanArmForCombat(pawn)) continue;
                    // 单 Pawn 异常隔离：一个殖民者出错不影响本轮其他殖民者
                    try
                    {
                        if (TryEquipPawn(pawn, apparelOnly)) dispatched++;
                    }
                    catch (Exception ex)
                    {
                        Log.ErrorOnce("[AutoEverything] 自动装备单 Pawn 处理失败(" + pawn.LabelShort + "): " + ex,
                            EquipErrorId(pawn.thingIDNumber + 1));
                    }
                }

                if (dispatched > 0 && AEDebug.IsActive)
                    AEDebug.Log(() => "[EquipAllocator] 本轮派发装备 Job: " + dispatched);
                return dispatched;
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 自动装备分配失败: " + ex,
                    EquipErrorId(0));
                return 0;
            }
        }

        private static int EquipErrorId(int salt)
        {
            return ErrorSalt + salt;
        }

        private static void CollectCandidates()
        {
            WeaponCandidates.Clear();
            ApparelCandidates.Clear();

            List<Map> maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                Map map = maps[m];
                if (map == null) continue;
                // 按地图战斗阻塞（ADR 0002）：被阻塞地图不收集装备候选，也不派发
                if (CombatGate.IsBlocked(map)) continue;

                List<Thing> weapons = map.listerThings.ThingsInGroup(ThingRequestGroup.Weapon);
                if (weapons != null)
                {
                    for (int i = 0; i < weapons.Count; i++)
                    {
                        ThingWithComps weapon = weapons[i] as ThingWithComps;
                        if (weapon != null && weapon.def != null && weapon.def.IsWeapon)
                            WeaponCandidates.Add(weapon);
                    }
                }

                List<Thing> apparel = map.listerThings.ThingsInGroup(ThingRequestGroup.Apparel);
                if (apparel != null)
                {
                    for (int i = 0; i < apparel.Count; i++)
                    {
                        Apparel item = apparel[i] as Apparel;
                        if (item != null && item.def != null && item.def.IsApparel)
                            ApparelCandidates.Add(item);
                    }
                }
            }
        }

        private static void CollectPawns()
        {
            PawnBuffer.Clear();
            List<Pawn> colonists = PawnsFinder.AllMaps_FreeColonistsSpawned;
            if (colonists == null) return;

            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                if (ShouldSkipPawn(pawn)) continue;
                PawnBuffer.Add(pawn);
            }
        }

        private static int ComparePawnTier(Pawn a, Pawn b)
        {
            int tierA = (int)CombatEvaluator.GetCombatTier(a);
            int tierB = (int)CombatEvaluator.GetCombatTier(b);
            return tierB.CompareTo(tierA);
        }

        private static bool ShouldSkipPawn(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map == null) return true;
            // 按地图战斗阻塞（ADR 0002）：被阻塞地图暂停装备派发
            if (CombatGate.IsBlocked(pawn.Map)) return true;
            if (!PawnSuitabilityChecker.CanManageGear(pawn)) return true;
            if (!pawn.IsColonist) return true;
            // 难民/逃兵等任务临时成员离开时会带走装备，默认不为他们派发任何 Job
            if (EquipPolicy.ShouldSkipQuestLodger(
                QuestUtility.IsQuestLodger(pawn), AESettings.equipAllowQuestLodgers)) return true;
            // 奴隶/囚犯本轮不纳入（D6）：其着装通常由玩家政策或囚犯管理单独负责
            if (pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony) return true;
            if (DLCCompat.IsGhoul(pawn)) return true;
            if (pawn.Drafted || pawn.Downed || pawn.InMentalState) return true;
            if (pawn.DevelopmentalStage != DevelopmentalStage.Adult) return true;
            if (PawnJobGuard.ShouldSkipForMedical(pawn)) return true;
            // 仪式/聚会/商队组建：TryTakeOrderedJob 会中断当前 Job
            if (PawnJobGuard.IsInRitualOrGathering(pawn)) return true;
            // 睡眠/冥想/死眠/实体研究/玩家强制 Job：不打断
            if (PawnJobGuard.IsDoingProtectedActivity(pawn)) return true;
            // 已有装备/穿戴/取物 Job 时不再派发：否则武器掉落触发的重算会反复打断同一个 Job，
            // 表现为殖民者来回跑动、重复装备。
            if (HasPendingGearJob(pawn)) return true;
            if (pawn.jobs != null && pawn.jobs.curDriver != null && pawn.jobs.curDriver.asleep) return true;
            return false;
        }

        private static bool HasPendingGearJob(Pawn pawn)
        {
            if (pawn == null || pawn.jobs == null) return false;
            if (IsGearJob(pawn.jobs.curJob)) return true;

            JobQueue queue = pawn.jobs.jobQueue;
            if (queue == null) return false;
            for (int i = 0; i < queue.Count; i++)
            {
                QueuedJob queued = queue[i];
                if (queued != null && IsGearJob(queued.job)) return true;
            }
            return false;
        }

        private static bool IsGearJob(Job job)
        {
            if (job == null || job.def == null) return false;
            return job.def == JobDefOf.Equip
                || job.def == JobDefOf.Wear
                || job.def == JobDefOf.TakeInventory;
        }

        // ===== 战斗/工作双档案（默认关闭）=====

        private const int ProfileSwitchCooldownTicks = 2500;
        private const int CombatSwapMinImprovementPct = 15;
        private const int MaxCombatSwitchesPerRaid = 2;
        private const float HostileSafeRadius = 15f;

        private static bool raidActive;
        private static int lastHostileTick = -99999;
        private static readonly Dictionary<int, int> LastProfileSwitchTick = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> CombatSwitchCount = new Dictionary<int, int>();
        private static readonly Dictionary<int, ApparelProfile> ActiveProfile =
            new Dictionary<int, ApparelProfile>();

        /// <summary>当前是否处于"袭击中、允许在征召前自动换战斗护甲"的窗口。</summary>
        public static bool CombatArmingActive { get; private set; }

        /// <summary>由 AutoExecutor 每 60 tick 汇报一次"地图上是否存在敌对单位"。</summary>
        public static void NotifyRaidState(bool active, int tick)
        {
            if (active)
            {
                if (!raidActive) CombatSwitchCount.Clear();
                lastHostileTick = tick;
            }
            raidActive = active;
            CombatArmingActive = active && AESettings.equipCombatProfileEnabled;
        }

        /// <summary>
        /// 该 Pawn 此刻是否可以安全地进入战斗档案：
        /// 未被征召、附近没有敌人、本轮袭击换装预算未用完。
        /// </summary>
        private static bool CanArmForCombat(Pawn pawn)
        {
            if (!CombatArmingActive || pawn.Drafted) return false;
            int id = pawn.thingIDNumber;
            ApparelProfile stored;
            bool hasStored = ActiveProfile.TryGetValue(id, out stored);
            int count;
            CombatSwitchCount.TryGetValue(id, out count);
            if (!EquipPolicy.CanUseCombatProfile(hasStored, (int)stored, (int)ApparelProfile.Combat,
                    count, MaxCombatSwitchesPerRaid)) return false;
            return !AnyHostileNear(pawn, HostileSafeRadius);
        }

        private static bool AnyHostileNear(Pawn pawn, float radius)
        {
            Map map = pawn.Map;
            if (map == null || map.mapPawns == null) return true;
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            float radiusSquared = radius * radius;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn other = all[i];
                if (other == null || other.Dead || other.Downed) continue;
                if (!other.HostileTo(Faction.OfPlayer)) continue;
                if (other.Position.DistanceToSquared(pawn.Position) <= radiusSquared) return true;
            }
            return false;
        }

        /// <summary>
        /// 档案切换滞回：同一 Pawn 两次档案切换间隔至少 2500 tick，
        /// 对所有档案（工作/严寒/酷暑/战斗）一律生效，避免档案反复横跳带动换装。
        /// </summary>
        private static bool CanUseProfile(Pawn pawn, ApparelProfile profile, int tick)
        {
            ApparelProfile stored;
            if (!ActiveProfile.TryGetValue(pawn.thingIDNumber, out stored) || stored == profile) return true;
            int last;
            if (LastProfileSwitchTick.TryGetValue(pawn.thingIDNumber, out last)
                && tick - last < ProfileSwitchCooldownTicks) return false;
            return true;
        }

        private static void NotifyProfileUsed(Pawn pawn, ApparelProfile profile, int tick)
        {
            int id = pawn.thingIDNumber;
            ApparelProfile stored;
            bool hasStored = ActiveProfile.TryGetValue(id, out stored);
            if (hasStored && stored != profile)
                LastProfileSwitchTick[id] = tick;
            ActiveProfile[id] = profile;

            if (profile != ApparelProfile.Combat) return;
            // 只有切入战斗档案才消耗预算；同一战斗档案内多件护甲/服装逐件补齐不重复计数
            if (!EquipPolicy.CountsAsCombatSwitch(hasStored, (int)stored, (int)ApparelProfile.Combat)) return;
            int count;
            CombatSwitchCount.TryGetValue(id, out count);
            CombatSwitchCount[id] = count + 1;
        }

        private static bool TryEquipPawn(Pawn pawn, bool apparelOnly)
        {
            if (pawn == null || pawn.Map == null) return false;

            RoleGroup role = RoleDetector.DetectRoleGroup(pawn);
            EquipRoleRule rule = AESettings.GetEquipRoleRule((int)role);

            // 袭击换装窗口：只处理服装，不换武器（避免临战跑去捡枪）
            if (apparelOnly) return TryWearApparel(pawn, role, ApparelProfile.Combat);

            // 1. 主武器
            if (TryEquipPrimaryWeapon(pawn, role, rule)) return true;
            // 2. 服装（护甲按整套评分）：仅在子开关开启时才算档案，避免无谓推进情境状态机
            if (AESettings.autoEquipArmor && TryWearApparel(pawn, role, GetApparelProfile(pawn))) return true;
            // 3. 远程副武器
            if (TryTakeSidearm(pawn, rule, role)) return true;
            // 4. 投掷物
            if (TryTakeGrenade(pawn, rule)) return true;

            return false;
        }

        private static bool TryEquipPrimaryWeapon(Pawn pawn, RoleGroup role, EquipRoleRule rule)
        {
            if (!rule.AllowsAnyPrimary) return false;
            if (pawn.WorkTagIsDisabled(WorkTags.Violent)) return false;

            ThingWithComps current = pawn.equipment != null ? pawn.equipment.Primary : null;
            if (current != null && (WeaponClassifier.IsBondedPersona(current, pawn)
                || WeaponClassifier.HasJealousTrait(current)))
            {
                // 已绑定人格武器 / 嫉妒特性：不再尝试替换，避免无效 Job 与心情问题
                return false;
            }

            ThingWithComps best = null;
            WeaponScoreInput bestScore = new WeaponScoreInput();
            WeaponScoreInput currentScore = new WeaponScoreInput();
            bool hasCurrentScore = false;

            if (current != null)
            {
                WeaponKind currentKind = WeaponClassifier.Classify(current.def);
                if ((currentKind == WeaponKind.Melee && rule.Melee)
                    || (currentKind == WeaponKind.Ranged && rule.Ranged))
                {
                    currentScore = WeaponScorer.Build(current, pawn, role, currentKind);
                    hasCurrentScore = true;
                }
            }

            for (int i = 0; i < WeaponCandidates.Count; i++)
            {
                ThingWithComps candidate = WeaponCandidates[i];
                if (candidate == current || !IsCandidateAvailable(pawn, candidate)) continue;

                WeaponKind kind = WeaponClassifier.Classify(candidate.def);
                if (kind == WeaponKind.Melee)
                {
                    if (!rule.Melee) continue;
                }
                else if (kind == WeaponKind.Ranged)
                {
                    if (!rule.Ranged) continue;
                }
                else
                {
                    continue;
                }

                if (WeaponClassifier.IsLockedToOtherPawn(candidate, pawn)) continue;

                WeaponScoreInput score = WeaponScorer.Build(candidate, pawn, role, kind);
                // 特化武器不受最低品质限制（Tooltip 口径）：无品质组件的独特/人格武器按 Normal 计，
                // 若按一般武器门槛过滤，玩家调高最低品质后会把特化武器全部筛掉
                if (!EquipPolicy.PassesQualityFloor(score.IsSpecial, score.QualityRank,
                        (int)AESettings.equipMinQuality)) continue;
                // 一般武器战斗评分为 0（无弹道/无伤害的异常 Def）不参与候选，避免选到无效武器
                if (!EquipPolicy.IsViableWeapon(score.IsSpecial, score.CombatScore)) continue;
                if (best == null || EquipPolicy.CompareWeapon(score, bestScore) < 0)
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            if (best == null) return false;

            if (hasCurrentScore
                && !EquipPolicy.ShouldSwapWeapon(currentScore, bestScore, AESettings.equipMinImprovementPct))
                return false;

            string change = current != null
                ? "换主武器：" + DescribeWeapon(current) + " → " + DescribeWeapon(best)
                : "装备主武器：" + DescribeWeapon(best);
            if (!TryDispatch(pawn, JobDefOf.Equip, best)) return false;
            RecordChange(pawn, change);
            return true;
        }

        /// <summary>
        /// 服装档案：严寒/酷暑单独一套权重，其余按和平期工作档案。
        /// 战斗档案由 B4 的袭击状态机覆写（默认关闭）。
        /// </summary>
        private static ApparelProfile GetApparelProfile(Pawn pawn)
        {
            if (AESettings.equipCombatProfileEnabled)
            {
                int tick = Find.TickManager.TicksGame;
                if (CanArmForCombat(pawn) && CanUseProfile(pawn, ApparelProfile.Combat, tick))
                    return ApparelProfile.Combat;

                // 袭击结束后按滞回保持战斗档案，避免刚脱甲又来一波
                ApparelProfile stored;
                if (!CombatArmingActive
                    && tick - lastHostileTick < ProfileSwitchCooldownTicks
                    && ActiveProfile.TryGetValue(pawn.thingIDNumber, out stored)
                    && stored == ApparelProfile.Combat)
                    return ApparelProfile.Combat;
            }

            switch (ContextDetector.GetContext(pawn))
            {
                case GearContext.Cold:
                    return ApparelProfile.Cold;
                case GearContext.Hot:
                    return ApparelProfile.Hot;
                default:
                    return ApparelProfile.Work;
            }
        }

        /// <summary>
        /// 裸体主义者默认不自动穿任何衣物（与意识形态 -Nudism 心情惩罚冲突最小处置）；
        /// 开启"裸体主义者护甲例外"后，仅在寒冷/炎热档案（确有保暖或散热需求）时放行。
        /// </summary>
        private static bool IsBlockedByNudism(Pawn pawn, ApparelProfile profile)
        {
            TraitDef nudist = TraitDefOf.Nudist;
            if (nudist == null || pawn.story == null || pawn.story.traits == null) return false;
            if (!pawn.story.traits.HasTrait(nudist)) return false;
            if (!AESettings.equipArmorNudistException) return true;
            return profile != ApparelProfile.Cold && profile != ApparelProfile.Hot;
        }

        private static bool TryWearApparel(Pawn pawn, RoleGroup role, ApparelProfile profile)
        {
            if (pawn.apparel == null) return false;
            if (!AESettings.autoEquipArmor) return false;
            if (IsBlockedByNudism(pawn, profile)) return false;

            int tick = Find.TickManager.TicksGame;
            if (!CanUseProfile(pawn, profile, tick)) return false;

            ApparelWeights weights = ApparelWeights.For(AESettings.equipArmorPreset, profile);
            ApparelSetInput currentSet = ApparelScorer.BuildSet(pawn, null, null, profile);
            float currentScore = ApparelScoreCore.Evaluate(currentSet, weights, role);

            float durabilityFloor = AESettings.equipMinApparelDurabilityPct / 100f;
            float maxDistance = AESettings.equipArmorMaxDistance;

            Apparel bestItem = null;
            float bestScore = 0f;
            string bestChange = null;

            for (int i = 0; i < ApparelCandidates.Count; i++)
            {
                Apparel candidate = ApparelCandidates[i];
                // 地图/禁用/燃烧/迷雾/活动区/预留/可达等通用可用性过滤（含候选自身状态）
                if (!IsCandidateAvailable(pawn, candidate)) continue;

                if (!ApparelSelector.IsAllowedByPolicy(pawn, candidate.def)) continue;
                if (!ApparelSelector.HasPartsToWear(pawn, candidate.def)) continue;
                if (!ApparelSelector.IsWearableNow(pawn, candidate)) continue;
                if (WeaponClassifier.IsLockedToOtherPawn(candidate, pawn)) continue;
                if (maxDistance > 0f && pawn.Position.DistanceTo(candidate.Position) > maxDistance) continue;

                ApparelSelector.CollectConflicts(pawn, candidate, ConflictBuffer);
                if (ConflictBuffer.Count > ApparelScorer.MaxConflictDrops) continue;
                if (ApparelSelector.WouldBreakRequirement(pawn, ConflictBuffer)) continue;

                ApparelSetInput candidateSet = ApparelScorer.BuildSet(pawn, candidate, ConflictBuffer, profile);
                candidateSet.ConflictDropCount = ConflictBuffer.Count;

                // 耐久下限只看候选件自身（不能拿整套最低耐久判断，否则一件低耐久旧衣会挡住所有其他部位的升级）；
                // 低于下限的候选只在"从更差换到更好"时放行，避免穿破布，也避免紧急情况无衣可换。
                float worstReplacedDurability = 1f;
                for (int d = 0; d < ConflictBuffer.Count; d++)
                {
                    float dropDurability = ApparelScorer.GetDurability(ConflictBuffer[d]);
                    if (dropDurability < worstReplacedDurability) worstReplacedDurability = dropDurability;
                }
                float candidateDurability = ApparelScorer.GetDurability(candidate);
                bool emergency;
                if (!EquipPolicy.PassesApparelDurabilityFloor(candidateDurability, currentSet.Durability,
                        candidateSet.Durability, worstReplacedDurability, ConflictBuffer.Count > 0,
                        durabilityFloor, out emergency))
                    continue;

                float candidateScore = ApparelScoreCore.Evaluate(candidateSet, weights, role);
                int minImprovement = profile == ApparelProfile.Combat
                    ? CombatSwapMinImprovementPct
                    : AESettings.equipMinImprovementPct;
                if (!emergency
                    && !EquipPolicy.IsBetterApparel(candidateScore, currentScore, minImprovement))
                    continue;

                if (bestItem == null || candidateScore > bestScore)
                {
                    bestItem = candidate;
                    bestScore = candidateScore;
                    if (detailCollecting || AEDebug.IsActive)
                        bestChange = BuildApparelChange(ConflictBuffer, candidate, currentScore, candidateScore);
                }
            }

            if (bestItem == null) return false;
            if (!TryDispatch(pawn, JobDefOf.Wear, bestItem)) return false;
            NotifyProfileUsed(pawn, profile, tick);
            RecordChange(pawn, bestChange ?? ("装备服装：" + DescribeThing(bestItem)));
            return true;
        }

        private static string BuildApparelChange(List<Apparel> drops, Apparel candidate,
            float currentScore, float candidateScore)
        {
            string from;
            if (drops == null || drops.Count == 0)
            {
                from = "无";
            }
            else
            {
                from = DescribeThing(drops[0]);
                for (int i = 1; i < drops.Count; i++)
                    from += " + " + DescribeThing(drops[i]);
            }

            return "换装：" + from + " → " + DescribeThing(candidate)
                + "（评分 " + currentScore.ToString("F0") + "→" + candidateScore.ToString("F0") + "）";
        }

        private static bool TryTakeSidearm(Pawn pawn, EquipRoleRule rule, RoleGroup role)
        {
            if (rule.Sidearms <= 0) return false;
            if (pawn.WorkTagIsDisabled(WorkTags.Violent)) return false;

            int existing = CountInventoryWeapons(pawn, WeaponKind.Ranged);
            if (existing >= rule.Sidearms) return false;

            ThingWithComps primary = pawn.equipment != null ? pawn.equipment.Primary : null;
            ThingWithComps best = null;
            WeaponScoreInput bestScore = new WeaponScoreInput();

            for (int i = 0; i < WeaponCandidates.Count; i++)
            {
                ThingWithComps candidate = WeaponCandidates[i];
                if (candidate == primary || !IsCandidateAvailable(pawn, candidate)) continue;
                if (WeaponClassifier.Classify(candidate.def) != WeaponKind.Ranged) continue;
                if (WeaponClassifier.IsLockedToOtherPawn(candidate, pawn)) continue;
                if (InventoryContainsDef(pawn, candidate.def)) continue;
                if (primary != null && primary.def == candidate.def) continue;
                // 主武器与已有副武器全部互斥同类：避免泵动霰弹枪 + 链式霰弹枪这种定位重复的搭配
                if (SharesTypeWithCarriedRanged(pawn, primary, candidate.def)) continue;

                WeaponScoreInput score = WeaponScorer.Build(candidate, pawn, role, WeaponKind.Ranged);
                if (!EquipPolicy.PassesQualityFloor(score.IsSpecial, score.QualityRank,
                        (int)AESettings.equipMinQuality)) continue;
                // 一般武器战斗评分为 0（无弹道/无伤害的异常 Def）不参与候选，避免选到无效武器
                if (!EquipPolicy.IsViableWeapon(score.IsSpecial, score.CombatScore)) continue;
                if (best == null || EquipPolicy.CompareWeapon(score, bestScore) < 0)
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            if (best == null) return false;
            string change = "携带副武器(" + (existing + 1) + "/" + rule.Sidearms + ")：" + DescribeWeapon(best);
            if (!TryDispatch(pawn, JobDefOf.TakeInventory, best, 1)) return false;
            RecordChange(pawn, change);
            return true;
        }

        /// <summary>
        /// 候选项是否与已携带的远程武器（主武器 + 背包内副武器）同类型。
        /// 按 1.6 武器类别判定（如 ShortShots），主武器与所有副武器两两互斥；
        /// 不主动卸下背包里已有的同类副武器，只阻止后续再选。
        /// </summary>
        private static bool SharesTypeWithCarriedRanged(Pawn pawn, ThingWithComps primary, ThingDef candidateDef)
        {
            if (candidateDef == null) return false;
            WeaponTypeKeys candidate = WeaponClassifier.GetTypeKeys(candidateDef);

            if (primary != null && primary.def != null
                && WeaponClassifier.Classify(primary.def) == WeaponKind.Ranged
                && IsSameWeaponType(WeaponClassifier.GetTypeKeys(primary.def), candidate))
                return true;

            if (pawn.inventory == null || pawn.inventory.innerContainer == null) return false;
            ThingOwner container = pawn.inventory.innerContainer;
            for (int i = 0; i < container.Count; i++)
            {
                Thing thing = container[i];
                if (thing == null || thing.def == null) continue;
                if (WeaponClassifier.Classify(thing.def) != WeaponKind.Ranged) continue;
                if (IsSameWeaponType(WeaponClassifier.GetTypeKeys(thing.def), candidate)) return true;
            }
            return false;
        }

        private static bool IsSameWeaponType(WeaponTypeKeys a, WeaponTypeKeys b)
        {
            if (a == null || b == null) return false;
            return WeaponTypePolicy.IsSameType(a.Classes, a.Tags, b.Classes, b.Tags);
        }

        private static bool TryTakeGrenade(Pawn pawn, EquipRoleRule rule)
        {
            if (!rule.Thrown) return false;
            if (pawn.WorkTagIsDisabled(WorkTags.Violent)) return false;

            int kinds = CountInventoryWeaponKinds(pawn, WeaponKind.Thrown);
            if (kinds >= AESettings.equipMaxThrownKinds) return false;

            ThingWithComps best = null;
            float bestScore = 0f;
            for (int i = 0; i < WeaponCandidates.Count; i++)
            {
                ThingWithComps candidate = WeaponCandidates[i];
                if (!IsCandidateAvailable(pawn, candidate)) continue;
                if (WeaponClassifier.Classify(candidate.def) != WeaponKind.Thrown) continue;
                if (WeaponClassifier.IsLockedToOtherPawn(candidate, pawn)) continue;
                if (InventoryContainsDef(pawn, candidate.def)) continue;

                // 按杀伤力而非市价选投掷物，避免高价材质/装饰特性干扰
                float score = WeaponScorer.ComputeThrownScore(candidate);
                if (score <= 0f) continue;
                if (best == null || score > bestScore)
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            if (best == null) return false;
            string change = "携带投掷物(" + (kinds + 1) + "/" + AESettings.equipMaxThrownKinds + ")：" + DescribeThing(best);
            if (!TryDispatch(pawn, JobDefOf.TakeInventory, best, 1)) return false;
            RecordChange(pawn, change);
            return true;
        }

        /// <summary>
        /// 记录一次成功派发的装备变更：
        /// - detailCollecting=true 时写入 LastDetails，供“立即装备”逐条展示；
        /// - 调试日志开启时同时输出到日志。
        /// 格式：殖民者 + 具体动作（装备/更换，从什么到什么）。
        /// </summary>
        private static void RecordChange(Pawn pawn, string text)
        {
            if (pawn == null) return;
            if (!detailCollecting && !AEDebug.IsActive) return;

            string line = AEDebug.Label(pawn) + " " + text;
            if (detailCollecting) DetailLines.Add(line);
            if (AEDebug.IsActive) Log.Message("[EquipAllocator] " + line);
        }

        /// <summary>武器描述：Label 已含品质/材质前缀，再补特性名以说明特化武器的优势来源。</summary>
        private static string DescribeWeapon(ThingWithComps weapon)
        {
            if (weapon == null) return "无";
            string traits = WeaponClassifier.DescribeTraits(weapon);
            return string.IsNullOrEmpty(traits)
                ? weapon.Label
                : weapon.Label + "[特性:" + traits + "]";
        }

        /// <summary>通用物品描述：使用 Label，自动带品质前缀。</summary>
        private static string DescribeThing(Thing thing)
        {
            return thing == null ? "无" : thing.Label;
        }

        private static bool IsCandidateAvailable(Pawn pawn, ThingWithComps thing)
        {
            if (thing == null || thing.Destroyed || !thing.Spawned) return false;
            if (thing.Map != pawn.Map) return false;
            if (thing.IsForbidden(Faction.OfPlayer)) return false;
            if (thing.IsBurning()) return false;
            if (thing.Position.Fogged(thing.Map)) return false;

            Area allowedArea = pawn.playerSettings?.EffectiveAreaRestrictionInPawnCurrentMap;
            if (allowedArea != null && !allowedArea[thing.Position]) return false;
            if (!IsReservable(pawn, thing)) return false;
            // 不可达目标不要派发 Job：否则 Job 立刻失败，下一轮又重复尝试。
            return pawn.CanReach(thing, PathEndMode.Touch, Danger.Deadly);
        }

        private static bool IsReservable(Pawn pawn, Thing thing)
        {
            Map map = pawn.Map;
            if (map == null || map.reservationManager == null) return false;
            return map.reservationManager.CanReserve(pawn, thing, 1, -1, null, false);
        }

        private static int CountInventoryWeapons(Pawn pawn, WeaponKind kind)
        {
            int count = 0;
            if (pawn.inventory == null || pawn.inventory.innerContainer == null) return 0;
            ThingOwner container = pawn.inventory.innerContainer;
            for (int i = 0; i < container.Count; i++)
            {
                Thing thing = container[i];
                if (thing == null || thing.def == null) continue;
                if (WeaponClassifier.Classify(thing.def) == kind) count++;
            }
            return count;
        }

        private static int CountInventoryWeaponKinds(Pawn pawn, WeaponKind kind)
        {
            InventoryDefBuffer.Clear();
            if (pawn.inventory == null || pawn.inventory.innerContainer == null) return 0;
            ThingOwner container = pawn.inventory.innerContainer;
            for (int i = 0; i < container.Count; i++)
            {
                Thing thing = container[i];
                if (thing == null || thing.def == null) continue;
                if (WeaponClassifier.Classify(thing.def) != kind) continue;
                if (!InventoryDefBuffer.Contains(thing.def)) InventoryDefBuffer.Add(thing.def);
            }
            int count = InventoryDefBuffer.Count;
            InventoryDefBuffer.Clear();
            return count;
        }

        private static bool InventoryContainsDef(Pawn pawn, ThingDef def)
        {
            if (def == null || pawn.inventory == null || pawn.inventory.innerContainer == null) return false;
            ThingOwner container = pawn.inventory.innerContainer;
            for (int i = 0; i < container.Count; i++)
            {
                Thing thing = container[i];
                if (thing != null && thing.def == def) return true;
            }
            return false;
        }

        private static bool TryDispatch(Pawn pawn, JobDef jobDef, Thing target, int count = 0)
        {
            if (pawn == null || pawn.Map == null || jobDef == null || target == null) return false;

            Job job = JobMaker.MakeJob(jobDef, target);
            if (count > 0) job.count = count;

            Map map = pawn.Map;
            if (!map.reservationManager.Reserve(pawn, job, target, 1, -1, null, false, false, true))
                return false;

            if (!pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc))
            {
                map.reservationManager.Release(target, pawn, job);
                return false;
            }
            return true;
        }
    }
}
