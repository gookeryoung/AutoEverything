using System;
using System.Collections.Generic;
using AutoEverything.Core;

namespace AutoEverything.Tests
{
    /// <summary>
    /// 自定义评级纯逻辑契约（ADR 0003 P0）：
    /// Format/TryParse 往返、分隔符与非法条目、Matches 匹配矩阵、旧格式解析、旧条目迁移筛选。
    /// </summary>
    public static class CustomTierRulesTests
    {
        public static int RunAll()
        {
            int failures = 0;
            int total = 0;

            // ── Format / TryParse 往返 ──
            string normal = CustomTierRules.Format(12345, CombatTier.S, "王五");
            CheckString(normal, "12345|S|王五", "Format 输出 id|档次|名字", ref failures, ref total);
            CustomTierEntry entry;
            CheckBool(CustomTierRules.TryParse(normal, out entry), true, "TryParse 正常条目成功", ref failures, ref total);
            CheckInt(entry.ThingId, 12345, "TryParse 还原 ThingId", ref failures, ref total);
            CheckInt((int)entry.Tier, (int)CombatTier.S, "TryParse 还原档位", ref failures, ref total);
            CheckString(entry.Name, "王五", "TryParse 还原名字", ref failures, ref total);

            // 名字包含 | 与 #、空格：只按前两个 | 切分，其余原样保留
            string special = CustomTierRules.Format(7, CombatTier.SS, "A|B#C 丁");
            CheckBool(CustomTierRules.TryParse(special, out entry), true, "名字含 |/# 的条目可解析", ref failures, ref total);
            CheckString(entry.Name, "A|B#C 丁", "名字中的 | 原样保留", ref failures, ref total);

            string hashOnly = CustomTierRules.Format(8, CombatTier.A, "a#b#c");
            CheckBool(CustomTierRules.TryParse(hashOnly, out entry), true, "名字含 # 的条目可解析", ref failures, ref total);
            CheckString(entry.Name, "a#b#c", "名字中的 # 原样保留", ref failures, ref total);

            // 空名字：Format 输出空名字串，但 TryParse 拒绝空名字
            string emptyName = CustomTierRules.Format(9, CombatTier.C, "");
            CheckString(emptyName, "9|C|", "Format 空名字输出", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse(emptyName, out entry), false, "TryParse 拒绝空名字", ref failures, ref total);

            // ── 非法条目 ──
            CheckBool(CustomTierRules.TryParse(null, out entry), false, "TryParse(null) 拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("", out entry), false, "TryParse 空串拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("123|S", out entry), false, "缺第二个分隔符拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("|S|王五", out entry), false, "空 ID 拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("123||王五", out entry), false, "空档位拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("abc|S|王五", out entry), false, "非数字 ID 拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("0|S|王五", out entry), false, "非正 ID 拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("-5|S|王五", out entry), false, "负 ID 拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("123|ZZ|王五", out entry), false, "非法档位拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("123|s|王五", out entry), false, "小写档位拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("123|5|王五", out entry), false, "数字档位拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParse("123|99|王五", out entry), false, "未定义数字档位拒绝", ref failures, ref total);

            // ── Matches 匹配矩阵 ──
            CustomTierEntry target = new CustomTierEntry { ThingId = 42, Tier = CombatTier.S, Name = "王五" };
            CheckBool(CustomTierRules.Matches(target, 42, "王五"), true, "同 ID 同名命中", ref failures, ref total);
            CheckBool(CustomTierRules.Matches(target, 42, "李四"), false, "同 ID 异名不命中", ref failures, ref total);
            CheckBool(CustomTierRules.Matches(target, 43, "王五"), false, "异 ID 同名不命中", ref failures, ref total);
            CheckBool(CustomTierRules.Matches(target, 43, "李四"), false, "异 ID 异名不命中", ref failures, ref total);
            CheckBool(CustomTierRules.Matches(target, 42, null), false, "空名字不命中", ref failures, ref total);

            // ── 旧格式解析（档次#名字，第一个 # 切分）──
            CombatTier legacyTier;
            string legacyName;
            CheckBool(CustomTierRules.TryParseLegacy("S#王五", out legacyTier, out legacyName), true,
                "旧格式 S#王五 可解析", ref failures, ref total);
            CheckInt((int)legacyTier, (int)CombatTier.S, "旧格式档位 S", ref failures, ref total);
            CheckString(legacyName, "王五", "旧格式名字 王五", ref failures, ref total);
            CheckBool(CustomTierRules.TryParseLegacy("A#a#b", out legacyTier, out legacyName), true,
                "旧格式名字含 # 可解析", ref failures, ref total);
            CheckInt((int)legacyTier, (int)CombatTier.A, "旧格式档位 A", ref failures, ref total);
            CheckString(legacyName, "a#b", "旧格式保留第一个 # 后的全部内容", ref failures, ref total);
            CheckBool(CustomTierRules.TryParseLegacy("SS#|x|", out legacyTier, out legacyName), true,
                "旧格式名字含 | 可解析", ref failures, ref total);
            CheckString(legacyName, "|x|", "旧格式名字中的 | 原样保留", ref failures, ref total);
            CheckBool(CustomTierRules.TryParseLegacy("ZZ#王五", out legacyTier, out legacyName), false,
                "旧格式非法档位拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParseLegacy("s#王五", out legacyTier, out legacyName), false,
                "旧格式小写档位拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParseLegacy("5#王五", out legacyTier, out legacyName), false,
                "旧格式数字档位拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParseLegacy("S#", out legacyTier, out legacyName), false,
                "旧格式空名字拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParseLegacy("#王五", out legacyTier, out legacyName), false,
                "旧格式空档位拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParseLegacy("S王五", out legacyTier, out legacyName), false,
                "旧格式缺少 # 拒绝", ref failures, ref total);
            CheckBool(CustomTierRules.TryParseLegacy(null, out legacyTier, out legacyName), false,
                "旧格式 null 拒绝", ref failures, ref total);

            // ── 旧条目迁移筛选（纯列表输入）──
            int unmatched;
            List<CustomTierPawnKey> pawns = new List<CustomTierPawnKey>
            {
                new CustomTierPawnKey { ThingId = 101, Name = "王五" },
                new CustomTierPawnKey { ThingId = 102, Name = "王五" },
                new CustomTierPawnKey { ThingId = 103, Name = "李四" }
            };
            List<string> migrated = CustomTierRules.MigrateLegacy(new List<string> { "S#王五" }, pawns, out unmatched);
            CheckInt(migrated.Count, 2, "同名两个 Pawn 迁移生成两条", ref failures, ref total);
            CheckString(migrated[0], "101|S|王五", "先出现的同名 Pawn 条目", ref failures, ref total);
            CheckString(migrated[1], "102|S|王五", "后出现的同名 Pawn 条目", ref failures, ref total);
            CheckInt(unmatched, 0, "全部匹配时未匹配计数为 0", ref failures, ref total);

            // 同名多条旧条目：后者覆盖前者，仅生成最终档位条目
            migrated = CustomTierRules.MigrateLegacy(new List<string> { "A#王五", "SS#王五" }, pawns, out unmatched);
            CheckInt(migrated.Count, 2, "同名多条旧条目只按最终档位生成", ref failures, ref total);
            CheckString(migrated[0], "101|SS|王五", "后者覆盖前者（第一人）", ref failures, ref total);
            CheckString(migrated[1], "102|SS|王五", "后者覆盖前者（第二人）", ref failures, ref total);
            CheckInt(unmatched, 0, "覆盖条目不计入未匹配", ref failures, ref total);

            // 未匹配与非法条目逐条计数，不影响其他匹配项
            migrated = CustomTierRules.MigrateLegacy(
                new List<string> { "S#无人", "A#李四", "ZZ#王五", "S#无人" }, pawns, out unmatched);
            CheckInt(migrated.Count, 1, "仅匹配项生成条目", ref failures, ref total);
            CheckString(migrated[0], "103|A|李四", "匹配名字生成正确条目", ref failures, ref total);
            CheckInt(unmatched, 3, "未匹配与非法旧条目逐条计入", ref failures, ref total);

            // 重复 Pawn 键（同 ID 同名）去重；空 Pawn 名字忽略
            List<CustomTierPawnKey> dupPawns = new List<CustomTierPawnKey>
            {
                new CustomTierPawnKey { ThingId = 201, Name = "赵六" },
                new CustomTierPawnKey { ThingId = 201, Name = "赵六" },
                new CustomTierPawnKey { ThingId = 202, Name = "" }
            };
            migrated = CustomTierRules.MigrateLegacy(new List<string> { "B#赵六" }, dupPawns, out unmatched);
            CheckInt(migrated.Count, 1, "同 ID 重复 Pawn 键迁移去重", ref failures, ref total);
            CheckString(migrated[0], "201|B|赵六", "同名重复键保留单条", ref failures, ref total);

            // 空输入与无 Pawn 时全部计未匹配
            migrated = CustomTierRules.MigrateLegacy(null, pawns, out unmatched);
            CheckInt(migrated.Count, 0, "legacy 为 null 返回空", ref failures, ref total);
            CheckInt(unmatched, 0, "legacy 为 null 未匹配为 0", ref failures, ref total);
            migrated = CustomTierRules.MigrateLegacy(new List<string> { "S#王五" }, null, out unmatched);
            CheckInt(migrated.Count, 0, "无 Pawn 时无迁移条目", ref failures, ref total);
            CheckInt(unmatched, 1, "无 Pawn 时旧条目计未匹配", ref failures, ref total);

            Console.WriteLine($"[CustomTierRules] {total - failures}/{total} passed");
            return failures;
        }

        private static void CheckBool(bool actual, bool expected, string name, ref int failures, ref int total)
        {
            total++;
            if (actual == expected) return;
            failures++;
            Console.WriteLine($"  [FAIL] CustomTierRules/{name}: expected={expected}, actual={actual}");
        }

        private static void CheckInt(int actual, int expected, string name, ref int failures, ref int total)
        {
            total++;
            if (actual == expected) return;
            failures++;
            Console.WriteLine($"  [FAIL] CustomTierRules/{name}: expected={expected}, actual={actual}");
        }

        private static void CheckString(string actual, string expected, string name, ref int failures, ref int total)
        {
            total++;
            if (actual == expected) return;
            failures++;
            Console.WriteLine($"  [FAIL] CustomTierRules/{name}: expected='{expected}', actual='{actual}'");
        }
    }
}