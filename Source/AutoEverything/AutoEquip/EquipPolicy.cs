using System;

namespace AutoEverything.AutoEquip
{
    /// <summary>
    /// 武器评分输入（纯数据，便于单元测试）。
    /// 数值由运行时 <see cref="WeaponScorer"/> 计算，比较规则集中在本类。
    /// </summary>
    public struct WeaponScoreInput
    {
        public string DefName;
        public bool IsSpecial;      // 带“战斗相关”WeaponTraitDef 的独特/人格武器
        public float TraitValue;    // 仅战斗特性的 Σ marketValueOffset（装饰特性不计）
        public float CombatScore;   // 按角色加权的战斗评分
        public int QualityRank;     // QualityCategory 序号，无品质按 Normal
        public int TechRank;        // TechLevel 枚举值，用于避免新石器匕首/弓压过枪械
    }

    /// <summary>
    /// 武器特性信号（纯数据）：由运行时从 WeaponTraitDef 字段折算，便于单测。
    /// </summary>
    public struct WeaponTraitSignals
    {
        /// <summary>statOffsets/statFactors 中存在 MarketValue/Beauty 之外的属性修正。</summary>
        public bool HasNonCosmeticStatModifier;
        /// <summary>存在非属性类玩法效果：装备偏移/状态/想法/技能/伤害覆盖/连发修正/自定义 Worker 等。</summary>
        public bool HasGameplayEffect;
        /// <summary>特性价格：WeaponTraitDef.marketValueOffset + statOffsets 中的 MarketValue 偏移。</summary>
        public float Value;
    }

    /// <summary>
    /// 武器特性归类（纯逻辑）：
    /// - 纯装饰特性（只有美观/市价影响，如镶金/镶玉/丑陋）不计入特化判断与价格排序；
    /// - 带非装饰属性修正或玩法效果的特性均算战斗特性，覆盖 Odyssey 独特特性
    ///   （statOffsets/statFactors、damageDefOverride、extraDamages、burst 修正、abilityProps 等）
    ///   与 Royalty 人格特性（equippedStatOffsets、equippedHediffs、bondedHediffs、想法、自定义 Worker 等）。
    /// </summary>
    public static class WeaponTraitPolicy
    {
        public static bool IsCombatTrait(WeaponTraitSignals signals)
        {
            return signals.HasNonCosmeticStatModifier || signals.HasGameplayEffect;
        }

        public static void Accumulate(WeaponTraitSignals signals, ref float traitValue, ref bool hasCombatTrait)
        {
            if (!IsCombatTrait(signals)) return;
            hasCombatTrait = true;
            traitValue += signals.Value;
        }
    }

    /// <summary>
    /// 装备优先级比较器（纯函数）。
    ///
    /// 用户明确要求：
    /// 1. 特化武器 &gt; 一般武器（特化 = 带战斗相关特性的独特/人格武器）；
    /// 2. 同为特化武器时，特性好 &gt; 特性差，特性好坏按特性影响的价格（marketValueOffset）计算；
    /// 3. 同为一般武器时，科技等级高者优先，再比较战斗评分，品质只作近似兜底。
    ///
    /// 科技等级优先是为了避免“传奇短弓/匕首压过普通枪械”：品质已经通过
    /// StatDef 计入战斗评分，再把它提到主排序会造成重复加权。
    /// 市价不参与排序与换装阈值：翡翠/黄金等高价材质只抬售价、不代表战斗力。
    /// 用分层比较而非加权总分，保证排序结果可解释、不会因权重调参而漂移。
    /// </summary>
    public static class EquipPolicy
    {
        /// <summary>返回 &lt;0 表示 a 优于 b；&gt;0 表示 b 优于 a；0 表示完全同分。</summary>
        public static int CompareWeapon(WeaponScoreInput a, WeaponScoreInput b)
        {
            if (a.IsSpecial != b.IsSpecial)
                return a.IsSpecial ? -1 : 1;

            if (a.IsSpecial)
            {
                int trait = b.TraitValue.CompareTo(a.TraitValue);
                if (trait != 0) return trait;
            }
            else
            {
                // 一般武器先比科技等级：工业枪械不应被新石器匕首/弓压过
                int tech = b.TechRank.CompareTo(a.TechRank);
                if (tech != 0) return tech;
            }

            int combat = b.CombatScore.CompareTo(a.CombatScore);
            if (combat != 0) return combat;

            int quality = b.QualityRank.CompareTo(a.QualityRank);
            if (quality != 0) return quality;

            // 最后用 defName 保证排序稳定，避免同分候选项在不同帧来回切换
            return string.CompareOrdinal(a.DefName, b.DefName);
        }

        /// <summary>
        /// 武器是否值得换装。判断口径与 <see cref="CompareWeapon"/> 保持一致：
        /// - 特化与一般互斥时，只允许升级为特化；
        /// - 同为目标特化时，特性价值更高直接换，价值相同再按战斗评分过阈值；
        /// - 一般武器科技更高直接换、科技更低不换，同科技才要求战斗评分达到最小提升比例；
        /// - 当前没有武器时，任意有效候选都可换。
        /// </summary>
        public static bool ShouldSwapWeapon(WeaponScoreInput current, WeaponScoreInput candidate,
            float minImprovementPct)
        {
            if (!IsViableWeapon(candidate.IsSpecial, candidate.CombatScore)) return false;

            if (candidate.IsSpecial != current.IsSpecial)
                return candidate.IsSpecial;

            if (candidate.IsSpecial)
            {
                if (candidate.TraitValue != current.TraitValue)
                    return candidate.TraitValue > current.TraitValue;
                return ShouldSwap(current.CombatScore, candidate.CombatScore, minImprovementPct);
            }

            if (candidate.TechRank != current.TechRank)
                return candidate.TechRank > current.TechRank;
            return ShouldSwap(current.CombatScore, candidate.CombatScore, minImprovementPct);
        }

        /// <summary>
        /// 是否值得换装：候选分数必须超过当前分数的最小提升比例。
        /// 当前没有分数时，只要候选分数为正就换。
        /// </summary>
        public static bool ShouldSwap(float currentScore, float candidateScore, float minImprovementPct)
        {
            if (candidateScore <= 0f) return false;
            if (currentScore <= 0f) return true;
            float required = currentScore * (1f + Math.Max(0f, minImprovementPct) / 100f);
            return candidateScore > required;
        }

        /// <summary>服装评分比较：分数高者优先，同分保留当前衣物。</summary>
        public static bool IsBetterApparel(float candidateScore, float currentScore, float minImprovementPct)
        {
            return ShouldSwap(currentScore, candidateScore, minImprovementPct);
        }

        /// <summary>
        /// 最低品质门槛（纯逻辑）：特化武器（带战斗相关特性的独特/人格武器）不受最低品质限制，
        /// 否则无品质组件的特化武器按 Normal 计会被高门槛直接过滤掉；一般武器与服装按品质档位过滤。
        /// </summary>
        public static bool PassesQualityFloor(bool isSpecialWeapon, int qualityRank, int minQualityRank)
        {
            if (isSpecialWeapon) return true;
            return qualityRank >= minQualityRank;
        }

        /// <summary>
        /// 候选武器是否有效（纯逻辑）：一般武器战斗评分必须为正（避免选中无伤害/无弹道数据的异常武器），
        /// 特化武器不受此限制。主武器与副武器候选筛选、换装判断共用同一口径。
        /// </summary>
        public static bool IsViableWeapon(bool isSpecial, float combatScore)
        {
            return isSpecial || combatScore > 0f;
        }

        /// <summary>
        /// 连发特性修正（纯函数，对应原版 <c>Verb.BurstShotCount</c> / <c>TicksBetweenBurstShots</c> 口径）：
        /// 连发数 = Ceil(基础连发 × 特性倍率之积)，连发间隔 = Round(基础间隔 ÷ 特性速度倍率之积)。
        /// </summary>
        public static void AdjustBurst(int baseBurstShotCount, int baseTicksBetweenBurstShots,
            float burstCountMultiplier, float burstSpeedMultiplier,
            out int burstShotCount, out int ticksBetweenBurstShots)
        {
            int baseBurst = Math.Max(1, baseBurstShotCount);
            burstShotCount = Math.Max(1,
                (int)Math.Ceiling(baseBurst * Math.Max(0f, burstCountMultiplier)));
            ticksBetweenBurstShots = Math.Max(0,
                (int)Math.Round(baseTicksBetweenBurstShots / Math.Max(0.01f, burstSpeedMultiplier)));
        }

        /// <summary>
        /// 远程武器战斗评分核心公式（纯函数）：
        /// damage / armorPenetration 取原版 <c>GetDamageAmount(weapon)</c> / <c>GetArmorPenetration(weapon)</c>
        /// 的最终值（已含品质与特性乘数，不可重复相乘）；accuracy 取 <c>AccuracyTouch/Short/Medium/Long</c>
        /// 属性最终值；warmupTime / range 已乘过武器对应乘数；burst / ticksBetween 已按连发特性修正。
        /// </summary>
        public static float ComputeRangedScoreCore(float damage, int burstShotCount, int ticksBetweenBurstShots,
            float warmupTime, float cooldown, float accuracyTouch, float accuracyShort,
            float accuracyMedium, float accuracyLong, float range, float armorPenetration,
            bool shooterRole, bool frontRole)
        {
            float burstTime = (burstShotCount - 1) * Math.Max(0, ticksBetweenBurstShots) / 60f;
            float cycle = Math.Max(0.05f, warmupTime + cooldown + burstTime);
            float dps = damage * burstShotCount / cycle;

            float accuracy = shooterRole
                ? accuracyTouch * 0.15f + accuracyShort * 0.25f
                    + accuracyMedium * 0.3f + accuracyLong * 0.3f
                : accuracyTouch * 0.3f + accuracyShort * 0.3f
                    + accuracyMedium * 0.25f + accuracyLong * 0.15f;
            float rangeFactor = 0.5f + Math.Min(range, 50f) / 50f;
            float score = dps * Math.Max(0.05f, accuracy) * rangeFactor + armorPenetration * 0.5f;

            if (shooterRole) score *= 1.25f;
            else if (frontRole) score *= 0.5f;
            return score;
        }

        /// <summary>
        /// 服装耐久下限判定（纯逻辑）：
        /// - 候选件自身耐久达到下限：放行（其余部位的升级不受某件低耐久旧衣拖累）；
        /// - 候选件低于下限：仅当它替换掉了耐久更差的旧件（从更差换到更好）才放行，避免主动穿破布；
        /// - 当前整套最差耐久低于下限且本次换装提升了整套最差耐久时，<paramref name="emergency"/> 为 true，
        ///   允许跳过评分提升阈值完成紧急替换。
        /// </summary>
        public static bool PassesApparelDurabilityFloor(float candidateDurability, float currentSetDurability,
            float candidateSetDurability, float worstReplacedDurability, bool replacesAny, float floor,
            out bool emergency)
        {
            emergency = currentSetDurability < floor && candidateSetDurability > currentSetDurability;
            if (candidateDurability >= floor) return true;
            if (emergency) return true;
            return replacesAny && candidateDurability > worstReplacedDurability;
        }

        /// <summary>
        /// 任务临时成员（难民/逃兵等 quest lodger）是否跳过自动装备。
        /// 他们离开殖民地时会带走身上的装备，因此默认不允许；
        /// 玩家显式开启后才与正式殖民者同样处理。
        /// </summary>
        public static bool ShouldSkipQuestLodger(bool isQuestLodger, bool allowQuestLodgers)
        {
            return isQuestLodger && !allowQuestLodgers;
        }

        /// <summary>
        /// 战斗档案换装预算（纯逻辑）：只有从其他档案切入战斗档案才计一次；
        /// 已在战斗档案内继续补齐多件护甲/服装不重复计数
        /// （按 Wear Job 次数计数会让三件套护甲穿到第 3 件就耗尽预算被跳过）。
        /// </summary>
        public static bool CountsAsCombatSwitch(bool hasStoredProfile, int storedProfile, int combatProfile)
        {
            return !hasStoredProfile || storedProfile != combatProfile;
        }

        /// <summary>
        /// 战斗档案可用性（纯逻辑）：
        /// - 已处于战斗档案：允许继续（补齐整套、单次预算内多次换件不受限）；
        /// - 尚不在战斗档案：本轮袭击的切入次数必须未达到上限。
        /// </summary>
        public static bool CanUseCombatProfile(bool hasStoredProfile, int storedProfile, int combatProfile,
            int switchesUsed, int maxSwitches)
        {
            if (hasStoredProfile && storedProfile == combatProfile) return true;
            return switchesUsed < maxSwitches;
        }
    }
}
