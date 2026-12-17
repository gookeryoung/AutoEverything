using System;
using System.Collections.Generic;
using System.Globalization;

namespace AutoEverything.Core
{
    /// <summary>自定义评级条目（ADR 0003）：thingIDNumber + 档位 + 创建时的名字快照。</summary>
    internal struct CustomTierEntry
    {
        public int ThingId;
        public CombatTier Tier;
        public string Name;
    }

    /// <summary>迁移旧条目时用于匹配的 Pawn 最小标识（纯数据，避免依赖 Verse/Pawn）。</summary>
    internal struct CustomTierPawnKey
    {
        public int ThingId;
        public string Name;
    }

    /// <summary>
    /// 自定义评级纯逻辑（ADR 0003，不依赖 Verse/UnityEngine）：
    /// - 新格式：thingIDNumber|档次枚举名|名字快照（前两个 | 为分隔符，名字内 | 原样保留）
    /// - 旧格式：档次#名字（第一个 # 切分，名字内 # 原样保留）
    /// - 命中条件：thingIDNumber 相等且名字快照完全一致
    /// - 旧条目迁移：按名字匹配全部同名 Pawn，同一名字多条旧条目时后者覆盖前者
    /// </summary>
    internal static class CustomTierRules
    {
        /// <summary>格式化新条目；lookupName 为空时仍按格式输出，但 <see cref="TryParse"/> 会拒绝空名字。</summary>
        public static string Format(int thingId, CombatTier tier, string lookupName)
        {
            return thingId.ToString(CultureInfo.InvariantCulture) + "|" + tier + "|" + (lookupName ?? string.Empty);
        }

        /// <summary>
        /// 解析新格式字符串。非法条目（缺少分隔符、非法 ID、非法档位、空名字）返回 false。
        /// 名字可为任意字符（含 | 与 #），不裁剪空白。
        /// </summary>
        public static bool TryParse(string raw, out CustomTierEntry entry)
        {
            entry = default(CustomTierEntry);
            if (string.IsNullOrEmpty(raw)) return false;

            int sep1 = raw.IndexOf('|');
            if (sep1 <= 0) return false;
            int sep2 = raw.IndexOf('|', sep1 + 1);
            if (sep2 <= sep1 + 1) return false;

            string idStr = raw.Substring(0, sep1);
            int thingId;
            if (!int.TryParse(idStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out thingId)
                || thingId <= 0)
                return false;

            string tierStr = raw.Substring(sep1 + 1, sep2 - sep1 - 1);
            CombatTier tier;
            if (!TryParseTier(tierStr, out tier)) return false;

            string name = raw.Substring(sep2 + 1);
            if (name.Length == 0) return false;

            entry = new CustomTierEntry { ThingId = thingId, Tier = tier, Name = name };
            return true;
        }

        /// <summary>命中判定：同一存档内 ID 唯一，名字快照用于阻止跨存档同 ID 误命中与改名串用。</summary>
        public static bool Matches(CustomTierEntry entry, int thingId, string lookupName)
        {
            if (entry.ThingId != thingId) return false;
            return string.Equals(entry.Name ?? string.Empty, lookupName ?? string.Empty, StringComparison.Ordinal);
        }

        /// <summary>解析旧格式「档次#名字」（与旧 RebuildCustomTierMap 口径一致：取第一个 # 切分）。</summary>
        public static bool TryParseLegacy(string raw, out CombatTier tier, out string name)
        {
            tier = CombatTier.X;
            name = null;
            if (string.IsNullOrEmpty(raw)) return false;

            int sep = raw.IndexOf('#');
            if (sep <= 0 || sep >= raw.Length - 1) return false;

            if (!TryParseTier(raw.Substring(0, sep), out tier)) return false;
            name = raw.Substring(sep + 1);
            return true;
        }

        /// <summary>
        /// 旧条目迁移筛选（纯列表输入）：
        /// - 按 Pawn 名字建索引，命中名字时为该名字下的每个 Pawn 生成一条新条目（重名全部迁移）
        /// - 同一名字多条旧条目时后者覆盖前者（与旧字典赋值顺序一致）
        /// - 未匹配（含非法旧条目）逐条计入 unmatchedCount
        /// </summary>
        public static List<string> MigrateLegacy(IReadOnlyList<string> legacyEntries,
            IReadOnlyList<CustomTierPawnKey> pawns, out int unmatchedCount)
        {
            List<string> result = new List<string>();
            unmatchedCount = 0;
            if (legacyEntries == null || legacyEntries.Count == 0) return result;

            Dictionary<string, List<int>> idsByName = new Dictionary<string, List<int>>();
            if (pawns != null)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    CustomTierPawnKey pawn = pawns[i];
                    if (string.IsNullOrEmpty(pawn.Name)) continue;
                    List<int> ids;
                    if (!idsByName.TryGetValue(pawn.Name, out ids))
                    {
                        ids = new List<int>();
                        idsByName[pawn.Name] = ids;
                    }
                    if (!ids.Contains(pawn.ThingId)) ids.Add(pawn.ThingId);
                }
            }

            Dictionary<string, CombatTier> tierByName = new Dictionary<string, CombatTier>();
            List<string> orderedMatchedNames = new List<string>();
            for (int i = 0; i < legacyEntries.Count; i++)
            {
                CombatTier tier;
                string name;
                if (!TryParseLegacy(legacyEntries[i], out tier, out name))
                {
                    unmatchedCount++;
                    continue;
                }
                List<int> ids;
                if (!idsByName.TryGetValue(name, out ids) || ids.Count == 0)
                {
                    unmatchedCount++;
                    continue;
                }
                if (!tierByName.ContainsKey(name)) orderedMatchedNames.Add(name);
                // 同一名字多条旧条目：后写覆盖前写
                tierByName[name] = tier;
            }

            for (int i = 0; i < orderedMatchedNames.Count; i++)
            {
                string name = orderedMatchedNames[i];
                List<int> ids = idsByName[name];
                CombatTier tier = tierByName[name];
                for (int j = 0; j < ids.Count; j++)
                    result.Add(Format(ids[j], tier, name));
            }
            return result;
        }

        /// <summary>严格解析档位枚举名：只接受枚举名称且大小写一致（拒绝数字串与未定义值）。</summary>
        private static bool TryParseTier(string raw, out CombatTier tier)
        {
            tier = CombatTier.X;
            if (string.IsNullOrEmpty(raw)) return false;
            if (!Enum.TryParse(raw, false, out tier)) return false;
            if (!Enum.IsDefined(typeof(CombatTier), tier)) return false;
            return string.Equals(raw, tier.ToString(), StringComparison.Ordinal);
        }
    }
}