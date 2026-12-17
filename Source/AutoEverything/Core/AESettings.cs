using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using AutoEverything.RoleEvaluation;

namespace AutoEverything.Core
{
    /// <summary>
    /// 主 Mod 设置：开关、评级阈值、自定义评级、Mod 选项窗口。
    /// 评级标签相关逻辑（Nick 前缀应用/清除、殖民者栏重排）见 <see cref="AESettings.TierTag.cs"/>。
    /// </summary>
    public partial class AESettings : ModSettings
    {
        // 主开关
        public static bool enabled = true;
        public static bool autoWorkEnabled = true;       // AutoWork 自动工作分配主开关
        public static bool autoTierTag = true;           // 人员自动评级（周期触发 + 新增人员触发）
        public static bool autoMarkPawn = true;           // 高价值自动标记（S+ 人类单位扫描通知 + 殖民者栏角色定位图标：前排/远程/手工/贸易，事件触发 + ITab 切换全局重扫描）
        // 自动携带：默认关闭——携带是侵入性功能（会派发 HaulJob 打断当前工作），玩家主动开启更安全
        public static bool autoCarryEnabled = false;      // AutoCarry 自动携带（食物 x3 + 药品按政策 takeToInventory + S 档血清，周期 6000 tick + 战斗过滤 + 医疗守卫）

        // 用药方案自动配置：默认关闭——会修改殖民者的 DrugPolicy 分配（覆盖玩家手动设置），玩家主动开启更安全
        public static bool autoDrugPolicyEnabled = false; // AutoDrugPolicy 用药方案（AE-S/AE-AB/AE-CDX 三套政策按评级自动分配）

        // 自定义战斗评级识别码（ADR 0003）
        // 设计：玩家可为指定 Pawn 手动指定档次，跳过自动公式计算
        //   场景：玩家认为某个 S 档 Pawn 特别关键，强制锁为 S；
        //         或某 X 档小人有特殊价值，需提升到 A
        //   存档载体：List<string>，元素格式 "thingIDNumber|档次枚举名|名字快照"，如 "12345|S|王五"
        //   命中条件：thingIDNumber 相等且名字快照等于当前 GetPawnLookupName(pawn)（解决重名覆盖与跨存档串用）
        //   运行时：解析为 Dictionary<thingIDNumber, CustomTierEntry> 供快速查询
        //   命中自定义评级的 Pawn 跳过自动评级逻辑，直接采用指定档次
        public static List<string> customTierIdEntries = new List<string>();
        internal static readonly Dictionary<int, CustomTierEntry> customTierIndex = new Dictionary<int, CustomTierEntry>();
        // 旧存档兼容：仅 LoadingVars 时读取旧键 ae_customTierEntries（"档次#名字"），
        // 延迟到首次进入游戏会话后由 TryMigrateLegacyCustomTiers 按名字匹配当前可管理 Pawn 迁移；保存不再写旧键
        private static List<string> legacyCustomTierEntries = new List<string>();
        // 管理 UI 状态缓存：thingIDNumber → 当前可管理 Pawn 的纯净名；切页/换档时失效，避免每帧全量扫描
        private static readonly Dictionary<int, string> customTierRoster = new Dictionary<int, string>();
        private static bool customTierRosterValid;

        // 调试
        public static bool debugLogging = false;       // 详细日志开关

        // 殖民者栏默认排序方式：玩家在 Mod 选项里配置，
        // ITab "全局人物评级"按钮一键应用评级前缀并按此排序重排
        // 默认 ByTierThenValue：按评级 SABCDX 从左到右，最符合评级前缀的视觉直觉
        public static ColonistBarSortMode defaultSortMode = ColonistBarSortMode.ByTierThenValue;

        // 殖民者栏按角色分组：把头像按角色定位（格斗者/射手/医生/工人…）分成独立分组，
        // 复用原生分组框/组内拖拽，便于统一管理。默认关闭——改变殖民者栏视觉布局，玩家主动开启
        public static bool groupColonistBarByRole = false;

        // 殖民者栏头像标识图标（分组标记页可调）：
        // 显示开关控制是否绘制；条件字段为白名单——勾选且命中任一条件即显示该图标
        public static bool showRoleIconTough = true;
        public static bool showRoleIconRanged = true;
        public static bool showRoleIconWorker = true;
        public static bool showRoleIconTrader = true;

        // 伤痕标识：头像右下角竖条，1 条 = 1 处永久疤痕/缺失部位，最多 3 条
        public static bool showScarBars = true;

        public static bool iconRangedShootingSpecialist = true;
        public static bool iconRangedTriggerHappy = true;
        public static bool iconRangedShootingMajor = true;
        public static bool iconRangedShootingMinor = true;

        public static bool iconWorkerPacifist = true;
        public static bool iconWorkerProductionSpecialist = true;
        public static bool iconWorkerIndustrious = true;
        public static bool iconWorkerNeurotic = true;
        public static bool iconWorkerCraftingMajor = true;

        public static bool iconTraderMoralist = true;
        public static bool iconTraderBeauty = true;
        public static bool iconTraderSocialMajor = true;
        public static bool iconTraderSocialLevel8 = true;

        // 设置窗口滚动位置：内容超出窗口高度时使用
        private static Vector2 settingsScrollPos = Vector2.zero;

        // ── 设置变更写盘管线（仅运行时状态，不写入存档）──
        // 统一入口 NotifyChanged 只置脏标并刷新最后变更时间；
        // 实际写盘由 FlushSettings 按防抖策略触发（拖滑条期间不逐帧 IO），
        // 窗口关闭时 force=true 立即落盘。
        private static bool settingsDirty;
        private static bool tierCacheDirty;
        private static float settingsLastChangeRealtime;

        /// <summary>
        /// 统一变更入口：UI 修改任意设置后调用。
        /// 内存中的设置值立即生效；写盘被防抖到停止修改 ≥0.25s 后，窗口关闭时强制立即落盘。
        /// affectsTierRules 为 true 时在落盘时清空一次评级缓存（仅影响评级判定的参数）。
        /// </summary>
        public static void NotifyChanged(bool affectsTierRules)
        {
            settingsDirty = true;
            if (affectsTierRules) tierCacheDirty = true;
            settingsLastChangeRealtime = Time.realtimeSinceStartup;
        }

        /// <summary>
        /// 按防抖策略执行落盘：连续变更期间不写，静默 ≥0.25s 写一次；
        /// force=true（窗口关闭）忽略静默时长立即落盘；未置脏时不写。
        /// 评级缓存只在评级判定参数变化并实际落盘时清空一次。
        /// </summary>
        public static void FlushSettings(bool force)
        {
            float now = Time.realtimeSinceStartup;
            if (!SettingsFlushRules.ShouldFlush(settingsDirty, now, settingsLastChangeRealtime,
                    SettingsFlushRules.DefaultDebounceSeconds, force))
                return;

            settingsDirty = false;
            bool clearTierCache = tierCacheDirty;
            tierCacheDirty = false;

            AutoEverythingMod.settings?.Write();
            if (clearTierCache) TierCacheService.Clear();
        }

        public override void ExposeData()
        {
            // Scribe Key 统一加 ae_ 前缀，符合项目规范
            // 兼容旧存档：加载时先读无前缀旧键，再读 ae_ 新键（若存在则覆盖）
            // 保存时只写 ae_ 新键，旧存档升级后自动迁移
            LookCompat(ref enabled, "enabled", true);
            LookCompat(ref debugLogging, "debugLogging", false);
            LookCompat(ref autoWorkEnabled, "autoWorkEnabled", true);
            LookCompat(ref autoTierTag, "autoTierTag", true);
            LookCompat(ref autoMarkPawn, "autoMarkPawn", true);
            LookCompat(ref autoCarryEnabled, "autoCarryEnabled", false);
            LookCompat(ref autoDrugPolicyEnabled, "autoDrugPolicyEnabled", false);

            // 殖民者栏默认排序方式
            Scribe_Values.Look(ref defaultSortMode, "ae_defaultSortMode", ColonistBarSortMode.ByTierThenValue);
            // 旧存档可能保存了已移除的"按战斗价值"模式，统一迁移为按评级排序
            if (defaultSortMode == ColonistBarSortMode.ByCombatValue)
                defaultSortMode = ColonistBarSortMode.ByTierThenValue;

            // 殖民者栏按角色分组
            Scribe_Values.Look(ref groupColonistBarByRole, "ae_groupColonistBarByRole", false);

            // 殖民者栏头像标识图标：显示开关 + 白名单条件
            LookCompat(ref showRoleIconTough, "showRoleIconTough", true);
            LookCompat(ref showRoleIconRanged, "showRoleIconRanged", true);
            LookCompat(ref showRoleIconWorker, "showRoleIconWorker", true);
            LookCompat(ref showRoleIconTrader, "showRoleIconTrader", true);
            LookCompat(ref showScarBars, "showScarBars", true);
            LookCompat(ref iconRangedShootingSpecialist, "iconRangedShootingSpecialist", true);
            LookCompat(ref iconRangedTriggerHappy, "iconRangedTriggerHappy", true);
            LookCompat(ref iconRangedShootingMajor, "iconRangedShootingMajor", true);
            LookCompat(ref iconRangedShootingMinor, "iconRangedShootingMinor", true);
            LookCompat(ref iconWorkerPacifist, "iconWorkerPacifist", true);
            LookCompat(ref iconWorkerProductionSpecialist, "iconWorkerProductionSpecialist", true);
            LookCompat(ref iconWorkerIndustrious, "iconWorkerIndustrious", true);
            LookCompat(ref iconWorkerNeurotic, "iconWorkerNeurotic", true);
            LookCompat(ref iconWorkerCraftingMajor, "iconWorkerCraftingMajor", true);
            LookCompat(ref iconTraderMoralist, "iconTraderMoralist", true);
            LookCompat(ref iconTraderBeauty, "iconTraderBeauty", true);
            LookCompat(ref iconTraderSocialMajor, "iconTraderSocialMajor", true);
            LookCompat(ref iconTraderSocialLevel8, "iconTraderSocialLevel8", true);

            // 自定义评级（ADR 0003）：新键双向读写；旧键仅在 LoadingVars 时读入运行时列表，
            // 保存只写新键。旧条目在首次进入游戏会话后由 TryMigrateLegacyCustomTiers 按名字迁移。
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                customTierIdEntries = new List<string>();
                Scribe_Collections.Look(ref customTierIdEntries, "ae_customTierIdEntries", LookMode.Value);
                if (customTierIdEntries == null) customTierIdEntries = new List<string>();

                legacyCustomTierEntries = new List<string>();
                Scribe_Collections.Look(ref legacyCustomTierEntries, "ae_customTierEntries", LookMode.Value);
                if (legacyCustomTierEntries == null) legacyCustomTierEntries = new List<string>();
            }
            else if (Scribe.mode == LoadSaveMode.Saving)
            {
                if (customTierIdEntries == null) customTierIdEntries = new List<string>();
                Scribe_Collections.Look(ref customTierIdEntries, "ae_customTierIdEntries", LookMode.Value);
            }
            RebuildCustomTierIndex();

            // 全局评级标签原名映射持久化：避免重启后丢失导致误剥离玩家手动改的 Nick
            Scribe_Collections.Look(ref tierTagOriginalEntries, "ae_tierTagOriginals", LookMode.Value);
            if (tierTagOriginalEntries == null) tierTagOriginalEntries = new List<string>();
            // 加载后重建运行时字典
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                tierTagOriginals.Clear();
                foreach (string entry in tierTagOriginalEntries)
                {
                    if (string.IsNullOrEmpty(entry)) continue;
                    int sep = entry.IndexOf('|');
                    if (sep <= 0 || sep >= entry.Length - 1) continue;
                    if (!int.TryParse(entry.Substring(0, sep), out int pid)) continue;
                    string origNick = entry.Substring(sep + 1);
                    tierTagOriginals[pid] = origNick;
                }
            }

            // 判定参数（底部【自动】面板可调）：独立 partial 维护，见 AESettings.Judgement.cs
            ExposeJudgementData();

            // 自动装备配置：独立 partial 维护，见 AESettings.Equip.cs
            ExposeEquipData();

            base.ExposeData();
        }

        /// <summary>
        /// 兼容性 Scribe 读取：
        /// - 加载模式：先读无前缀旧键（兼容旧存档），再读 ae_ 新键（若存在则覆盖，缺失时保持旧键结果）
        /// - 保存模式：只写 ae_ 新键，实现自动迁移
        /// 关键：保存时必须传真实默认值——Scribe_Values 在 value == defaultValue 时会跳过写盘，
        /// 若把 value 自身当默认值传入，所有标量键将永远不会写入（曾导致开关重启丢失）
        /// </summary>
        private static void LookCompat(ref bool value, string key, bool defaultValue)
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                // 等于默认值时省略键；加载时键缺失自然回落默认值，语义自洽
                Scribe_Values.Look(ref value, "ae_" + key, defaultValue);
            }
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Scribe_Values.Look(ref value, key, defaultValue);
                Scribe_Values.Look(ref value, "ae_" + key, value);
            }
        }

        private static void LookCompat(ref float value, string key, float defaultValue)
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                Scribe_Values.Look(ref value, "ae_" + key, defaultValue);
            }
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Scribe_Values.Look(ref value, key, defaultValue);
                Scribe_Values.Look(ref value, "ae_" + key, value);
            }
        }

        /// <summary>
        /// 重建运行时索引：解析 customTierIdEntries 为 Dictionary&lt;thingIDNumber, CustomTierEntry&gt;。
        /// 在 ExposeData 之后与每次写入后调用，保持运行时数据一致；非法条目跳过。
        /// </summary>
        public static void RebuildCustomTierIndex()
        {
            customTierIndex.Clear();
            if (customTierIdEntries == null) return;
            for (int i = 0; i < customTierIdEntries.Count; i++)
            {
                CustomTierEntry entry;
                if (!CustomTierRules.TryParse(customTierIdEntries[i], out entry)) continue;
                // 同 ID 后写覆盖前写（SetCustomTier 写入时已按 ID 去重）
                customTierIndex[entry.ThingId] = entry;
            }
        }

        /// <summary>
        /// 设置/更新某 Pawn 的自定义评级（写入新格式条目并重建索引）。
        /// 保留为可测 API 供未来 UI 复用；本期管理 UI 仅查看/清除。
        /// </summary>
        public static void SetCustomTier(Pawn pawn, CombatTier tier)
        {
            if (pawn == null) return;
            string lookupName = CombatEvaluator.GetPawnLookupName(pawn);
            if (string.IsNullOrEmpty(lookupName)) return;

            if (customTierIdEntries == null) customTierIdEntries = new List<string>();
            int thingId = pawn.thingIDNumber;
            for (int i = customTierIdEntries.Count - 1; i >= 0; i--)
            {
                CustomTierEntry existing;
                if (CustomTierRules.TryParse(customTierIdEntries[i], out existing)
                    && existing.ThingId == thingId)
                {
                    customTierIdEntries.RemoveAt(i);
                }
            }
            customTierIdEntries.Add(CustomTierRules.Format(thingId, tier, lookupName));
            RebuildCustomTierIndex();
            TierCacheService.Clear();
            NotifyChanged(true);
        }

        /// <summary>
        /// 清除某 Pawn 的自定义评级，恢复自动判定（按 thingIDNumber 移除所有同 ID 条目）。
        /// </summary>
        public static void ClearCustomTier(int thingId)
        {
            if (customTierIdEntries == null) return;

            bool removed = false;
            for (int i = customTierIdEntries.Count - 1; i >= 0; i--)
            {
                CustomTierEntry existing;
                if (CustomTierRules.TryParse(customTierIdEntries[i], out existing)
                    && existing.ThingId == thingId)
                {
                    customTierIdEntries.RemoveAt(i);
                    removed = true;
                }
            }
            if (!removed) return;
            RebuildCustomTierIndex();
            TierCacheService.Clear();
            NotifyChanged(true);
        }

        /// <summary>清除全部自定义评级条目，恢复自动判定。</summary>
        public static void ClearAllCustomTiers()
        {
            bool hadEntries = (customTierIdEntries != null && customTierIdEntries.Count > 0)
                || customTierIndex.Count > 0;
            customTierIdEntries = new List<string>();
            customTierIndex.Clear();
            if (!hadEntries) return;
            TierCacheService.Clear();
            NotifyChanged(true);
        }

        /// <summary>
        /// 查询某 Pawn 是否有自定义评级：必须 ID 相等且名字快照等于当前纯净名才命中。
        /// </summary>
        public static bool TryGetCustomTier(Pawn pawn, out CombatTier tier)
        {
            tier = CombatTier.X;
            if (pawn == null) return false;

            CustomTierEntry entry;
            if (!customTierIndex.TryGetValue(pawn.thingIDNumber, out entry)) return false;
            if (!CustomTierRules.Matches(entry, pawn.thingIDNumber, CombatEvaluator.GetPawnLookupName(pawn)))
                return false;

            tier = entry.Tier;
            return true;
        }

        /// <summary>使管理 UI 的当前可管理 Pawn 名册缓存失效（切换页面/换档/迁移后由调用方触发）。</summary>
        internal static void InvalidateCustomTierRoster()
        {
            customTierRosterValid = false;
        }

        /// <summary>管理 UI 状态判定：在当前存档可管理 Pawn 中查找同 ID 同名者（名册缓存一次，不每帧全量扫描）。</summary>
        internal static bool IsCustomTierEntryActive(CustomTierEntry entry)
        {
            EnsureCustomTierRoster();
            string lookupName;
            return customTierRoster.TryGetValue(entry.ThingId, out lookupName)
                && CustomTierRules.Matches(entry, entry.ThingId, lookupName);
        }

        private static void EnsureCustomTierRoster()
        {
            if (customTierRosterValid) return;
            customTierRoster.Clear();
            List<Pawn> pawns = PawnCollector.AllManagedPawns();
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn == null) continue;
                customTierRoster[pawn.thingIDNumber] = CombatEvaluator.GetPawnLookupName(pawn);
            }
            customTierRosterValid = true;
        }

        /// <summary>
        /// 旧存档自定义评级迁移（ADR 0003）：必须在进入游戏会话后（Current.Game 存在）调用；
        /// 按当前可管理 Pawn 的纯净名匹配旧条目（重名全部迁移），未匹配计数写日志后清空旧列表并立即写盘。
        /// legacy 清空后不再触发（只执行一次）。
        /// </summary>
        internal static void TryMigrateLegacyCustomTiers()
        {
            if (legacyCustomTierEntries == null || legacyCustomTierEntries.Count == 0) return;

            // C2：新键已有数据时不重复迁移，仅清空运行时旧列表（下次保存不再写旧键）
            if (customTierIdEntries != null && customTierIdEntries.Count > 0)
            {
                int skipped = legacyCustomTierEntries.Count;
                legacyCustomTierEntries.Clear();
                NotifyChanged(false);
                FlushSettings(true);
                AEDebug.Log(() => $"[AutoEverything] 自定义评级旧数据跳过迁移（新键非空）: {skipped} 条");
                return;
            }

            List<Pawn> pawns = PawnCollector.AllManagedPawns();
            List<CustomTierPawnKey> pawnKeys = new List<CustomTierPawnKey>(pawns.Count);
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn == null) continue;
                pawnKeys.Add(new CustomTierPawnKey
                {
                    ThingId = pawn.thingIDNumber,
                    Name = CombatEvaluator.GetPawnLookupName(pawn)
                });
            }

            int unmatched;
            List<string> migrated = CustomTierRules.MigrateLegacy(legacyCustomTierEntries, pawnKeys, out unmatched);
            int oldCount = legacyCustomTierEntries.Count;
            legacyCustomTierEntries.Clear();
            customTierIdEntries = migrated ?? new List<string>();
            RebuildCustomTierIndex();
            InvalidateCustomTierRoster();
            NotifyChanged(true);
            FlushSettings(true);
            AEDebug.Log(() => $"[AutoEverything] 自定义评级旧数据迁移: 旧条目={oldCount} 新条目={customTierIdEntries.Count} 未匹配={unmatched}");
        }

        public static void DrawSettings(Rect inRect)
        {
            // 紧凑布局：单行 label+value + 单行 slider 的双行模式
            // 估算内容高度：基础段 + cv 权重 7 项 + 排序按钮段 + AutoCarry 勾选框 1 项
            float contentHeight = 772f;
            Rect scrollRect = new Rect(inRect.x, inRect.y, inRect.width, inRect.height);
            Rect viewRect = new Rect(0f, 0f, inRect.width - 16f, contentHeight);

            Widgets.BeginScrollView(scrollRect, ref settingsScrollPos, viewRect);

            Listing_Standard l = new Listing_Standard();
            l.Begin(viewRect);

            bool prevEnabled = enabled;
            l.CheckboxLabeled("AE_Enabled".Translate(), ref enabled);
            if (enabled != prevEnabled) NotifyChanged(false);
            if (!enabled) { l.End(); Widgets.EndScrollView(); return; }

            // 自动系统段
            l.GapLine();
            l.Label("AE_AutoSystems".Translate());
            DrawSettingsCheckbox(l, "AE_AutoWork".Translate(), ref autoWorkEnabled);
            DrawSettingsCheckbox(l, "AE_AutoTierTag".Translate(), ref autoTierTag);
            DrawSettingsCheckbox(l, "AE_AutoMarkPawn".Translate(), ref autoMarkPawn);
            DrawSettingsCheckbox(l, "AE_AutoCarry".Translate(), ref autoCarryEnabled);
            DrawSettingsCheckbox(l, "AE_AutoDrugPolicy".Translate(), ref autoDrugPolicyEnabled);

            // 调试
            l.GapLine();
            DrawSettingsCheckbox(l, "AE_DebugLogging".Translate(), ref debugLogging, "AE_DebugLogging_Desc".Translate());

            // 殖民者栏默认排序方式：点击按钮弹 FloatMenu 选择
            l.GapLine();
            l.Label("AE_DefaultSortMode".Translate());
            Rect sortBtnRect = l.GetRect(28f);
            if (Widgets.ButtonText(sortBtnRect, GetSortModeLabel(defaultSortMode)))
            {
                var sortOptions = new List<FloatMenuOption>
                {
                    new FloatMenuOption(GetSortModeLabel(ColonistBarSortMode.None),
                        () => { defaultSortMode = ColonistBarSortMode.None; NotifyChanged(false); }),
                    new FloatMenuOption(GetSortModeLabel(ColonistBarSortMode.ByTierThenValue),
                        () => { defaultSortMode = ColonistBarSortMode.ByTierThenValue; NotifyChanged(false); }),
                    new FloatMenuOption(GetSortModeLabel(ColonistBarSortMode.ByRoleThenTier),
                        () => { defaultSortMode = ColonistBarSortMode.ByRoleThenTier; NotifyChanged(false); })
                };
                Find.WindowStack.Add(new FloatMenu(sortOptions));
            }
            TooltipHandler.TipRegion(sortBtnRect, "AE_TT_DefaultSortMode".Translate());

            // 按角色分组及判定阈值已迁移到游戏内底部【自动】→ 人员自动面板

            l.End();

            Widgets.EndScrollView();
        }

        /// <summary>
        /// Mod 选项页勾选框：值变化时走统一变更管线（本页均为非评级判定开关，不清评级缓存）。
        /// 落盘由游戏关闭选项窗时的写入与本管线后续 Flush 覆盖。
        /// </summary>
        private static void DrawSettingsCheckbox(Listing_Standard l, string label, ref bool value, string tooltip = null)
        {
            bool prev = value;
            l.CheckboxLabeled(label, ref value, tooltip);
            if (value != prev) NotifyChanged(false);
        }

        /// <summary>
        /// "殖民者栏按角色分组"开关变化回调：
        /// 开关切换统一只置脏：分组自愈（ColonistBarRoleGrouping）会在角色序回退时
        /// 按角色重写 displayOrder，已分组成员保持原相对顺序，不覆盖玩家组内拖拽；
        /// 不再调用 ReorderColonistBar，避免其"仅自由殖民者"的名单口径挤乱
        /// 含奴隶/食尸鬼分组的组内顺序。
        /// </summary>
        public static void OnGroupByRoleChanged()
        {
            if (Current.ProgramState != ProgramState.Playing || Find.ColonistBar == null) return;

            Find.ColonistBar.MarkColonistsDirty();
        }

        /// <summary>
        /// 紧凑滑块：单行显示 "标签: 数值"，下一行紧跟 slider。
        /// 比默认 l.Label + l.Slider 双行模式节省约 30% 垂直空间。
        /// 关闭 WordWrap 避免中文标签换行。
        /// </summary>
        private static void DrawCompactSlider(Listing_Standard l, string label, ref float value, float min, float max, string format = "F2")
        {
            // 标签行：22f
            Rect labelRect = l.GetRect(22f);
            string text = label + ": " + value.ToString(format);
            bool prevWrap = Text.WordWrap;
            Text.WordWrap = false;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = ColorLabelGray;
            Widgets.Label(labelRect, text);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = prevWrap;

            // 滑块行：20f
            Rect sliderRect = l.GetRect(20f);
            value = Widgets.HorizontalSlider(sliderRect, value, min, max);
        }

        // 标签灰色常量（与 ITab 一致），用于紧凑滑块标签
        private static readonly Color ColorLabelGray = new Color(0.70f, 0.70f, 0.70f);
    }
}
