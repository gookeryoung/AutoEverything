using System.Collections.Generic;
using RimWorld;
using Verse;
using AutoEverything.RoleEvaluation;

namespace AutoEverything.Core
{
    /// <summary>
    /// AESettings 的评级标签部分（partial）。
    /// 职责：殖民者 Nick 评级前缀的"应用/清除/排序"逻辑，以及殖民者栏重排。
    /// 持久化字段（tierTagOriginals / tierTagOriginalEntries）的 Scribe 读写仍在主文件 ExposeData 中，
    /// 此处仅提供运行时操作方法。
    /// </summary>
    public partial class AESettings
    {
        // ===================== 全局评级标签 =====================
        // 设计：玩家点击"全局人物评级"按钮后，自动给所有殖民者的 Nick 加上评级前缀，
        //   格式："S#王五"（最终档 S + # + 原 Nick）
        //   最终档 = GetCombatTier：命中自定义评级时用自定义档，否则用系统档（含配偶豁免）
        //   用户决策：自定义评级设置后，名称以自定义为主（前缀显示自定义档）
        // 用 thingIDNumber → 原 Nick 映射保存原名，便于恢复
        // 持久化：通过 tierTagOriginalEntries 存档，避免重启后丢失导致误剥离玩家手动改的 Nick
        private static readonly Dictionary<int, string> tierTagOriginals = new Dictionary<int, string>();
        // 存档载体：List<string> 格式 "thingIDNumber|原Nick"，加载后重建字典
        // 显式初始化器：保证 SyncTierTagOriginalEntries 在 ExposeData 之前被调用也不 NRE（理论防御）
        private static List<string> tierTagOriginalEntries = new List<string>();
        private const string TIER_TAG_PREFIX_SEPARATOR = "#";

        // 殖民者栏排序 Role 缓存：Role 不在 TierCacheService 范围，仍需独立预计算
        // Tier/Value 缓存统一走 TierCacheService（排序前 Invalidate 保证最新）
        private static readonly Dictionary<Pawn, int> sortRoleCache = new Dictionary<Pawn, int>();

        /// <summary>
        /// 复位运行时缓存：换档/读档/新开局时由 <see cref="RuntimeState"/> 调用。
        /// 只清运行时的 Pawn 键缓存，不触碰 tierTagOriginals 等 ModSettings 持久数据。
        /// </summary>
        internal static void ResetRuntimeCaches()
        {
            sortRoleCache.Clear();
            InvalidateCustomTierRoster();
        }

        /// <summary>
        /// 给评级范围内的 Pawn 加上评级前缀，格式 "S#王五"。
        /// 范围由【自动】→ 人员评级页配置：殖民者（含食尸鬼）/ 访问者 / 奴隶与囚犯，默认全开。
        /// 已加过前缀的会先剥离再重加，保证评级最新。
        /// 跳过动物、机械族、未成年。
        /// 注：食尸鬼也按相同规则评级，但不参与装备分配——玩家可一眼分辨其价值。
        /// 评级档位取 GetCombatTier：命中自定义评级时用自定义档，否则用系统档（含配偶豁免）。
        /// </summary>
        public static int ApplyTierTagsToAllPawns()
        {
            int touched = 0;
            bool dictModified = false;  // 字典是否被修改，用于决定是否同步存档载体
            // 按范围配置收集 Pawn（统一走 PawnCollector，避免两处收集逻辑重复）
            List<Pawn> pawns = PawnCollector.AllManagedPawns();

            foreach (Pawn pawn in pawns)
            {
                if (!PawnSuitabilityChecker.CanManageGear(pawn)) continue;
                // 注：食尸鬼不再排除——用户要求食尸鬼也评级

                NameTriple nt = pawn.Name as NameTriple;
                if (nt == null) continue;

                string currentNick = nt.Nick ?? string.Empty;
                // 剥离已有评级前缀，得到"纯净名"
                string cleanNick = TierTagHelper.Strip(currentNick);

                // 首次应用：保存原名到字典（若已存在则保留最早的）
                int pid = pawn.thingIDNumber;
                if (!tierTagOriginals.ContainsKey(pid))
                {
                    tierTagOriginals[pid] = cleanNick;
                    dictModified = true;
                }
                else
                {
                    // 已保存过原名，使用保存值作为"纯净名"
                    cleanNick = tierTagOriginals[pid];
                }

                // 计算最终评级：命中自定义评级时用自定义档，否则用系统档（含配偶豁免）
                // 用户决策：自定义评级设置后，名称以自定义为主（前缀显示自定义档）
                // 走 TierCacheService 缓存（缓解卡滞 2026-08-15）：裸调 GetCombatTier 含
                // 配偶豁免递归 + 9 技能查询，每 3000 tick 全量重算纯浪费；
                // 名字着色每帧路径已填充同一缓存，此处大概率命中
                CombatTier tier = TierCacheService.GetTier(pawn);
                string newNick = tier + TIER_TAG_PREFIX_SEPARATOR + cleanNick;

                if (newNick != currentNick)
                {
                    pawn.Name = new NameTriple(nt.First, newNick, nt.Last);
                    touched++;
                }
            }
            // 字典被修改时同步存档载体，避免存档丢失新增殖民者的原名映射
            // （Clear 调用方依赖 tierTagOriginalEntries 重建 tierTagOriginals；
            //  不同步会导致加载存档后对新增殖民者走 Strip 解析，玩家手动改的 "S#王五" 格式 Nick 会被错误剥离）
            if (dictModified)
            {
                SyncTierTagOriginalEntries();
            }
            return touched;
        }

        /// <summary>
        /// 清除所有曾被本 MOD 加过评级前缀的 Pawn Nick，恢复原名。
        /// 使用 <see cref="PawnCollector.AllTaggablePawns"/> 忽略范围开关——
        /// 玩家收窄评级范围后，仍能清理先前已加的前缀。
        /// 优先从 tierTagOriginals 取原名；若字典无（重启后），尝试从 Nick 解析剥离。
        /// </summary>
        public static int ClearTierTagsFromAllPawns()
        {
            int touched = 0;
            List<Pawn> pawns = PawnCollector.AllTaggablePawns();

            foreach (Pawn pawn in pawns)
            {
                NameTriple nt = pawn.Name as NameTriple;
                if (nt == null) continue;

                string currentNick = nt.Nick ?? string.Empty;
                if (!TierTagHelper.HasPrefix(currentNick)) continue;

                int pid = pawn.thingIDNumber;
                string cleanNick;
                if (tierTagOriginals.TryGetValue(pid, out string saved))
                {
                    cleanNick = saved;
                }
                else
                {
                    cleanNick = TierTagHelper.Strip(currentNick);
                }

                if (cleanNick != currentNick)
                {
                    pawn.Name = new NameTriple(nt.First, cleanNick, nt.Last);
                    touched++;
                }
            }
            tierTagOriginals.Clear();
            SyncTierTagOriginalEntries();
            return touched;
        }

        /// <summary>
        /// 应用评级前缀并按 Mod 选项配置的默认排序重排殖民者栏。
        /// 玩家在 Mod 选项里配置 defaultSortMode，ITab "全局人物评级"按钮调用此方法。
        /// None 模式下仅应用前缀不重排。
        /// 例外：殖民者栏角色分组开启时不再重排——分组连续性由角色分组自愈保证，
        /// 组内顺序完全保留玩家拖拽结果，评分变化不应打乱已排好的人员顺序。
        /// </summary>
        public static int ApplyTierTagsWithDefaultSort()
        {
            int touched = ApplyTierTagsToAllPawns();

            if (groupColonistBarByRole)
            {
                // 这里绝不能调用 ReorderColonistBar：它只重排自由殖民者，
                // 而分组还包含奴隶/食尸鬼，重写自由殖民者的 displayOrder 会把
                // 这些成员的组内位置挤乱。改为置脏让分组自愈（仅在角色序回退时重写）
                if (Find.ColonistBar != null) Find.ColonistBar.MarkColonistsDirty();
                return touched;
            }

            switch (defaultSortMode)
            {
                case ColonistBarSortMode.None:
                    // 不重排：保留殖民者栏原顺序
                    break;
                case ColonistBarSortMode.ByTierThenValue:
                    ReorderColonistBar(ComparePawnByTierThenSkillDesc);
                    break;
                case ColonistBarSortMode.ByRoleThenTier:
                    ReorderColonistBar(ComparePawnByRoleThenTierDesc);
                    break;
            }
            return touched;
        }

        /// <summary>
        /// 重排殖民者栏：按比较器排序后写入 displayOrder，刷新殖民者栏。
        /// RimWorld 殖民者栏顺序由 Pawn.playerSettings.displayOrder 决定，
        /// 修改后调 Find.ColonistBar.MarkColonistsDirty() 刷新缓存。
        /// 注意：displayOrder 仅在同一 map/caravan group 内有效，跨 group 顺序由地图/旅商顺序决定。
        /// </summary>
        private static void ReorderColonistBar(System.Comparison<Pawn> comparison)
        {
            var pawns = new List<Pawn>();
            foreach (Pawn pawn in PawnsFinder.AllMaps_FreeColonists)
            {
                if (pawn != null && pawn.playerSettings != null)
                    pawns.Add(pawn);
            }

            // 玩家点按钮触发，需立即反映当前评级/价值：失效 TierCacheService 中相关 Pawn 的缓存
            // Role 不在 TierCacheService 范围，仍需独立预计算
            for (int i = 0; i < pawns.Count; i++)
                TierCacheService.Invalidate(pawns[i]);

            sortRoleCache.Clear();
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                sortRoleCache[p] = AESettings.GetRoleGroupOrder(RoleDetector.DetectRoleGroup(p));
            }

            pawns.Sort(comparison);

            for (int i = 0; i < pawns.Count; i++)
            {
                pawns[i].playerSettings.displayOrder = i;
            }

            Find.ColonistBar.MarkColonistsDirty();
        }

        /// <summary>
        /// 评级降序比较器：先按 CombatTier 降序（SSS→SS→S→A→B→C→D→X），
        /// 同档内按 9 大核心技能等级和降序。
        /// 设计意图：和平主义者（X 档）即使技能高也排在最右，
        /// 避免高技能的 X 档殖民者挤占 S/A 档位置。
        /// </summary>
        private static int ComparePawnByTierThenSkillDesc(Pawn a, Pawn b)
        {
            // CombatTier 枚举值：X=0, D=1, C=2, B=3, A=4, S=5，降序即 S 在前
            CombatTier ta = TierCacheService.GetTier(a);
            CombatTier tb = TierCacheService.GetTier(b);
            if (ta != tb) return tb.CompareTo(ta);
            return CombatEvaluator.ComputeCoreSkillLevelSum(b)
                .CompareTo(CombatEvaluator.ComputeCoreSkillLevelSum(a));
        }

        /// <summary>
        /// 角色分组优先级 + 评级降序比较器。
        /// 分组顺序：前排(0) → 射手(1) → 工人(2) → 贸易(3) → 其他(4)。
        /// 同分组内按评级降序（S→A→B→C→D→X），同档内按核心技能等级和降序。
        /// </summary>
        private static int ComparePawnByRoleThenTierDesc(Pawn a, Pawn b)
        {
            int ra = sortRoleCache[a];
            int rb = sortRoleCache[b];
            if (ra != rb) return ra.CompareTo(rb);
            return ComparePawnByTierThenSkillDesc(a, b);
        }

        /// <summary>
        /// 获取排序模式的可读标签（用于设置界面按钮与 FloatMenu 选项）。
        /// </summary>
        private static string GetSortModeLabel(ColonistBarSortMode mode)
        {
            return ("AE_SortMode_" + mode).Translate();
        }

        /// <summary>
        /// 把 tierTagOriginals 字典同步到存档载体 tierTagOriginalEntries。
        /// 在 Apply/Clear 后调用，确保下次存档时持久化最新状态。
        /// </summary>
        private static void SyncTierTagOriginalEntries()
        {
            tierTagOriginalEntries.Clear();
            foreach (var kvp in tierTagOriginals)
            {
                // 格式 "thingIDNumber|原Nick"，原 Nick 不应含 | 字符（RimWorld Nick 通常不含）
                tierTagOriginalEntries.Add(kvp.Key + "|" + kvp.Value);
            }
        }

        /// <summary>
        /// 检查 Nick 是否已有评级前缀（格式：单字母 + #）。
        /// 公开供 AEDebug.Label 调用，避免 Nick 已被"全局人物评级"按钮改名后
        /// 再次拼接出 "S#S#王五" 双重前缀。
        /// </summary>
        public static bool HasTierTagPrefixOnLabel(string label)
        {
            return TierTagHelper.HasPrefix(label);
        }
    }
}
