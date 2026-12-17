using System;
using AutoEverything.RoleEvaluation;
using RimWorld;
using Verse;

namespace AutoEverything.AutoEquip
{
    /// <summary>
    /// 把游戏内的武器换算成可比较的数值。
    /// 只负责“算分”，优先级规则全部在 <see cref="EquipPolicy"/>，便于单独测试。
    /// </summary>
    public static class WeaponScorer
    {
        public static WeaponScoreInput Build(ThingWithComps weapon, Pawn pawn, RoleGroup role, WeaponKind kind)
        {
            WeaponScoreInput input = new WeaponScoreInput();
            if (weapon == null || weapon.def == null) return input;

            input.DefName = weapon.def.defName;
            input.QualityRank = GetQualityRank(weapon);
            input.TechRank = (int)weapon.def.techLevel;

            // 只统计非装饰特性；战斗特性价值 = 特性价格总和（Royalty marketValueOffset + Odyssey MarketValue 偏移）。
            // IsSpecial 取决于是否存在真实战斗特性，而不是价格总和是否为正：
            // 价格总和为 0 或负数的战斗特性武器（如带缺陷特性）仍是特化武器。
            bool hasCombatTrait;
            input.TraitValue = WeaponClassifier.GetCombatTraitValue(weapon, out hasCombatTrait);
            input.IsSpecial = hasCombatTrait;
            input.CombatScore = ComputeCombatScore(weapon, role, kind);
            return input;
        }

        public static int GetQualityRank(ThingWithComps weapon)
        {
            CompQuality quality = weapon.TryGetComp<CompQuality>();
            if (quality == null) return (int)QualityCategory.Normal;
            return (int)quality.Quality;
        }

        private static float ComputeCombatScore(ThingWithComps weapon, RoleGroup role, WeaponKind kind)
        {
            if (kind == WeaponKind.Melee)
                return ComputeMeleeScore(weapon, role);
            if (kind == WeaponKind.Ranged)
                return ComputeRangedScore(weapon, role);
            if (kind == WeaponKind.Thrown)
                return ComputeThrownScore(weapon);
            return 0f;
        }

        /// <summary>
        /// 投掷物评分：按弹丸伤害与爆炸范围加权，不使用市价。
        /// 市价会被材质/装饰特性抬高，不代表杀伤力。
        /// </summary>
        public static float ComputeThrownScore(ThingWithComps weapon)
        {
            if (weapon == null || weapon.def == null) return 0f;

            VerbProperties verb = FindRangedVerb(weapon.def);
            if (verb == null || verb.defaultProjectile == null || verb.defaultProjectile.projectile == null)
                return 0f;

            float score = 0f;
            try
            {
                ProjectileProperties projectile = verb.defaultProjectile.projectile;
                score = projectile.GetDamageAmount(weapon, null);
                if (projectile.explosionRadius > 0f)
                    score *= 1f + projectile.explosionRadius * 0.1f;
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 投掷物评分失败: " + ex.Message,
                    weapon.thingIDNumber ^ 0xA922);
            }
            return score;
        }

        private static float ComputeMeleeScore(ThingWithComps weapon, RoleGroup role)
        {
            float dps = 0f;
            float ap = 0f;
            try
            {
                dps = weapon.GetStatValue(StatDefOf.MeleeWeapon_AverageDPS);
                // 取属性最终值（含品质/材质/独特特性修正），不再手算原始 tool 平均值
                StatDef meleeApStat = DefDatabase<StatDef>.GetNamed("MeleeWeapon_AverageArmorPenetration", false);
                if (meleeApStat != null)
                {
                    ap = weapon.GetStatValue(meleeApStat);
                }
                else if (weapon.def.tools != null)
                {
                    int toolCount = 0;
                    for (int i = 0; i < weapon.def.tools.Count; i++)
                    {
                        Tool tool = weapon.def.tools[i];
                        if (tool == null) continue;
                        ap += tool.armorPenetration;
                        toolCount++;
                    }
                    if (toolCount > 0) ap /= toolCount;
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 近战武器评分失败: " + ex.Message,
                    weapon.thingIDNumber ^ 0xA920);
            }

            float score = dps + ap * 0.5f;
            if (role == RoleGroup.Front) score *= 1.35f;
            else if (role == RoleGroup.Worker || role == RoleGroup.Trade) score *= 0.7f;
            return score;
        }

        private static float ComputeRangedScore(ThingWithComps weapon, RoleGroup role)
        {
            VerbProperties verb = FindRangedVerb(weapon.def);
            if (verb == null) return 0f;

            float damage = 0f;
            float ap = 0f;
            float cooldown = 1f;
            float warmupTime = Math.Max(0f, verb.warmupTime);
            float range = Math.Max(0f, verb.range);
            float accTouch = 0.5f;
            float accShort = 0.5f;
            float accMedium = 0.5f;
            float accLong = 0.5f;
            try
            {
                if (verb.defaultProjectile != null && verb.defaultProjectile.projectile != null)
                {
                    // GetDamageAmount(weapon) / GetArmorPenetration(weapon) 内部已乘
                    // RangedWeapon_DamageMultiplier / RangedWeapon_ArmorPenetrationMultiplier（含品质与特性），
                    // 不能再乘一次，否则高品质/增伤特性武器评分会被平方放大
                    damage = verb.defaultProjectile.projectile.GetDamageAmount(weapon, null);
                    ap = verb.defaultProjectile.projectile.GetArmorPenetration(weapon, null);
                }
                cooldown = Math.Max(0.1f, weapon.GetStatValue(StatDefOf.RangedWeapon_Cooldown));
                // 原版命中率定义在 statBases 的 Accuracy* 属性上（VerbProperties.accuracy* 默认恒为 1，且实战不用），
                // 取属性最终值才能把品质（StatPart_Quality）与独特特性修正算进去
                accTouch = weapon.GetStatValue(StatDefOf.AccuracyTouch);
                accShort = weapon.GetStatValue(StatDefOf.AccuracyShort);
                accMedium = weapon.GetStatValue(StatDefOf.AccuracyMedium);
                accLong = weapon.GetStatValue(StatDefOf.AccuracyLong);
                // 与 Verb_LaunchProjectile.WarmupTime / EffectiveRange 口径一致
                warmupTime = Math.Max(0f, verb.warmupTime * weapon.GetStatValue(StatDefOf.RangedWeapon_WarmupMultiplier));
                range = Math.Max(0f, verb.range * weapon.GetStatValue(StatDefOf.RangedWeapon_RangeMultiplier));
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 远程武器评分失败: " + ex.Message,
                    weapon.thingIDNumber ^ 0xA921);
            }

            // 连发特性修正（Verb.BurstShotCount / TicksBetweenBurstShots 只读取 CompUniqueWeapon 的特性）
            float burstCountMultiplier = 1f;
            float burstSpeedMultiplier = 1f;
            if (ModsConfig.OdysseyActive)
            {
                CompUniqueWeapon unique = weapon.TryGetComp<CompUniqueWeapon>();
                if (unique != null && unique.TraitsListForReading != null)
                {
                    var traits = unique.TraitsListForReading;
                    for (int i = 0; i < traits.Count; i++)
                    {
                        WeaponTraitDef trait = traits[i];
                        if (trait == null) continue;
                        burstCountMultiplier *= trait.burstShotCountMultiplier;
                        burstSpeedMultiplier *= trait.burstShotSpeedMultiplier;
                    }
                }
            }
            EquipPolicy.AdjustBurst(verb.burstShotCount, verb.ticksBetweenBurstShots,
                burstCountMultiplier, burstSpeedMultiplier, out int burst, out int ticksBetween);

            return EquipPolicy.ComputeRangedScoreCore(damage, burst, ticksBetween, warmupTime, cooldown,
                accTouch, accShort, accMedium, accLong, range, ap,
                role == RoleGroup.Shooter, role == RoleGroup.Front);
        }

        private static VerbProperties FindRangedVerb(ThingDef def)
        {
            if (def == null || def.Verbs == null) return null;
            for (int i = 0; i < def.Verbs.Count; i++)
            {
                VerbProperties verb = def.Verbs[i];
                if (verb != null && verb.defaultProjectile != null)
                    return verb;
            }
            return null;
        }
    }
}
