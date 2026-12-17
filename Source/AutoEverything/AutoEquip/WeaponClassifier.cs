using System;
using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace AutoEverything.AutoEquip
{
    public enum WeaponKind
    {
        None,
        Melee,
        Ranged,
        Thrown
    }

    /// <summary>
    /// 武器分类与武器特性识别。
    /// 分类按 ThingDef 原生字段与 weaponTags/thingCategories 判断，不写死具体 DefName，
    /// 因此 MOD 武器（包括新增手雷）能自动进入对应类别。
    /// </summary>
    public static class WeaponClassifier
    {
        private const int TraitErrorSalt = 0xA910;

        /// <summary>Def 是静态数据，类型键可永久缓存，避免每轮为同一武器重复解析。</summary>
        private static readonly Dictionary<ThingDef, WeaponTypeKeys> TypeKeyCache =
            new Dictionary<ThingDef, WeaponTypeKeys>();

        /// <summary>
        /// 提取武器的类型键（具体武器类别 + 武器标签），供 <see cref="WeaponTypePolicy"/> 判断是否同类。
        /// weaponClasses 是 1.6 新增字段，原版霰弹枪、步枪等均已标注；MOD 武器缺失时由标签兜底。
        /// </summary>
        public static WeaponTypeKeys GetTypeKeys(ThingDef def)
        {
            if (def == null) return WeaponTypeKeys.Empty;

            WeaponTypeKeys keys;
            if (TypeKeyCache.TryGetValue(def, out keys)) return keys;

            keys = new WeaponTypeKeys();
            try
            {
                if (def.weaponClasses != null)
                {
                    for (int i = 0; i < def.weaponClasses.Count; i++)
                    {
                        WeaponClassDef weaponClass = def.weaponClasses[i];
                        if (weaponClass != null && !string.IsNullOrEmpty(weaponClass.defName))
                            keys.Classes.Add(weaponClass.defName);
                    }
                }

                if (def.weaponTags != null)
                {
                    for (int i = 0; i < def.weaponTags.Count; i++)
                    {
                        string tag = def.weaponTags[i];
                        if (!string.IsNullOrEmpty(tag)) keys.Tags.Add(tag);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 武器类别读取失败: " + ex.Message,
                    def.shortHash ^ (TraitErrorSalt + 5));
            }

            TypeKeyCache[def] = keys;
            return keys;
        }

        public static WeaponKind Classify(ThingDef def)
        {
            if (def == null || !def.IsWeapon) return WeaponKind.None;
            if (IsGrenade(def)) return WeaponKind.Thrown;
            if (def.IsMeleeWeapon) return WeaponKind.Melee;
            if (def.IsRangedWeapon) return WeaponKind.Ranged;
            return WeaponKind.None;
        }

        /// <summary>
        /// 投掷物判定：优先看 thingCategories 是否包含 Grenades，
        /// 再看 weaponTags 是否以 Grenade 开头（原版手雷与多数 MOD 手雷都用该前缀）。
        /// </summary>
        public static bool IsGrenade(ThingDef def)
        {
            if (def == null) return false;

            List<ThingCategoryDef> categories = def.thingCategories;
            if (categories != null)
            {
                for (int i = 0; i < categories.Count; i++)
                {
                    if (categories[i] != null && string.Equals(categories[i].defName, "Grenades", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            List<string> tags = def.weaponTags;
            if (tags != null)
            {
                for (int i = 0; i < tags.Count; i++)
                {
                    string tag = tags[i];
                    if (!string.IsNullOrEmpty(tag) && tag.StartsWith("Grenade", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 读取特化武器特性信号：
        /// - 战斗特性价值：累加每个非装饰特性的价格（Royalty 人格特性用 <c>marketValueOffset</c>，
        ///   Odyssey 独特特性用 <c>statOffsets</c> 里的 <c>MarketValue</c> 偏移，两套定义都读取）；
        /// - <paramref name="hasCombatTrait"/>：是否存在至少一个非装饰特性（决定是否算特化武器，
        ///   不要求总价值为正——价格总和为 0 或负数的战斗特性武器仍是特化武器）。
        /// 装饰特性（镶金/镶玉/丑陋等只改美观或市价）不计入，只带装饰特性的武器降级为普通武器。
        /// </summary>
        public static float GetCombatTraitValue(ThingWithComps weapon, out bool hasCombatTrait)
        {
            hasCombatTrait = false;
            if (weapon == null) return 0f;

            float value = 0f;
            bool hasTrait = false;
            try
            {
                if (ModsConfig.OdysseyActive)
                {
                    CompUniqueWeapon unique = weapon.TryGetComp<CompUniqueWeapon>();
                    if (unique != null) AccumulateCombatValue(unique.TraitsListForReading, ref value, ref hasTrait);
                }

                if (ModsConfig.RoyaltyActive)
                {
                    CompBladelinkWeapon blade = weapon.TryGetComp<CompBladelinkWeapon>();
                    if (blade != null) AccumulateCombatValue(blade.TraitsListForReading, ref value, ref hasTrait);
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 武器特性读取失败: " + ex.Message,
                    (weapon.thingIDNumber ^ TraitErrorSalt));
                hasCombatTrait = false;
                return 0f;
            }

            hasCombatTrait = hasTrait;
            return value;
        }

        private static void AccumulateCombatValue(List<WeaponTraitDef> traits, ref float value, ref bool hasCombatTrait)
        {
            if (traits == null) return;
            for (int i = 0; i < traits.Count; i++)
            {
                WeaponTraitDef trait = traits[i];
                if (trait == null) continue;
                WeaponTraitPolicy.Accumulate(ToSignals(trait), ref value, ref hasCombatTrait);
            }
        }

        /// <summary>特性价格：marketValueOffset（Royalty）+ statOffsets 的 MarketValue 偏移（Odyssey）。</summary>
        public static float GetTraitValue(WeaponTraitDef trait)
        {
            if (trait == null) return 0f;
            float value = trait.marketValueOffset;
            if (trait.statOffsets != null)
                value += trait.statOffsets.GetStatOffsetFromList(StatDefOf.MarketValue);
            return value;
        }

        /// <summary>
        /// 把原版 WeaponTraitDef 折算成纯逻辑信号（字段口径覆盖 Odyssey 与 Royalty 两套特性定义）。
        /// </summary>
        private static WeaponTraitSignals ToSignals(WeaponTraitDef trait)
        {
            WeaponTraitSignals signals = new WeaponTraitSignals();
            if (trait == null) return signals;

            signals.Value = GetTraitValue(trait);
            signals.HasNonCosmeticStatModifier =
                HasNonCosmeticModifier(trait.statOffsets) || HasNonCosmeticModifier(trait.statFactors);
            signals.HasGameplayEffect =
                (trait.equippedStatOffsets != null && trait.equippedStatOffsets.Count > 0)
                || (trait.equippedHediffs != null && trait.equippedHediffs.Count > 0)
                || (trait.bondedHediffs != null && trait.bondedHediffs.Count > 0)
                || trait.bondedThought != null
                || trait.killThought != null
                || trait.damageDefOverride != null
                || (trait.extraDamages != null && trait.extraDamages.Count > 0)
                || trait.abilityProps != null
                || !Mathf.Approximately(trait.additionalStoppingPower, 0f)
                || !Mathf.Approximately(trait.burstShotSpeedMultiplier, 1f)
                || !Mathf.Approximately(trait.burstShotCountMultiplier, 1f)
                || trait.ignoresAccuracyMaluses
                || trait.neverBond
                || (trait.workerClass != null && trait.workerClass != typeof(WeaponTraitWorker));
            return signals;
        }

        private static bool HasNonCosmeticModifier(List<StatModifier> modifiers)
        {
            if (modifiers == null) return false;
            for (int i = 0; i < modifiers.Count; i++)
            {
                StatModifier modifier = modifiers[i];
                if (modifier == null || modifier.stat == null) continue;
                if (modifier.stat == StatDefOf.MarketValue || modifier.stat == StatDefOf.Beauty) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 特性是否算战斗特性（非纯装饰）：带非美观/市价属性修正或任何玩法效果即算。
        /// 镶金/镶玉/丑陋等只影响 Beauty / MarketValue 的特性返回 false，
        /// 不再把带 Beauty 的装饰特性误判为战斗特性。
        /// </summary>
        public static bool IsCombatTrait(WeaponTraitDef trait)
        {
            if (trait == null) return false;
            return WeaponTraitPolicy.IsCombatTrait(ToSignals(trait));
        }

        /// <summary>
        /// 拼接武器特性名称与价值，供调试日志说明“为什么这件特化武器更好”。
        /// 战斗特性标注价格，装饰特性标注“(装饰)”，便于核对优先级来源。
        /// </summary>
        public static string DescribeTraits(ThingWithComps weapon)
        {
            if (weapon == null) return string.Empty;

            StringBuilder sb = new StringBuilder();
            try
            {
                if (ModsConfig.OdysseyActive)
                {
                    CompUniqueWeapon unique = weapon.TryGetComp<CompUniqueWeapon>();
                    if (unique != null) AppendTraitLabels(unique.TraitsListForReading, sb);
                }

                if (ModsConfig.RoyaltyActive)
                {
                    CompBladelinkWeapon blade = weapon.TryGetComp<CompBladelinkWeapon>();
                    if (blade != null) AppendTraitLabels(blade.TraitsListForReading, sb);
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 武器特性名称读取失败: " + ex.Message,
                    (weapon.thingIDNumber ^ (TraitErrorSalt + 4)));
            }
            return sb.ToString();
        }

        private static void AppendTraitLabels(List<WeaponTraitDef> traits, StringBuilder sb)
        {
            if (traits == null) return;
            for (int i = 0; i < traits.Count; i++)
            {
                WeaponTraitDef trait = traits[i];
                if (trait == null) continue;
                if (sb.Length > 0) sb.Append('/');
                sb.Append(string.IsNullOrEmpty(trait.label) ? trait.defName : trait.label);
                if (IsCombatTrait(trait))
                    sb.Append('(').Append(GetTraitValue(trait).ToString("+0.#;-0.#")).Append(')');
                else
                    sb.Append("(装饰)");
            }
        }

        /// <summary>武器是否已绑定/生物编码给其他 Pawn，不能拿走。</summary>
        public static bool IsLockedToOtherPawn(ThingWithComps weapon, Pawn pawn)
        {
            if (weapon == null) return false;
            try
            {
                CompBiocodable biocodable = weapon.TryGetComp<CompBiocodable>();
                if (biocodable != null && biocodable.Biocoded && biocodable.CodedPawn != null && biocodable.CodedPawn != pawn)
                    return true;
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 武器生物编码检查失败: " + ex.Message,
                    (weapon.thingIDNumber ^ (TraitErrorSalt + 1)));
                return true;
            }
            return false;
        }

        /// <summary>当前主武器是否是已绑定给该 Pawn 的人格武器：绑定后不应尝试替换。</summary>
        public static bool IsBondedPersona(ThingWithComps weapon, Pawn pawn)
        {
            if (weapon == null || pawn == null) return false;
            if (!ModsConfig.RoyaltyActive) return false;
            try
            {
                CompBladelinkWeapon blade = weapon.TryGetComp<CompBladelinkWeapon>();
                return blade != null && blade.Biocoded && blade.CodedPawn == pawn;
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 人格武器绑定检查失败: " + ex.Message,
                    (weapon.thingIDNumber ^ (TraitErrorSalt + 2)));
                return true;
            }
        }

        /// <summary>人格武器带“嫉妒”特性时，会拒绝其他武器；已绑定时直接跳过该 Pawn 的换装。</summary>
        public static bool HasJealousTrait(ThingWithComps weapon)
        {
            if (weapon == null || !ModsConfig.RoyaltyActive) return false;
            try
            {
                CompBladelinkWeapon blade = weapon.TryGetComp<CompBladelinkWeapon>();
                if (blade == null || blade.TraitsListForReading == null) return false;
                List<WeaponTraitDef> traits = blade.TraitsListForReading;
                for (int i = 0; i < traits.Count; i++)
                {
                    if (traits[i] == null) continue;
                    if (string.Equals(traits[i].defName, "Jealous", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[AutoEverything] 人格武器特性检查失败: " + ex.Message,
                    (weapon.thingIDNumber ^ (TraitErrorSalt + 3)));
            }
            return false;
        }
    }
}
