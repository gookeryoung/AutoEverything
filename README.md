# Auto Everything

> 智能自动万物管理 MOD，适用于 RimWorld 1.6+
>
> packageId: `gookeryoung.autoeverything`

为殖民者自动执行**人员评级**、**工作优先级分配**、**高价值单位自动标记**、**自动携带物品**、**自动装备**与**用药方案自动配置**，让玩家从繁琐的微调中解放出来。

> 自动装备默认关闭；开启后按角色白名单选择武器与服装，副武器与手雷只放入背包。

零配置开箱即用，每个殖民者根据技能与特质自动识别角色与评级。

## 功能概览

| 模块 | 功能 | 触发方式 |
|------|------|----------|
| **AutoTier**（人员自动评级） | 按 SSS/SS/S/A/B/C/D/X 档次评级，可选应用评级前缀到 Nick 并重排殖民者栏 | 周期 3000 tick + 新增殖民者 + 【自动】面板"立即评级" |
| **AutoWork**（工作自动配置） | 按工作类别与兴趣/技能多遍协调分配工作优先级 | 事件驱动（殖民者增减）+ 冷却 2500 tick + 【自动】面板开关 |
| **AutoMarkPawn**（高价值自动标记） | 殖民者栏角色定位图标（前排盾/远程弓/手工锤/贸易钱袋）+ 地图高价值标记（敌方/中立/野生 S+ 单位圆形标记）+ S+ 单位扫描消息通知 | 殖民者栏 Postfix + 地图 Postfix + 人员变动事件 + 【自动】面板开关 |
| **AutoCarry**（自动携带） | 自动为殖民者背包补充食物（默认总量 3）、逐项配置的成瘾品与强化血清（清醒丸/活力水/佩诺西林/精神茶/魔鬼素/啤酒/烟叶/仙馔/薄片/亚咯 + 4 种 Anomaly 血清），按优先级查找仓库可用物品 | 周期 6000 tick + 【自动】面板开关 |
| **AutoDrugPolicy**（用药方案自动配置） | 按 S/AB/CDX 评级自动创建并分配 3 套用药方案，药品"携带"列配置不同（活力水/清醒丸/思滞血清） | 周期 3000 tick + 新增殖民者 + 【自动】面板开关 |
| **AutoEquip**（自动装备） | 按角色白名单为主武器/服装自动选优：特化武器优先，同特化按战斗特性价值，普通武器按科技等级再按战斗评分（品质兜底，避免匕首/弓压过枪械）；市价不参与选择；护甲按整套装备的覆盖率、分层、锐/钝/热护甲、绝缘与移速/工作惩罚评分；副武器与手雷放入背包 | 周期（默认 6000 tick）+ 装备生成/销毁事件 + 【自动】面板开关 |

## 配置入口：底部【自动】面板

游戏内底部主按钮栏在**"世界"右侧**新增【自动】按钮（`MainButtonDef` = `AE_Auto`，order 75）。点击打开详细配置页，所有判定参数按功能分六个标签页展示，修改后**立即生效，停止修改后自动写盘**（约 0.25s 防抖，关闭面板立即落盘；仅评级判定相关参数变化时清空评级缓存）。

| 标签页 | 主要判定配置项 |
|--------|----------------|
| **人员评级** | 评级开关、评级范围（殖民者含食尸鬼 / 访问者 / 奴隶与囚犯，默认全开）、SSS/SS/S 判定规则表（逐条开关 + 工作狂系列双火数格内滑条）、A 档（最少双火 2 / 兴趣合计 3）、B 档（最少双火 1 / 兴趣合计 3）、特殊天赋/技能直接 S、沉鱼落雁+社交双火直接 S、配偶评级豁免及最低档位、立即评级/清除评级、自定义评级管理（查看名字/档位/生效状态，单条或全部清除） |
| **分组标记** | **殖民者栏五类角色分组白名单条件**（页内第一块）+ **头像标识规则**（第二块：坚韧/远程/工人/贸易 4 种头像图标的显示开关与白名单条件勾选）+ **高价值自动标记**（第三块：标记开关、高价值档位阈值（默认 S）、扫描范围（仅非玩家阵营 / 仅玩家阵营，二选一）、发现时弹消息、立即扫描标记） |
| **工作自动** | 工作自动开关、每人最多核心工作数（默认 3）、技能保底高级/中级阈值（默认 8/12 → 优先级 3/2）、研究员搬运清洁降级、重配周期（默认 60s）、战斗中按地图暂停自动、立即重配工作（角色分组配置已移入分组标记页，本页顶部仅提示入口） |
| **自动携带** | 顶部启用开关、携带周期（默认 100s）、立即执行/恢复默认，下分三个配置块：**食物**（总量默认 3）、**成瘾品**（10 项逐项数量 + 用药方案开关与立即分配）、**强化血清**（4 项逐项数量，默认仅高价值单位） |
| **自动装备** | 启用开关（默认关闭）、允许为难民等临时成员装备（默认关闭）、检查周期（默认 100s）、立即装备/恢复默认；**角色装备白名单**（五类角色 × 近战/远程/投掷/副武器数，副武器为 `− / n / +` 步进）；**武器优先级**（最低品质、换装最小提升、投掷物种类上限）；**护甲与服装**（独立子开关、战斗/工作双档案、裸体主义者例外、评分预设、最低耐久、最远拾取距离）；**着装范围**说明 |
| **通用调试** | 主开关（关闭后所有自动模块暂停执行）、调试日志、殖民者栏默认排序 |

> 默认值与原硬编码规则完全一致，未修改配置时行为不变。上述参数保存在 ModSettings，存档键统一 `ae_` 前缀。

**面板交互约定：**
- **标签状态圆点**：每个标签文案后显示 `●`（绿色，该页有已启用的自动模块）或 `○`（灰色，未启用）；主开关关闭时全部显示灰点，悬停提示原因。映射：人员评级=`autoTierTag`；分组标记=`groupColonistBarByRole || autoMarkPawn`；工作自动=`autoWorkEnabled`；自动携带=`autoCarryEnabled || autoDrugPolicyEnabled`；自动装备=`autoEquipEnabled`；通用调试=`enabled`。
- **依赖开关灰显**：父开关关闭时，从属控件保持可见并显示已保存值，但灰显不可点，悬停提示「需先开启『父开关名』」。自动装备页依赖 `autoEquipEnabled`（除启用开关与立即装备）与 `autoEquipArmor`（双档案、裸体例外、评分预设、护甲耐久/距离）；自动携带页依赖 `autoCarryEnabled`（周期、立即执行、恢复默认、食物、成瘾品数量、血清开关与数量），用药方案开关与「立即分配用药」只依赖 `autoDrugPolicyEnabled`；配偶豁免档位保持条件显示。
- **延迟执行**：所有「立即…」按钮及勾选即时触发的重动作（高价值标记开关/扫描范围、自动装备启用）只入队 `UiActionQueue`，由 `AutoExecutor.TryTick` 在每 tick 逻辑路径消费一个并按固定顺序分派（评级 → 工作 → 标记 → 携带 → 装备 → 用药），避免 OnGUI 期间全图扫描/派发 Job。
- **控件一致性**：整数与秒数滑条右侧提供 `−`/`+` 精调按钮（整数步长 1，秒步长 10 秒，到达上下限时对应按钮禁用）；「立即装备」结果消息附带 `EquipAllocator.LastDetails` 前 3 条明细，超出显示「…等 N 条」。

## 设计思路

1. **角色驱动**：殖民者不是无差别的劳动力，而是有专长的个体。评级系统综合射击、近战、工作、社交、特质等维度评判全局价值，让玩家一眼分辨主力与辅助。
2. **情境感知**：同一殖民者在不同情境下角色不同。情境检测器识别战斗/工作/狩猎/寒冷/炎热等状态，供面板展示与工作分配参考。
3. **工作均衡**：工作分配按兴趣 → 技能 → 工作计数三因子排序，保证关键工作有人做、专业工作兴趣者优先、辅助工作按评级分档，避免高价值殖民者被杂务拖累。
4. **逻辑杜绝而非事后清理**：食尸鬼、动物等不适用类别在入口（工作分配前过滤）就被排除，绝不进入自动管理流程。
5. **安全可逆**：评级标签与角色定位图标均为纯前端展示，不修改 Pawn 核心数据；工作优先级可随时手动调整。

## 角色检测规则

`PawnRole.cs` 中的 `RoleDetector.DetectRole(pawn)` 按以下优先级判定角色：

| 优先级 | 角色 | 判定条件 |
|--------|------|----------|
| 1 | `Pacifist`（和平主义者）| `WorkTags.Violent` 被禁用 |
| 2 | `Leader` / 二次分类 | 拥有意识形态角色，按其技能倾向二次分类为 `Doctor`/`Shooter`/`Brawler`/`Leader` |
| 3 | `Brawler`（格斗者）| 拥有 `Brawler` 特质 |
| 4 | `Hunter`（猎人）| 狩猎工作优先级为 1 |
| 5 | `Doctor`（医生）| 医疗 ≥ 8 且为最高战斗相关技能 |
| 6 | `Shooter`（射手）| 射击 ≥ 8 且射击 > 近战 |
| 7 | `Brawler`（格斗者）| 近战 ≥ 8 且近战 > 射击 |
| 8 | `Worker`（工人）| 射击与近战均 < 5 |
| 9 | `Shooter`/`Brawler` | 中等技能按高低判定 |

**护甲偏好（`ArmorPreference`）**：角色检测同时输出护甲偏好（`Heavy`/`Flexible`/`Light`），用于工作分配中的"后排角色"判定（`IsBackRow` = Shooter/Hunter/Leader）。

## 情境检测规则

`GearContext.cs` 中的 `ContextDetector.GetContext(pawn)` 用于内部情境判定（殖民者检视面板已移除，不再有界面展示）：

| 情境 | 触发条件 |
|------|----------|
| `Combat` | 已征召，或当前 Job 为战斗类（`AttackStatic`/`AttackMelee`/`Wait_Combat` 等非狩猎的 `alwaysShowWeapon` Job） |
| `Hunting` | 当前工作为 `Hunt` 或 `PredatorHunt` |
| `Cold` | 环境温度低于「不含当前衣物的固有舒适下限」+ 5℃，连续 2500 tick（约 42 秒）进入；恢复到区间内同样需连续 2500 tick 才退出 |
| `Hot` | 环境温度高于「不含当前衣物的固有舒适上限」+ 5℃，连续 2500 tick 进入；退出同样需连续 2500 tick |
| `Work` | 正在执行非战斗工作 |
| `Normal` | 默认 |

温度情境判据与当前穿着无关（按固有舒适区间，排除衣物绝缘），进入与退出对称滞回 2500 tick，避免穿衣后情境自翻转或跨门槛时来回切换档案。

自动调度的玩家侧战斗信号（`CombatSignalRules.IsCombatJob`）与上表 `Combat` 同口径：只统计玩家阵营人类like（未死亡/未倒地），已征召或执行非狩猎的 `alwaysShowWeapon` Job 才算战斗，`Hunt`/`PredatorHunt` 不计入；命中后只阻塞该地图的工作/携带/装备派发，其他地图照常（`skipAutoInCombat` 关闭时不阻塞）；战斗档案的袭击窗口仍为全局语义（仅信号源复用同一次扫描的敌对存在结果）。

## 全局价值评级档次（CombatTier）

殖民者**全局价值**按 `CombatTier` 枚举离散化为 8 档，DEBUG 模式下在面板角色行与日志中以 `S#王五` 格式显示（自定义评级则显示 `S(A)#王五`，括号内为玩家指定档）。

**评级规则（不再局限于战斗维度，覆盖生产、社交、特质等全局价值）：**

| 档次 | 判定条件（任一满足即归此档） | 说明 |
|------|------------------------------|------|
| **SSS** | 1. 乱开枪（ShootingAccuracy degree=-1）+ 坚韧（Tough）+ 射击双火<br>2. 坚韧（Tough）+ 格斗双火 + 敏捷（Nimble）或格斗者（Brawler）<br>3. 工作狂（Industriousness degree=2）+ 严重神经质（Neurotic degree=2）+ 3 个专业工作双火（默认值，可在规则表内调整） | 顶级组合 |
| **SS** | 1. 乱开枪 + 射击双火<br>2. 坚韧 + 格斗双火<br>3. 工作狂（degree=2）+ 严重神经质（degree=2）（组合即 SS，不看专业双火数） | 强化组合 |
| **S** | 1. 乱开枪 + 射击单火<br>2. 坚韧 + 格斗有火（Minor 或 Major）<br>3. 工作狂（degree=2）**或** 严重神经质（degree=2）+ 至少 1 个专业工作双火<br>4. 拥有任一特殊天赋特质：博闻强识（TooSmart）/开心果（Joyous）/极致体能（BodyMastery）/痴迷虚空（VoidFascination）/神秘学者（Occultist）/怪诞不经（Disturbing）<br>5. 拥有变异体专属技能：异常医术（UnnaturalHealing）/ 转化钢铁（TransmuteSteel）<br>6. 沉鱼落雁（Beauty degree=2）+ 社交双火 | 全局高价值 |
| **A** | 不满足以上，但所有 9 大兴趣技能中至少 2 个双 Major + 1 个单 Minor 以上 | 多面手高价值 |
| **B** | 不满足以上，但所有 9 大兴趣技能中至少 1 个双 Major + 2 个单 Minor 以上 | 中等价值 |
| **C** | 其他情况（无特殊组合） | 普通价值 |
| **D** | 自动评级不产生此档（仅供玩家自定义评级手动设置） | 自定义低价值 |
| **X** | `WorkTagIsDisabled(WorkTags.Violent)` | 无法从事暴力活动（医疗/未成年等） |

**三大维度取最高档（MaxTier，不互斥）：** 远程·乱开枪 / 近战·坚韧＋格斗 / 生产·工作狂/神经质。同维度内高条件覆盖低条件（SSS ⊃ SS ⊃ S）；三大维度各自判定后取最高档，不跨维度累加。

**规则表自定义：** 【自动】→ 人员评级页顶部提供 SSS/SS/S × 三大维度的规则表。列头按“定位 · 特质”显示（远程·乱开枪 / 近战·坚韧＋格斗 / 生产·工作狂/神经质），档位标注“王牌/核心/高价值”，表底给出 S→SS→SSS 的划分依据；每格勾选框控制该组合是否参与评级，并提供全选/全不选/恢复默认。SSS 所需专业双火数在格内滑条调整；改动立即清空评级缓存并生效。

**工作狂系列门槛（用户决策 2026-11-08）：** 只认 degree=2 的工作狂与严重神经质，勤奋、紧张不计入；S＝任一特质 + 至少 1 个专业双火，SS＝两者组合，SSS＝组合 + 3 个专业双火（可调）。

**专业工作技能（用于工作狂神经质系列判定）：** 手工、建造、艺术、烹饪、种植、采矿（共 6 项，统计 Major 数量）。

**负面特质不降档：** 用户决策（2026-07-26）移除原降档逻辑，S/SS/SSS 一律按命中档次标记，纵火狂（Pyromaniac）/脑子慢（SlowLearner）/脆弱（Wimp）/工作懒惰怠惰（Industriousness degree=-1/-2）等负面特质不再影响评级。

**配偶评级豁免：** 与 S 级以上（S/SS/SSS）人员结婚的殖民者，评级至少为 S（不降级 SS/SSS）。配偶评级用 `GetAutoCombatTier` 计算，避免递归。自定义评级优先于配偶豁免。

**名字评级着色：** 殖民者栏与地图名字标签按最终评级（含自定义）着色，S+ 统一紫色。

| 评级 | 名字颜色 |
|------|---------|
| SSS | 亮紫 |
| SS | 亮紫 |
| S | 亮紫 |
| A / B | 白色 |
| C / D | 灰色 |
| X | 原生浅灰（不覆盖） |

实现：Harmony Postfix `PawnNameColorUtility.PawnNameColorOf` 覆盖颜色。仅对玩家阵营人类 like 殖民者生效（排除囚犯/奴隶/精神状态，保留原生身份颜色）。

**统计范围（9 大可兴趣技能）：** 射击、近战、社交、手工、建造、艺术、烹饪、种植、采矿。

**特殊天赋特质来源：**
- 原生（Core）：`TooSmart`（博闻强识）
- 异象（Anomaly DLC）：`Joyous`（开心果）、`BodyMastery`（极致体能）、`VoidFascination`（痴迷虚空）、`Occultist`（神秘学者）、`Disturbing`（怪诞不经）
- 未加载 Anomaly DLC 时这些特质查询返回 null 自动跳过，不影响判定。

**特殊技能来源（同样按 S 档处理）：**
- 异常医术（`UnnaturalHealing`）、转化钢铁（`TransmuteSteel`）均为 Anomaly DLC 变异体（CreepJoiner）专属 `AbilityDef`，无法后天获得，因此直接作为 S 档依据
- 检测通过 `pawn.abilities.GetAbility(def)`；未加载 Anomaly DLC 时 Def 查询返回 null 自动跳过
- 与特殊天赋共用面板开关「特殊天赋/技能直接 S」，关闭后两类依据同时失效

### 评级方法分层

`CombatEvaluator` 提供三个评级查询入口，按用途区分：

| 方法 | 自定义评级 | 配偶豁免 | 用途 |
|------|-----------|---------|------|
| `GetCombatTier` | 优先 | 含 | 全局重配排序、工作分配评级分档、评级标签 Nick 前缀、名字着色与加粗（自定义优先） |
| `GetSystemTier` | 不含 | 含 | AEDebug.Label、腰带/副武器排序 |
| `GetAutoCombatTier` | 不含 | 不含 | 配偶豁免内部递归调用，避免无限递归 |

### 自定义评级识别码（玩家可调）

自定义评级可为指定 Pawn 手动指定档次，**跳过自动公式计算**。设置入口已随殖民者检视面板移除，现有条目继续生效；【自动】→ 人员评级页底部提供「自定义评级」管理块用于查看与清除。

- **存档键与格式**：`ae_customTierIdEntries` 为 `List<string>`，元素格式 `thingIDNumber|档次枚举名|名字快照`，如 `12345|S|王五`；解析按前两个 `|` 切分，名字中的 `|` 与 `#` 原样保留
- **命中条件**：同一存档内 `thingIDNumber` 相等且当前 `GetPawnLookupName(pawn)` 等于名字快照才生效；重名 Pawn 互不覆盖，其他存档即使 ID 相同但名字不同也不会串用
- **运行时**：解析为 `Dictionary<thingIDNumber, CustomTierEntry>` 供快速查询；统一入口 `AESettings.TryGetCustomTier(Pawn, out CombatTier)`
- **旧数据迁移**：旧键 `ae_customTierEntries`（`档次#名字`）仅在加载时读入运行时列表；首次进入游戏会话的首个 tick 按当前可管理 Pawn 名册匹配迁移到新键（同名多 Pawn 全部迁移；同名多条旧条目后者覆盖前者；未匹配条目计数写日志后丢弃）；保存只写新键，旧键不再写回；若新键已有数据则跳过旧键迁移仅清理旧列表，迁移只执行一次
- **管理入口**：【自动】→ 人员评级页「自定义评级（N 条）」块，逐行显示名字快照 + 档位 + 「生效中」/「未匹配」与「清除」按钮，底部「清除全部自定义评级」；清除后评级恢复自动判定，开启评级标签时下一逻辑 tick 立即刷新 Nick 前缀；不提供新增设置入口
- **跨存档与改名**：ModSettings 为全局配置，条目只在其 ID 与名字同时命中的存档生效，其余存档显示「未匹配」可手动清除；修改 Nick 后名字快照失配也会显示「未匹配」
- **版本回退**：旧版本不识别 `ae_customTierIdEntries`，回退后自定义评级不生效
- **DEBUG 显示**：命中自定义评级的 Pawn 在日志中显示 `S(A)#王五`（系统档 S 在前，括号内 A 为玩家指定档）；自动档仅显示 `S#王五`

### 全局人物评级标签（Nick 改名 + 殖民者栏重排）

【自动】→ 人员评级面板的"人员自动评级"勾选框控制评级标签的自动应用：

- **勾选时**：立即执行一次评级应用，并启用自动执行（每 3000 tick + 新增殖民者时立即触发）
- **取消勾选时**：清除此前已评级人员 Nick 上的评级前缀（不受评级范围限制），恢复原名；保留殖民者栏当前顺序不重置
- **默认勾选**

| 操作 | 效果 |
|------|------|
| 勾选 → 自动执行 | 所有殖民者 Nick 变为 `S#王五` `A#李四` 格式，并按 Mod 选项配置的默认排序重排殖民者栏（角色分组开启时只按分组重排、组内保持玩家拖拽顺序） |
| 取消勾选 | 恢复原 Nick，从字典取原名或按前缀解析剥离；保留殖民者栏当前顺序不重置 |

**评级范围**（【自动】→ 人员评级页「评级范围」配置块，默认三组全开）：

| 分组 | 默认 | 采集口径 |
|------|------|----------|
| 殖民者（含食尸鬼） | 开 | `PawnsFinder.AllMaps_FreeColonists` + 玩家派系食尸鬼（Anomaly DLC） |
| 访问者 | 开 | 地图上其他派系、处于 Guest 状态的人形（访客/商队） |
| 奴隶与囚犯 | 开 | 玩家奴隶与囚犯（含远行队/运输中的成员） |

- 范围只影响评级前缀的**应用与刷新**；关闭某组不会剥掉该组已有前缀
- 「清除评级名称」不受范围限制，始终清理此前被本 MOD 打标过的全部人员
- 名字评级着色不跟随本范围：仍仅对玩家阵营自由殖民者生效
- 排序仅作用于 `PawnsFinder.AllMaps_FreeColonists`（不含食尸鬼、奴隶、囚犯、访客），通过 `pawn.playerSettings.displayOrder` 写入并 `Find.ColonistBar.MarkColonistsDirty()` 刷新。

### 殖民者栏默认排序（Mod 选项）

在 Mod 选项 → "默认排序" 里配置，`AESettings.defaultSortMode` 字段，存档键 `ae_defaultSortMode`，默认 `ByTierThenValue`。

| 排序模式 | 比较器 | 规则 |
|---------|--------|------|
| 不排序 | — | 仅应用前缀，保留殖民者栏原顺序 |
| 按评级+技能（推荐） | `ComparePawnByTierThenSkillDesc` | 先按 `CombatTier` 降序 SSS→SS→S→A→B→C→D→X，同档内按 9 大核心技能等级和降序 |
| 按角色+评级 | `ComparePawnByRoleThenTierDesc` | 按五类角色分组（前排→射手→工人→贸易→其他），同组内按评级降序，同档内按核心技能等级和降序 |

**按评级+技能的设计意图**：和平主义者（X 档）即使技能高也排在最右，避免挤占 S/A 档位置；同档内用技能等级和做稳定的培养深度精排。

> **与角色分组对齐**：殖民者栏角色分组开启时，评级入口完全不再重排殖民者栏（忽略默认排序设置）。分组连续性由角色分组自愈保证（仅在角色序回退时按角色重写 `displayOrder`），组内顺序以玩家拖拽结果为准。评分变化、重新分组、点击"立即评级"都不会改变组内已有顺序；未设置 `displayOrder` 的新成员（原生哨兵 -9999999）由自愈逻辑追加到组尾。

**角色分组顺序**（`GetRoleGroupOrder`，用于"按角色+评级"模式与角色分组）：

| 默认顺序 | 分组 | 白名单条件（默认全部勾选，可在面板关闭）|
|------|------|--------------|
| 0 | 前排 | 食尸鬼；格斗者特质；格斗专家职位 |
| 1 | 射手 | 射击专家职位；乱开枪特质 |
| 2 | 工人 | 无法施暴；生产专家职位；工作狂特质；神经质特质（degree 1/2，即神经质与严重神经质）；生产（手工）兴趣双火 |
| 3 | 贸易 | 道德家职位；俊俏/沉鱼落雁特质；社交兴趣双火 |
| 4 | 其他 | 未命中任何已勾选条件者 |

> 纯白名单制：按 前排 → 射手 → 工人 → 贸易 的顺序检查勾选项，勾选且命中即归入该角色；未勾选的条件完全不参与判定，未命中者一律归入"其他"，不做技能/兴趣兜底推断。分组资格与原版殖民者栏收录范围一致：**远行队外出、处于精神崩溃状态的殖民者同样参与分组**（不要求当前位于地图上）。上表为默认顺序，玩家可在殖民者栏**右键拖拽分组框**（标签或边框）自定义前四组顺序，顺序持久化到 `ae_roleGroupOrder`，"按角色+评级"排序与角色分组都会遵循该顺序。**"其他"是兜底分组，固定排在最后且不可拖动**（拖到它上面只会插入到其前）。全部白名单勾选项均在底部【自动】→ "分组标记"面板中调整。

**防双重前缀**：
- `CombatEvaluator.GetPawnLookupName` 会自动剥离 Nick 上的评级前缀返回纯净名，确保自定义评级查询仍能命中（玩家设置时用的是原名），面板"当前档次"行拼接出 `S#王五` 而非 `S#S#王五`
- `AEDebug.Label` 在 Nick 已带前缀时直接返回 LabelShort，不再拼接

**持久化**：原名字典 `tierTagOriginals` 通过 `ae_tierTagOriginals` 存档（`List<string>` 格式 `thingIDNumber|原Nick`），重启后仍能恢复原名，避免误剥离玩家手动改的 Nick。

### 殖民者栏按角色分组（底部【自动】→ 分组标记）

在底部【自动】→ "分组标记"标签页的**上方配置块**展示"殖民者栏角色分组"（唯一入口，工作自动页只给出跳转提示；该页下方紧接高价值自动标记配置块），`AESettings.groupColonistBarByRole` 字段，存档键 `ae_groupColonistBarByRole`，默认关闭。同分区按角色列出**白名单勾选项**（默认全部勾选），下方显示分组顺序与拖拽说明。

- **五类分组**：前排 → 射手 → 工人 → 贸易 → 其他（`RoleGroup`），判定核心 `RoleDetector.EvaluateRoleGroupCore`（纯函数，便于测试）
- **纯白名单制**：每个条件对应一个勾选项，**只有勾选且命中的殖民者才归入该角色**；未命中任何已勾选项者一律归入"其他"，不再按技能等级或兴趣做任何兜底推断。例如射手仅勾选"射击专家 + 乱开枪"时，只有这两类人进入射手。判定顺序：前排 → 射手 → 工人 → 贸易 → **无法施暴（工人）**，因此信仰禁暴/无法战斗者不会抢走道德家、俊俏或社交双火等贸易候选
- **参与范围**：自由殖民者 + 玩家奴隶 + 玩家控制的亚人（食尸鬼），含远行队外出与精神崩溃者。判定门槛不能用原生 `Pawn.IsColonist`——它对"未稳固"的奴隶返回 false，会让带格斗者特质的奴隶直接落到"其他"（`RoleGroupRules.IsRoleGroupCandidate` 纯函数，含回归测试）
- **白名单勾选列**：前排（食尸鬼 / 格斗者特质 / 格斗专家职位）、射手（射击专家职位 / 乱开枪）、工人（无法施暴 / 生产专家职位 / 工作狂 / 神经质 / 生产双火）、贸易（道德家职位 / 俊俏特质 / 社交双火），全部默认勾选
- **图标与边界**：每个分组框左上角叠加"角色图标 + 中文文字"标签（`DrawGroupFrame` Postfix），并用角色专属颜色描边（前排红 / 射手黄 / 工人绿 / 贸易紫 / 其他灰），便于快速区分。分组框可见顶边下方预留固定头部带（标签 18 + 间距），殖民者栏整体下移相应高度，保证头像纹理不探出分组框顶部；分组过窄时标签自动收缩、只显示文字
- **右键拖拽换序**：右键按住分组框顶部整条标签带（或 5px 边框带）拖到另一分组即可调整顺序（仅前四组可拖，"其他"固定最后）；拖拽经过目标分组时显示白色高亮与左缘插入指示线，头部带悬停有"右键拖动排序"提示；顺序写入 `ae_roleGroupOrder`，重新分组与"按角色+评级"排序都按新顺序执行（头像区域保留原生右键菜单）
- **备用排序入口**：分组标记页提供"分组显示顺序"列表（色条 + 角色名 + 上移/下移按钮），与右键拖拽共用同一份 `ae_roleGroupOrder`；"其他"行按钮自动禁用，保证兜底分组永远最后
- **原理**：Postfix `ColonistBar.CheckRecacheEntries`，把同地图内相邻的同分组条目重编 `Entry.group`，再重调 `CalculateDrawLocs` 重算组间空隙与缩放，并按头像纹理上探量整体下移绘制位置；分组框绘制（`DrawGroupFrame`）、组内拖拽、分组点击跳转全部复用原生逻辑（`ColonistBarRoleGrouping.cs`，布局计算见纯函数 `RoleGroupLayout.cs`）。右键拖拽的鼠标事件挂在 `ColonistBarOnGUI` Postfix 上（原版仅在 Repaint 事件调用 `DrawGroupFrame`，无法收到鼠标事件）。重编组必须用 `new ColonistBar.Entry(pawn, map, newGroup)` 重建条目，因为原生 Entry 在构造时用 group 参数捕获拖拽换序闭包，只改字段会导致"拖射手却移动前排"
- **开启时**：先按角色分组重排并自愈（同分组相邻是分组连续的前提）；**组内顺序完全保留玩家拖拽结果**，评分变化/重新分组/立即评级都不会改变组内既有顺序；关闭时恢复原生按地图/远行队分组
- **新增殖民者自动归组**：新加入者自动追加到所属角色组末尾，并按加入时间（`thingIDNumber` 创建序号）排序，不再因评级被插进组内中间；若曾点过"全局人物评级"导致条目被评分插散，检测到新增或角色序回退时先按规则重写 `displayOrder` 并重建一次，下一次 recache 即合并进已有分组。已分组成员的相对顺序始终不变
- **新增人员分隔符**：组内存在新增成员时，在"已分组成员"与"新增人员"之间绘制一条白色竖向分隔线（`ColonistBarRoleGrouping.DrawNewMemberSeparator`），便于一眼识别哪些是本次新加入的；玩家在该分组内手动拖动任意殖民者换序后，视为已核对，分隔符自动消失
- **性能**：`Entries` getter 每帧多次调用 `CheckRecacheEntries`，用 `MarkColonistsDirty` Postfix 置脏 + Postfix 消费一次的标记位，保证 `DetectRoleGroup` 不进入每帧路径
- **兼容**：跨地图/远行队边界保留原生分隔（分组键 = 原生 group + 角色序）；多 MOD 同方法补丁 `Priority.Last`

### 头像标识规则（分组标记页第二块）

在"分组标记"标签页的角色分组块下方，"头像标识规则"块以表格展示殖民者栏头像上的角色图标：每行 = 显示开关 + 图标 + 名称（沿用分组框配色）+ 白名单条件列。**白名单制**：勾选的条件命中任一即显示该图标，不再有隐藏的"A 且 B"组合。

| 图标 | 可勾选条件（命中任一即显示） |
|------|------------------------------|
| 坚韧盾 | 坚韧特质 |
| 远程弓 | 射击专家 / 乱开枪 / 射击双火 / 射击单火 |
| 工人扳手 | 无法施暴 / 生产专家 / 工作狂 / 神经质 / 生产双火 |
| 贸易钱袋 | 道德家 / 俊俏 / 社交双火 / 社交等级 ≥ 8 |

- **设计变更**：原"前排"图标已删除（分组框已用文字 + 红色描边标识前排，且两套"前排"定义不一致）；原"手工"图标已并入"工人"（手工条件"工作狂+神经质"恒为工人条件的子集，必然同时出现）
- **与分组的联动**：角色分组开启与否都始终在头像上显示全部图标（坚韧/远程/工人/贸易）；分组框只表达"分组归属"，头像图标表达"个体能力特征"，两者互不替代
- **即时生效**：显示开关在图标掩码展开阶段过滤，条件变更会立即清空图标缓存（无需等待 2500 tick）
- **伤痕标识**：头像**右下角**绘制琥珀橙竖条（与左下角爱心同高、垂直居中，宽约爱心 16%、间距约 10%，自爱心右侧从左往右排列，1 条时紧贴爱心不会缩到最右边），1 条 = 1 处已愈合显现的永久疤痕或真实缺失部位（正在愈合的新鲜伤口、被仿生/假肢替换的部位均不计），按身体部位去重，超过 3 处只显示 3 条；判定结果按 Pawn 缓存 2500 tick。竖条位于原版底部状态/职位图标带上方；与右上角角色图标互不重叠
- **配置项**：`AESettings.iconRanged*` / `iconWorker*` / `iconTrader*`（存档键 `ae_icon*`，默认全勾选）；`AESettings.showScarBars`（存档键 `ae_showScarBars`，默认开启）

## 自动工作分配（AutoWork）

`AutoWork/WorkAllocator.cs` 提供多遍协调分配 + 工作计数跟踪的工作优先级自动分配。
所有技能类工作复用统一 `AssignWorkType` + `WorkAllocationConfig` 四大原则分配，通过数据驱动的 `skillWorkPhases` 阶段列表按固定顺序执行，前排分配结果影响后排候选排序（通过工作计数实现均衡负载）。

### 统一四大原则

所有技能类工作（重要专业/普通专业/次级专业/研究）共用统一分配 API，配置由 `WorkAllocationConfig` 结构编码：

1. **保证数量**：`GuaranteeCount` 确保至少 N 人承担（无论有无火），top N 内双火给 `GuaranteeMajorPriority`、单火给 `GuaranteeMinorPriority`、无火给 `GuaranteeNonPassionatePriority`
2. **三因子排序**：top N 人选按 Passion 降序 → SkillLevel 降序 → WorkCount 升序选择，保证数量内选兴趣最高、技能最强的
3. **有火保底**：超出 guarantee 的双火/单火者分别给 `FloorMajorPriority`/`FloorMinorPriority` 保底优先级，保留生产能力
4. **无火者**：超出 guarantee 的无火者直接给 `FloorNonPassionatePriority`（通常为0，规则要求"无火优先级0"）
5. **技能等级保底**：相关技能等级 ≥12 者 priority 不低于 2，≥8 者不低于 3（`ApplySkillFloor`），即使无火也以 priority=2/3 参与工作，不被完全排除。适用于超出 guarantee 的无火者（0 → 2/3）、保底内的无火者（3 → 2，仅≥12）与非候选满载者（0 → 2/3）

**workCount 硬上限**：每人最多承担 `MaxCoreWorkCount=3` 项 priority≤2 的专业工作。候选收集**包含满载者**，让满载者参与排序：满载者在 top N 内走 Floor 保底（不抢占 Guarantee），无火者落在 top N 外走 Floor(=0)，避免满载者被跳过后候选无火者错误获得 Guarantee 保底导致重复承担。满载者有火者仍给 Floor 保底（双火/单火），无火者给0——避免高技能有火者被硬上限完全排除。若候选不足保证人数（小殖民地人手不足），回退放宽模式下满载者走 Guarantee 逻辑，保证保底人数不失效。

**Crafting 技能组分配**：Crafting（制作）/Smithing（锻造）/Tailoring（缝制）三个工作类型都关联 Crafting 技能，通过 `AssignWorkGroup` **一次排序、同时分配**相同优先级，共享 1 个 workCount。避免分三次独立排序导致 workCount 变化影响后续排序、手工工作分散给不同人。

**奴隶处理**：奴隶与殖民者同流程，按兴趣/技能参与分配，无特殊优先级。辅助工作也按评级统一分档，无奴隶特殊处理。

### 分配规则

工作类型按以下分类与顺序分配（顺序影响工作计数，前排分配结果影响后排候选）：

| 顺序 | 工作分类 | 包含类型 | 保底 | 双火 | 单火 | 无火(top N) | 无火(超出) | 特殊约束 |
|------|---------|---------|------|------|------|-------------|------------|---------|
| 1 | 紧急 | Firefighter / Patient / PatientBedRest | — | 1 | 1 | 1 | — | 不计入 workCount |
| 2 | 重要专业 | Doctor / Childcare / Cooking / PlantCutting | 2 | 1 | 2 | 3 | 0 | — |
| 2.5 | 监管 | Warden | 2 | 1 | 2 | 3 | 3 | 无火者全员至少 3（囚犯管理需全员分担，避免仅保底 2 人管不住囚犯） |
| 3 | 普通专业 | Construction / Mining / Growing / Smithing / Tailoring / Crafting / Art | 2 | 2 | 3 | 3 | 0 | Crafting 组分配共享 1 workCount |
| 4 | 次级专业 | Handling / Fishing / Hunting | 2 | 2 | 4 | 3 | 0 | Hunting 需远程武器+后排排序 |
| 5 | 研究 | Research | 1 | 2 | 3 | 0 | 0 | 最后分配 |
| 5.5 | 暗研 | DarkStudy | 1 | 2 | 3 | 3 | 0 | 方尖碑等异常实体交互按智识评估；保底者（智识排序最高）无火也 3，确保有人管；神秘学者强制 priority=1（绕过硬上限） |
| 6 | 辅助 | Hauling / Cleaning / BasicWorker 等 | — | 见辅助工作规则 | — | — | — | 不计入 workCount，按评级分档 |

**双火/单火**：对应 Passion.Major / Passion.Minor，整个候选列表中（含超出保底）双火/单火分别给"双火"/"单火"列优先级。

**禁用工作类型跳过**：`WorkTagIsDisabled` 或 `WorkTypeIsDisabled` 为真的工作类型（禁用工作标签、幼年、缺相关技能等）不进入候选、不设置优先级（保持 0），避免原版 `SetPriority` 输出 “Tried to change priority on disabled worktype” 错误。

**无火(top N)**：保底人数内按三因子排序选取，无火者给此优先级（保底3，实现"保底2人即使无火也3"）。

**无火(超出)**：超出保底人数的无火者给此优先级（0，实现"新增更适合者原保底者降至0"）。**例外**：① 相关技能 ≥12 者保底 priority=2，≥8 者保底 priority=3（`ApplySkillFloor`），高技能无火者仍参与工作；② 监管（Warden）无火者全员 priority=3（`WardenConfig`），含满载者。

**工作计数**：跟踪每 Pawn 的 priority ≤ 2 的专业工作数量（紧急/辅助不计入）。
用于「同等兴趣下优先安排其他工作少的」实现均衡负载。
**硬上限**：每人最多 3 项 priority≤2 的专业工作，候选收集包含满载者参与排序。满载者在 top N 内走 Floor 保底（不抢占 Guarantee），无火者落在 top N 外走 Floor(=0)，避免重复承担。回退放宽模式（小殖民地）下满载者走 Guarantee 逻辑，保证保底人数不失效。
**Crafting 组分配**：Smithing/Tailoring/Crafting 三个工作类型通过 `AssignWorkGroup` 一次排序同时分配相同优先级，共享 1 个 workCount，视为 1 个专业工作。避免分三次独立排序导致 workCount 变化影响排序、手工工作分散给不同人。

**三因子排序**：Passion 降序 → SkillLevel 降序 → WorkCount 升序。
Passion 量化：None=0, Minor=1, Major=2。

**后排角色优先**（仅 Hunting）：通过 `RoleDetector.IsBackRow(role)` 判定，仅 `ArmorPreference.Flexible`（Shooter/Hunter/Leader）视为后排。
设计意图：后排角色应优先承担狩猎以练习射击能力。

**Hunting 需远程武器**：候选收集阶段过滤 `pawn.equipment?.Primary?.def.IsRangedWeapon != true` 的殖民者（未装备武器 / 装备近战武器 / 装备非武器均排除）。
设计意图：避免无远程武器者被分配狩猎工作。Fishing 虽属次级专业但关联 Animals 技能，不要求远程武器。

**循环依赖规避**：Hunting 始终设为 2 或 4，绝不设为 1，因此不会污染 `RoleDetector.DetectRole` 的 Hunter 判定（其依赖 Hunting priority == 1）。

**神秘学者 DarkStudy 优先级覆盖**：用户决策（2026-07-21）神秘学者（Occultist 特质，Anomaly DLC）应优先承担暗黑调查工作。在 DarkStudy 分配阶段，所有神秘学者强制 priority=1，覆盖 ResearchConfig 默认优先级（双火 2/单火 3/无火 0），且绕过硬上限（即使满载也承担 DarkStudy）。设计意图：神秘学者天然契合暗黑调查，应优先发展该方向。无 Anomaly DLC 时 `TraitDefCache.Occultist` 为 null 安全跳过。

### 辅助工作规则（搬运/清洁/非技能）

辅助工作（Hauling / Cleaning / BasicWorker 等无 relevantSkills 的工作）不使用 `WorkAllocationConfig`，按 `CombatTier` 评级分档分配：

- **评级 SSS/SS/S → priority=4**：高价值殖民者少做辅助工作
- **评级 A → priority=3**
- **评级 B/C/D/X → priority=1**
- **搬运豁免**：Hauling priority=1 会先于研究(priority>=2)执行从而打断研究，故 Pawn 的 Research/DarkStudy 优先级 >= 2 时，Hauling 降为 priority=4

辅助工作不计入 workCount（避免污染技能工作的均衡负载计算）。

**奴隶处理**：奴隶辅助工作固定 priority=1（奴隶作为劳动力主要承担搬运/清洁），专业工作按上述标准规则分配。

### 自定义优先级自动启用

执行全局工作重配时，若 `Find.PlaySettings.useWorkPriorities` 未启用，自动启用为 true，否则 1-4 优先级系统不生效。

### 入口

- **MOD 选项** → 启用/禁用"工作自动配置"（`AESettings.autoWorkEnabled`，默认勾选）
- **底部【自动】→ 工作自动面板** → "工作自动配置"勾选框
  - **勾选时**：立即执行一次工作重配，并启用自动执行（殖民者增减时标记待触发，冷却+非战斗中执行）
  - **取消勾选时**：仅停止自动执行，保留当前工作分配（工作优先级无法撤销）
  - **默认勾选**

## 自动执行（AutoExecutor）

`Core/AutoExecutor.cs` 静态类负责工作重配（事件驱动）、人员评级（周期触发）、高价值标记扫描（事件驱动）、自动携带（周期触发）与自动装备（周期 + 事件触发）的自动执行。

- **入口**：由 Harmony Postfix on `TickManager.DoSingleTick` 每 tick 调用 `AutoExecutor.TryTick()`。不向存档注入 GameComponent（新存档零 MOD 组件写入，卸载 MOD 后加载更干净）；旧存档中残留的 `AutoEverythingGameComponent` 仍会调用 `TryTick`，60 tick 门控保证幂等无双倍执行
- **静态门控**：每 60 tick 检查一次殖民者数量变化、全人类单位数量变化与周期触发
- **周期触发**：人员评级每 3000 tick（约 50 秒）执行一次（走 `TierCacheService` 2500 tick 评级缓存）；自动携带每 6000 tick（约 100 秒）周期执行（被战斗阻塞的地图跳过）；自动装备按配置周期（默认 6000 tick，30–300 秒可调）+ 装备生成/销毁事件脏标执行（被战斗阻塞的地图跳过）；工作重配为事件 + 周期（默认 3600 tick，约 60 秒，可在面板调整，被战斗阻塞的地图跳过）；角色定位图标由殖民者栏 Postfix 每帧绘制（判定结果按 Pawn 缓存 2500 tick，特质/技能变化最迟 42 秒内反映），S+ 高价值扫描为人员变动事件触发，无周期执行
- **合并扫描与重阶段错峰**：每 60 tick 检查周期内对全图已生成 Pawn 的单次合并扫描（`SweepWorldSignals`）同时产出人类like 计数、玩家侧战斗阻塞地图与敌对存在标志（后两者按需惰性计算）；重阶段（工作/携带/装备）每次检查最多执行一个，由 `SchedulerRules.SelectHeavyPhase` 按逾期 tick 最大者优先（并列 work → equip → carry），被延后者保持到期状态、下一检查周期补跑（至多推迟 60 tick），不丢触发；评级与用药方案联动不占重阶段名额
- **殖民者数量变化检测**：`PawnsFinder.AllMaps_FreeColonists.Count` 增加或减少 → 标记 `work.pending` 待触发（不立即执行）。增加时额外触发评级（仅更新 Nick 前缀，不打断 Job）。工作重配延迟到冷却 2500 tick 结束且未被战斗阻塞时才真正执行（仅跳过被阻塞地图的 Pawn；全部地图阻塞时保持到期状态，解除后立即补跑）。延迟机制避免战斗中死亡连锁触发 `ReallocateAll`，打断医生正在执行的手术/治疗 Job。【自动】面板手动开启（`TriggerWorkNow`）不受冷却限制，但同样受战斗守卫：先强制刷新战斗信号，全部地图阻塞时弹跳过提示并拒绝执行，部分阻塞时只处理未阻塞地图
- **按地图战斗阻塞（`CombatGate`）**：`SweepWorldSignals` 把存在玩家侧战斗信号的地图写入 `CombatGate`；`WorkAllocator`（跳过被阻塞地图的 Pawn，无地图 Pawn 照常）、`CarryAllocator`（收集时跳过被阻塞地图 Colonist）、`EquipAllocator`（不收集被阻塞地图的装备候选、跳过被阻塞地图 Pawn）只读 `CombatGate.IsBlocked(map)`；`TriggerWorkNow` / `TriggerCarryNow` / `TriggerEquipNow` 统一先刷新信号，全部地图被阻塞才弹跳过消息并拒绝。换档/读档时随 `AutoExecutor.ResetRuntimeState()` 清空阻塞集合
- **全人类单位数量变化检测**：合并扫描产出的可管理人类like 计数（含殖民者/奴隶/囚犯/敌对/中立/盟友/野生）变化时，若 `autoMarkPawn` 开启则立即调用 `ExecuteMark(resetTracking=false)` 扫描新增高价值目标，有新发现时弹消息
- **首次初始化守卫**：`work.lastTick`/`lastTierTick` < 0 时设为当前 tick 不触发，避免存档加载误触发；work/equip/carry 的起点按 `SchedulerRules.StaggerOffsetTicks` 错位（偏移后 clamp ≥0，首跑仍不早于各自完整周期），降低周期公倍数 tick 多阶段同时到期概率
- **换档/读档重置**：读档、开新局（`Current.Game` 变为新实例）或 tick 回退时，由 `RuntimeState.EnsureCurrentSession()` 在 `TryTick` 第一行统一复位各模块的运行时静态状态（各阶段计时器与殖民者/人类计数、战斗阻塞集合与敌对标志、UI 延迟动作队列、高价值通知去重、装备档案与冷却、携带/评级/图标/伤痕缓存、温度滞回状态、用药政策引用、排序角色缓存），避免上一局状态带入下一局；主开关关闭时同样执行，不改存档与设置
- **UI 延迟动作消费**：`TryTick` 在会话重置之后、主开关提前返回之前，每 tick 最多从 `UiActionQueue` 取出一个重动作并分派到对应 `Trigger*Now()`（固定顺序 评级 → 工作 → 标记 → 携带 → 装备 → 用药；重复点击去重；主开关关闭时手动触发仍可执行）
- **错误隔离**：工作、评级、标记、携带、装备各自独立 try-catch + `Log.ErrorOnce`，salt 独立（Work=0xA200 / Tier=0xA300 / Mark=0xA500 / Carry=0xA400 / Equip=0xA700）
- **自动周期路径不弹消息框**（避免刷屏），仅走 `AEDebug.Log`；手动触发路径弹 `Messages.Message` 给玩家反馈

### 人员自动评级

- **触发**：周期 3000 tick + 新增殖民者立即触发 + 【自动】面板"立即评级"按钮
- **机制**：
  - 周期/事件触发：调用 `AESettings.ApplyTierTagsToAllPawns()`，仅更新 Nick 前缀，不重排殖民者栏（避免覆盖玩家手动排序）
  - 玩家主动触发（【自动】面板"立即评级"）：调用 `AESettings.ApplyTierTagsWithDefaultSort()`，给所有殖民者（含食尸鬼）Nick 加上最终评级前缀（格式 `S#王五`，命中自定义评级时用自定义档），并按 Mod 选项配置的默认排序重排殖民者栏
  - 自定义评级变更：数据变更后调用 `ApplyTierTagsToAllPawns()` 更新前缀（不重排殖民者栏）
- **取消勾选**：调用 `ClearTierTagsFromAllPawns()`，清除所有评级前缀恢复原名
- **入口**：底部【自动】→ 人员评级面板 → "人员自动评级"勾选框（`AESettings.autoTierTag`，默认勾选）

### 高价值自动标记（AutoMarkPawn）

`AutoMarkPawn/` 模块包含三个职责：
- **角色定位图标**（`RoleIconDef.cs` + `RoleIconTextures.cs` + `HarmonyPatches.ColonistBarDrawer_DrawColonist_Patch`）：在殖民者栏 Rect 右上角绘制角色定位图标（坚韧盾/前排盾/远程弓/手工锤/工人扳手/贸易钱袋），基于特质与技能组合判定；判定结果按 Pawn 缓存 2500 tick（与评级缓存独立），命中路径仅 1 次字典查询 + 掩码展开（零分配）
- **伤痕标识**（`ScarMarkDef.cs` + `ScarMarkRules.cs` + `HarmonyPatches.ColonistBarDrawer_DrawColonist_Patch`）：在头像右下角绘制琥珀橙竖条（与左下角爱心同高、垂直居中，自爱心右侧从左往右排列），统计已"显现"的永久疤痕（`IsPermanent` 且 `Severity <= permanentDamageThreshold`，与 `CompPostInjuryHeal` 的疤痕钳制逻辑一致，正在愈合的新鲜伤口不算）与真实缺失部位（`Hediff_MissingPart` 且未被 `AddedPart` 覆盖，装仿生/假肢的殖民者不会误报），按身体部位去重，最多 3 条；计数按 Pawn 缓存 2500 tick。判定核心抽到纯函数 `ScarMarkRules`，由 `ScarMarkTests` 覆盖
- **S+ 高价值扫描通知**（`PawnMarker.cs`）：扫描当前扫描范围内的 S+ 目标，通过消息通知玩家（不再绘制 ★）

#### 角色定位图标（6 种）

| 图标 | 形状 | 颜色 | 判定条件 | 设计意图 |
|------|------|------|----------|----------|
| **坚韧** | 带翼盾 | 深红 `RGB(0.6, 0.0, 0.0)` | 坚韧（Tough）特质 | 高生存力单位（减伤 50%），无论近战远程都值得标识 |
| **前排** | 盾 | 深红 `RGB(0.6, 0.0, 0.0)` | 坚韧（Tough）+ 格斗（Brawler 特质 或 近战 Major） | 高生存力近战单位，优先重甲 |
| **远程** | 弓箭 | 深红 `RGB(0.6, 0.0, 0.0)` | 乱开枪（ShootingAccuracy degree=-1）+ 射击有火（Major 或 Minor） | DPS 突出远程单位，优先射击任务 |
| **手工** | 锤子铁砧 | 深红 `RGB(0.6, 0.0, 0.0)` | 工作狂（Industriousness degree≥1）+ 神经质（Neurotic degree≥1） | 工作狂+神经质组合（精确 AND），生产效率突出，优先专业工作 |
| **工人** | 扳手螺丝刀 | 深红 `RGB(0.6, 0.0, 0.0)` | 工作狂（Industriousness degree≥1）或 严重神经质（Neurotic degree≥1） | 工作倾向单位（OR 关系）；Crafter(AND) 是其子集，工作狂+神经质会同时显示两个图标 |
| **贸易** | 钱袋 | 深红 `RGB(0.6, 0.0, 0.0)` | 俊俏/沉鱼落雁（Beauty degree≥1）+ 高社交（Social Major 或 Level≥8） | 社交优势，适合外交贸易 |

- **颜色统一深红**：用户决策（2026-07-21）原橙/绿/粉三色在殖民者栏小尺寸下看不清，统一深红色。形状本身已足够区分 6 种角色定位
- **坚韧一律标记**：用户决策（2026-07-21）带坚韧特质的角色一律标记 Tough 标识，与 Frontline 解耦——Tough 单独作为高价值特质标识，Frontline 仍保留为"坚韧+近战倾向"组合标识，两者可同时显示
- **远程判定扩展**：用户决策（2026-07-21）"乱开枪+射击单火"（S 档高价值）也标记为远程，原仅"乱开枪+射击双火"（SS/SSS 档）标记
- **工人与手工关系**：用户决策（2026-08-13）新增"工人"图标判定为 OR（工作狂或严重神经质），"手工"保留 AND（工作狂+神经质）。Crafter 是 Worker 的子集——工作狂+神经质的殖民者会同时显示手工（精确组合）+ 工人（工作倾向）两个图标
- **叠加显示与尺寸**：一个殖民者符合多个角色定位时，所有图标从右往左横向排列（最多 4 个）。尺寸参考原版殖民者栏文化职位图标（`ColonistBarColonistDrawer.DrawIcons`）：上限 16×16 像素（略小于原版 20），图标总宽按头像可用宽度自适应缩小，图标越多单个越小，且随 `ColonistBar.Scale` 同步缩放，避免遮挡头像
- **心灵纽带爱心**：已建立心灵纽带的伴侣在头像左下角显示爱心（32×32，为原上限 16 的一倍增大，便于辨认），伴侣双方同时显示；**同一对伴侣使用相同的「颜色 + 风格」组合**——4 种高对比色（红/黄/青/品红）× 2 种风格（实心 `Role_Bond.png` / 斜线剖面 `Role_BondHatched.png`），同色同风格即为伴侣；悬停爱心显示伴侣名字。仅在启用 Biotech 时判定，纽带建立/断裂即时反映；爱心位于原版底部状态/职位图标带上方，且绘制在角色图标之前，优先保证原版与角色图标可见
- **纹理资源**：64×64 RGBA PNG 图标（白色形状 + 透明背景），位于 `Textures/UI/Icons/Role/Role_Tough.png` 等路径，由用户从 iconfont 下载的 SVG 转换而来。绘制时用 `GUI.color` 染色，无需为每种颜色单独制作图标
- **降级策略**：若外部 PNG 加载失败（ContentFinder 返回 null），自动回退到程序化生成的 32×32 像素纹理，确保 MOD 仍能正常运行
- **不依赖评级**：判定基于特质组合直接计算，不走 `TierCacheService`，避免缓存失效导致图标延迟刷新
- **覆盖范围**：殖民者栏中所有可见人类 Pawn（通过 `PawnSuitabilityChecker.CanManageGear` 过滤非人类like），不强制 Spawned（卧床/运输中的殖民者仍标记）

#### S+ 高价值扫描通知（PawnMarker）

`PawnMarker.cs` 静态类扫描当前扫描范围内的 S+ 目标（S/SS/SSS，含自定义评级覆盖），通过消息通知玩家。

- **判定**：`CombatEvaluator.GetCombatTier(pawn) >= CombatTier.S`（含自定义评级覆盖，走 `TierCacheService` 共享 2500 tick 缓存）
- **扫描范围**（两种范围互斥，由"仅扫描非玩家阵营"勾选框决定，`PawnMarker.IsMarkableTarget`）：
  - 勾选（默认）：**仅非玩家阵营**——敌对派系敌人、中立/盟友访客与交易者、野生人类/难民/流浪者
  - 取消勾选：**仅玩家阵营**——殖民者（含食尸鬼）、奴隶（Ideology DLC）、囚犯
  - 两个方向都要求 Humanlike（`CanManageGear` 过滤动物/机械族/昆虫/异常实体）
  - 倒下（Downed）的仍标记：便于优先俘虏高价值敌人
- **类别**（`PawnMarker.GetMarkerCategory`）：用于消息展示中的类别名翻译（如"殖民者"/"敌对"）

- **触发**：
  - 【自动】面板开关切换（高价值标记开关或"仅扫描非玩家阵营"任一方向变化）：立即全局重扫描并弹消息列出当前扫描范围内的所有高价值单位（`resetTracking=true` 清空已通知集合，所有目标都视为"新发现"）
  - 人员变动事件：全人类单位数量增加时扫描新增高价值目标，有新发现时弹消息提示（`resetTracking=false`，仅通知首次出现的目标）
  - 周期路径不执行（无 Nick 修改，无需周期刷新）
- **消息格式**（`PawnMarker.FormatMessage`）：标题 + 列表项 `- 类别 名字 (档位)`，超过 8 个时显示前 8 个加"... 等 N 个"；空列表显示"未发现高价值单位"
- **取消勾选**：`ExecuteMark` 检测 `autoMarkPawn=false` 后静默返回；殖民者栏图标由 Harmony 补丁实时检查开关自动停止绘制；`notifiedMarkedIds` 留待下次勾选时由 `resetTracking=true` 清空
- **Harmony 补丁降级**：`ColonistBarColonistDrawer.DrawColonist` 方法缺失时仅 `Log.Warning`，图标不显示但不崩溃。补丁优先级 `Priority.Last`，避免与其他 MOD 的同方法 patch 顺序冲突
- **入口**：底部【自动】→ 分组标记面板 → 页内下方"高价值自动标记"配置块 → 勾选框（`AESettings.autoMarkPawn`，默认勾选）

#### 地图高价值标记（PawnUIOverlay Postfix）

`HarmonyPatches.PawnUIOverlay_DrawPawnGUIOverlay_Patch` 在地图上为非殖民者栏的高价值单位（敌方/中立/野生）绘制圆形标记 + 档位字母。

- **设计动机**：殖民者栏 patch 只覆盖玩家阵营单位（殖民者/奴隶/囚犯），敌方/中立/野生高价值单位在地图上没有任何可视标记。玩家反馈"标记高价值殖民者，没有标记到敌对方，只看到日志提示"——本 patch 在地图上为这些单位绘制可视标记
- **Hook 入口**：`PawnUIOverlay.DrawPawnGUIOverlay()` Postfix（RimWorld 原生绘制血条/状态 icon 的入口，此时 GUI.matrix 与坐标变换已完成）
- **覆盖范围**：仅非玩家阵营中的高价值单位（扫描范围切换为"仅玩家阵营"时不绘制地图标记）
  - 跳过 `pawn.Faction == Faction.OfPlayer`（殖民者+奴隶，已在殖民者栏有角色定位图标）
  - 跳过 `pawn.IsPrisonerOfColony`（囚犯，已在殖民者栏有角色定位图标）
  - 剩余：敌方/中立/野生人类单位
- **判定**：`PawnMarker.IsHighValue(pawn)` 为 true（即 `TierCacheService.GetTier(pawn) >= CombatTier.S`，含自定义评级覆盖）
- **标记样式**：圆形背景（20×20 像素，程序化生成 32×32 纹理，边缘 alpha 渐变抗锯齿）+ 居中档位字母（S/SS/SSS，黑色 GameFont.Tiny）
- **颜色**（按 `PawnMarker.GetMarkerCategory` 类别染色）：
  - Enemy（敌对）= 红色 `RGB(0.85, 0.2, 0.2)`
  - Neutral（中立/盟友）= 青色 `RGB(0.2, 0.7, 0.85)`
  - WildHuman（野生人类）= 白色 `RGB(1, 1, 1)`
- **坐标变换**：`pawn.DrawPos + 头顶偏移(1.6f)` → 世界坐标 → `Find.Camera.WorldToScreenPoint(worldPos) / Prefs.UIScale` → `screenPos.y = Screen.height - screenPos.y`（Y 翻转，与 RimWorld 原生 PawnUIOverlay 一致）
- **Harmony 补丁降级**：`PawnUIOverlay.DrawPawnGUIOverlay` 方法缺失时仅 `Log.Warning`，地图标记不显示但不崩溃。补丁优先级 `Priority.Last`

## 自动携带（AutoCarry）

`AutoCarry/` 模块自动为殖民者背包补充生存物资，让玩家无需手动管理远征/战斗携带。

### 携带清单

所有数量都在【自动】→ 自动携带面板逐项配置，滑条为 0 表示不携带；默认值与旧硬编码行为一致。

| 分类 | 物品 | 默认数量 | 过滤规则 |
|------|------|----------|----------|
| 食物 | 按优先级选取（见下节） | 3（总量） | 始终携带；0 表示不带 |
| 药品 | 清醒丸（WakeUp） | 1 | 不需要睡眠且未成瘾者跳过 |
| 药品 | 活力水（GoJuice） | 1 | 低于 A 档跳过；受政策"携带"列限制（默认仅 AB/S 档政策 >0） |
| 药品 | 佩诺西林（Penoxycyline） | 1 | 低于 A 档跳过；受政策"携带"列限制（默认仅 AB/S 档政策 >0） |
| 药品 | 精神茶（PsychiteTea） | 1 | 受政策"携带"列限制 |
| 药品 | 魔鬼素（Luciferium） | 0 | 已成瘾者强制携带 1 个（断药会死亡） |
| 药品 | 啤酒 / 烟叶 / 仙馔 / 薄片 / 亚咯 | 0 | 受政策"携带"列限制；薄片/亚咯政策禁止服用，仅"携带" |
| 血清 | 强力（Juggernaut）/ 钢血（Metalblood）/ 思滞（MindNumb） | 1 | 默认仅高价值档位；面板可关闭该限制，但开启用药方案时仍受 S 档门槛约束 |
| 血清 | 虚空视界（Voidsight） | 0 | 同上 |

**评级门槛单一来源**：每项携带物品的"最低评级档位"（`CarryItemDef.MinTier`）只在 `Core/CarryItemCatalog.cs` 定义一次，AutoCarry 派发与 AutoDrugPolicy 写政策"携带"列共用该字段：

| 物品 | MinTier |
|------|---------|
| 活力水 / 佩诺西林 | A（AB/S 档携带） |
| 4 种强化血清 | S（S/SS/SSS 档携带） |
| 其余药品 | 无门槛（X） |

开启用药方案时，低于门槛的物品政策"携带"列强制为 0，AutoCarry 同步跳过——不会出现"派发了又被系统丢地上"。
未开启用药方案时，AutoCarry 只保留原有面板行为（不额外施加评级门槛）。

**重要**：药品实际携带量仍受药品政策 UI 中"携带"列的值（`takeToInventory`）限制。
RimWorld 药品政策系统每 tick 检查背包，实际数量超过"携带"列就会把多余的丢地上——硬塞 0 携带的药品必然立刻被丢弃。
两种做法都可行：

1. 开启"用药方案"：MOD 自动把面板数量写入 AE-* 三套政策的"携带"列（推荐）
2. 不开启：AutoCarry 按 `min(面板数量, 当前政策携带列)` 派发，需要玩家自己把政策"携带"列调到不低于面板数量

### 食物优先级

食物按"总量"控制：统计背包中所有食物类型的合计数量，只补差额；具体类型按以下顺序选取第一个有货的：

| 优先级 | DefName | 说明 |
|--------|---------|------|
| 0 | `MealSurvivalPack` | 包装食物（生存口粮）：不腐坏、便于远征 |
| 1 | `Pemmican` | 干粮：长久保存 |
| 2 | `MealLavish` | 奢侈餐 |
| 3 | `MealFine` | 精致餐 |
| 4 | `MealSimple` | 一般餐 |
| 5 | `MealNutrientPaste` | 营养糊（最低优先级兜底） |

缺失的 DefName（如 DLC 差异）静默跳过，自动降级到下一优先级。
旧行为是每种食物各带 x3（最多 18 个），现在改为总量控制，避免撑爆背包。

### 适用范围过滤

- **食尸鬼**：跳过（用户明确要求"请勿为食尸鬼配置"）
- **机器人（机械族）**：跳过（通过 `PawnSuitabilityChecker.CanManageGear` 过滤，仅人类 like 通过）
- **奴隶**：跳过（用户决策"仅自由殖民者"）
- **医疗中/卧床休养**：跳过（复用 `PawnJobGuard.ShouldSkipForMedical`，避免打断手术）
- **仪式/聚会/商队组建参与中（含心灵仪式/婚礼/派对/授予仪式）**：跳过（`PawnJobGuard.IsInRitualOrGathering`，取药/取食会中断活动）
- **保护活动中**：跳过（`PawnJobGuard.IsDoingProtectedActivity`：睡眠/冥想/死眠/实体研究/玩家手动命令）
- **死亡/倒下**：跳过（无法去仓库拾取）
- **不需要睡眠者**：跳过清醒丸（`PawnCarryChecker.NeedSleep` 判定 `pawn.needs.rest == null`）
- **药品政策"携带"列为 0**：跳过对应药品（`PawnCarryChecker.GetDrugCarryCount` 反射读取 `DrugPolicyEntry.takeToInventory`；政策无条目/不允许/携带=0 都视为不带，避免被游戏丢地上）

### 派发机制

- **触发**：周期 6000 tick（约 100 秒）+ 【自动】面板开启时立即触发
- **战斗过滤**：按地图阻塞（`CombatGate.IsBlocked`）——有玩家侧战斗信号（征召或非狩猎 `alwaysShowWeapon` Job）的地图暂停派发，其他地图照常；狩猎不计入战斗；`skipAutoInCombat` 关闭时不阻塞
- **单次单 Pawn 单物品**：每周期每 Pawn 最多派发一个 `TakeInventory` Job，避免互相覆盖；缺其他物品下周期再处理
- **物品查找**：`map.listerThings.ThingsOfDef(def)` + 手动最近搜索，跳过 Spawned=false / Forbidden / 已被他人预约的目标（`map.reservationManager.CanReserve` 检查）/ 允许区域外的目标（`EffectiveAreaRestrictionInPawnCurrentMap`，殖民者划定允许区域后只在区域内拾取，防止跑出安全区）/ 迷雾中的目标（寻路不可达且拾取等于探雾作弊）
- **派发数量**：`Math.Min(缺失量, 目标堆叠数)`，避免一次拿空整个仓库堆
- **错误隔离**：单 Pawn 失败 `Log.ErrorOnce` 不影响其他 Pawn，salt=0xA400

### 入口

- **MOD 选项** → 启用/禁用"自动携带"（`AESettings.autoCarryEnabled`，默认关闭）
- **底部【自动】→ 自动携带面板**（启用开关位于页面顶部）
  - "启用自动携带"勾选框：勾选时立即执行一次携带分配（受战斗过滤），并启用周期自动；取消勾选仅停止自动派发，保留当前背包物品（不主动清空）
  - "携带食物总量"：位于"食物"块，0–20，按总量补给
  - "成瘾品"块：10 项逐项滑条（0–10），标签实时显示 `物品名 xN`；块底部为"用药方案"开关与"立即分配用药"
  - "强化血清"块：仅高价值开关 + 4 项逐项滑条
  - "恢复默认携带"：药品与血清数量恢复默认（食物总量与周期不受影响）
  - **默认关闭**（与评级/工作/标记的默认勾选不同，避免无需求玩家被自动派发 Job 打扰）
  - **持久化**：开关/数量变化经统一写盘管线防抖落盘（停止修改 ≥0.25s 后写入 `ModSettings`，关闭面板立即强制落盘；存档键 `ae_autoCarryEnabled`、`ae_carryItemEntries` 等），重启游戏后保留

## 自动装备（AutoEquip）

`AutoEquip/` 模块按角色白名单为殖民者选择主武器与服装，并把副武器、手雷放入背包。**默认关闭**，避免无需求玩家被自动派发 Job 打扰。默认不包含难民、逃兵等任务临时成员，避免其离开时带走装备。

### 选择优先级

1. **特化武器 > 一般武器**
   - 特化武器 = 带**非装饰** `WeaponTraitDef` 特性的独特武器（Odyssey，`CompUniqueWeapon`）或人格武器（Royalty，`CompBladelinkWeapon`）。
   - 纯装饰特性（只影响美观/市价，如镶金、镶玉、丑陋）不计入，只带装饰特性的武器**降级为普通武器**参与比较。战斗特性覆盖：`statOffsets`/`statFactors` 中除 Beauty/MarketValue 外的属性修正、`equippedStatOffsets`、`equippedHediffs`/`bondedHediffs`、`bondedThought`/`killThought`、`damageDefOverride`/`extraDamages`、`additionalStoppingPower`/连发修正/`ignoresAccuracyMaluses`、`abilityProps`、`neverBond` 与自定义 `workerClass`。
2. **同为特化武器**：战斗特性价值高者优先（`Σ 特性价格`，其中 Royalty 人格特性读 `marketValueOffset`、Odyssey 独特特性读 `statOffsets` 里的 `MarketValue` 偏移；正数=好特性、负数=差特性），同分再比战斗评分。只要存在战斗特性即为特化武器（价值总和为 0 或负数也算），只带纯装饰特性才降级。
3. **同为一般武器**：`TechLevel` 科技等级高者优先（例如有工业枪械时不会再选新石器短弓/匕首），同科技再比战斗评分，品质只作近似兜底。
4. 同分兜底：`defName`，保证排序稳定不来回切换。

换装判断与排序同口径：特化只允许升级、一般武器只在科技更高或同科技战斗评分达到「换装最小提升」时才换，科技更低时不会降级；已有装备/穿戴/取物 Job 的殖民者本轮跳过，不可达的候选不会派发 Job；一般武器战斗评分为 0（无弹道/无伤害的异常 Def）不会进入主武器或副武器候选。「最低品质」只过滤一般武器与服装，特化武器（独特/人格武器）不受此限制。

**市价不参与任何排序与换装判断**：翡翠/黄金等高价材质只抬高售价，不代表战斗力，因此不会被优先选中。投掷物按弹丸伤害与爆炸范围选择，同样不看市价。

特性好坏完全读取游戏数据，不维护人工好坏表，MOD 新增特性自动兼容。战斗评分按原版最终属性计算并叠加角色权重（前排偏近战、射手偏远程）：远程命中读 `AccuracyTouch/Short/Medium/Long` 属性（已含品质与特性修正），伤害/穿甲直接采用 `GetDamageAmount(weapon)`/`GetArmorPenetration(weapon)` 最终值（不重复乘品质乘数），预热/射程乘 `RangedWeapon_WarmupMultiplier`/`RangedWeapon_RangeMultiplier`，连发数与连发间隔按独特武器特性修正；近战读 `MeleeWeapon_AverageDPS` 与 `MeleeWeapon_AverageArmorPenetration`，Combat Extended 等改数值的 MOD 也能生效。

### 角色白名单

行 = 殖民者栏五类角色，列 = 近战主武器 / 远程主武器 / 投掷物 / 副武器数：

| 角色 | 近战 | 远程 | 投掷物 | 副武器数（默认） |
|------|------|------|--------|------------------|
| 前排 | ☑ | ☐ | ☐ | 0 |
| 射手 | ☐ | ☑ | ☑ | 2 |
| 工人 | ☐ | ☑ | ☐ | 0 |
| 贸易 | ☐ | ☑ | ☐ | 0 |
| 其他 | ☐ | ☑ | ☐ | 1 |

- 近战/远程同时勾选时，按科技等级与战斗评分二选一。
- 未勾选的类别不会被自动装备。
- 副武器数 0–3，点击表格内数字循环切换。
- 投掷物勾选后，按“投掷物种类上限”（默认 2）把不同种类的手雷/燃烧弹放入背包。

### 服装与护甲范围

- 只读取殖民者当前 **管理 → 着装** 政策的 `ThingFilter`，只从政策允许的服装中选择；**不修改、不覆盖**玩家的着装政策。
- 额外检查部位适配、层冲突、污损/生物编码，并计算整套护甲、绝缘、移速/工作惩罚与耐久评分。
- 护甲与服装由独立子开关「自动穿戴护甲与服装」控制（默认开启，继承自动装备总开关）；关闭后只自动换武器。
- 提升不足「换装最小提升」（默认 10%）时保留当前衣物，防止反复穿脱；战斗档案下该阈值提高到 15%。
- 不会替换满足意识形态角色服装或 Royalty 头衔要求的衣物；识别到锁定衣物同样跳过。
- 同款衣物按物品实例判定冲突（两件同 def 的衣物同样互斥），候选须可达，避免反复无效派发；服装档案切换统一有 2500 tick 冷却。

### 护甲评分（整套装备）

装甲不是按单件比较，而是先构造「当前衣物 − 冲突件 + 候选件」这一整套，再整体评分，避免只顾单件数值却拆掉关键覆盖层。

- **护甲分量**：按原版 `ArmorUtility` 的结算口径计算。每个部位按 `coverageAbs` 加权，同一部位的多层衣物**串行乘性叠加**（不是取最高值）；单层剩余伤害 `a<=1 ? 1-0.75a : 0.5-0.25a`，其中 `a = clamp(护甲 - 穿透, 0, 2)`。锐/钝/热三类按角色权重合成（前排最看重锐器，工人权重最低）。
- **舒适分量**：绝缘按体感需求折算——需求由「不含当前衣物的固有舒适区间」与环境温度计算，候选评分与当前穿着无关（不会因穿上保暖衣后需求归零而反向换装）；严寒/酷暑档案只看对应的那一侧。
- **机动/工作分量**：读取 `equippedStatOffsets` 中的原始移速与全局工作速度偏移，不再受 `GetStatValue` 的 base 1.0 干扰。
- **耐久分量**：整套取最低耐久；品质只作硬门槛（`equipMinQuality`，默认极差=不设下限），不再重复计分。
- **冲突成本**：换一件需要丢下 2 件以上衣物时放弃该候选；丢 1 件仍会扣分，避免无意义的脱穿。
- **档案**：和平期工作档案、严寒、酷暑；可选战斗档案（默认关闭，见下）。

评分预设三档（稳健 / 重甲优先 / 轻装优先）只调整五类分量的权重取向，不做权重滑杆。

### 战斗/工作双档案（默认关闭）

勾选后，地图上出现敌对单位时，为「未被征召 + 15 格内没有敌人」的殖民者提前换上偏重护甲的一套，只换服装、不动武器；袭击结束后按 2500 tick 滞回保持战斗档案，再切回工作装。

- 切换冷却 2500 tick（对工作/严寒/酷暑/战斗所有档案切换统一生效），每轮袭击每人最多 2 次切入战斗档案；已进入战斗档案后逐件补齐整套护甲不重复消耗次数。
- 换装提升阈值提高到 15%，避免袭击中因微小差异反复跑动。
- 只从地面现有物品中挑选战斗服，不新增衣架/存放区，也不写入任何存档字段。

### 边界处理

- **裸体主义者**：默认整 Pawn 跳过自动穿衣。勾选「裸体主义者护甲例外」后，仅在寒冷/炎热档案（确有保暖/散热需求）放行。
- **奴隶/囚犯**：不纳入自动装备，其着装仍由玩家政策或囚犯管理负责。
- **换下的衣物**：按原版 `Wear` Job 行为丢弃在地面，不额外派发回仓 Job（避免 Job 预算翻倍）。
- **耐久下限**：低于「护甲最低耐久」（默认 25%）的候选件不会被主动换上（按候选件自身耐久判断，其他部位的正常升级不受已穿低耐久旧衣影响）；低于下限的候选仅在替换掉耐久更差的旧件时放行；若当前整套最差耐久已低于下限，允许换成耐久更高的衣物（即使提升不足阈值）。
- **距离**：候选超出「护甲最远拾取距离」（默认 40 格）则放弃本次换装，宁可穿工作服也不横穿地图。

### 副武器与手雷边界

- 主武器进入装备栏；副武器与手雷只放入背包，**不占用主武器栏**。
- **同类互斥**：主武器与所有副武器两两不能同类型。类型按 1.6 的 `WeaponClassDef`（如 `ShortShots` / `LongShots`）判定，泵动霰弹枪与链式霰弹枪同属 `ShortShots`，不会一把做主武器、另一把做副武器；MOD 武器缺类别时回退到 `weaponTags`（排除 `SimpleGun`、`IndustrialGunAdvanced` 等过泛标签）。
- 已带在背包里的旧同类副武器**不会被主动卸下**，只阻止后续再选。
- 原版不会自动切换背包武器、也不会从背包自动投掷手雷；需要玩家手动操作。
- 不跨殖民者扒装，只取地图上已生成、未禁用、未被预留的物品。

### 执行与过滤

- **触发**：周期（默认 6000 tick / 100 秒，可调 30–300 秒）+ 武器/服装生成或销毁事件置脏 + 【自动】面板“立即装备”。
- **战斗过滤**：按地图阻塞（`CombatGate.IsBlocked`），被阻塞地图不收集装备候选也不派发；开启战斗/工作双档案后，袭击换装窗口内例外放行（窗口仍为全局语义、周期降为 300 tick，只换服装，且只处理身后 15 格无敌人的 Pawn）
- **跳过**：食尸鬼、奴隶、囚犯、儿童、非自由殖民者、征召/倒地/精神崩溃、医疗中/卧床休养、仪式/聚会/商队组建、睡眠/冥想/死眠/实体研究、玩家强制 Job。
- **任务临时成员**：难民、逃兵等 quest lodger 默认不自动装备（他们离开殖民地时会带走装备）；勾选「允许为难民等临时成员装备」后与正式殖民者同样处理。已被他们穿上的装备不会被主动收回。
- **单 Pawn 单 Job**：每轮每个殖民者最多派发一个 `Equip` / `Wear` / `TakeInventory` Job，失败下轮再试。
- **错误隔离**：单 Pawn 失败 `Log.ErrorOnce` 不影响其他殖民者，salt=0xA700；分配器内部 salt=0xA940。

### 入口

- 底部【自动】→ **自动装备** 标签页
  - 启用自动装备（勾选时立即执行一次，受战斗过滤）
  - 允许为难民等临时成员装备（默认关闭）
  - 检查周期、立即装备、恢复默认白名单
  - 角色装备白名单表单、最低品质、换装最小提升、投掷物种类上限
  - 护甲与服装：独立子开关、战斗/工作双档案、裸体主义者例外、评分预设、最低耐久、最远拾取距离
  - 着装范围与副武器限制说明

## 用药方案自动配置（AutoDrugPolicy）

`AutoDrugPolicy/` 模块按殖民者评级自动创建并分配 3 套用药方案（DrugPolicy），与 AutoCarry 协同——AutoDrugPolicy 配置药品政策的"携带"列（takeToInventory），AutoCarry 读此字段去仓库补库存。

### 评级映射

| 评级范围 | 药品政策 | 政策内容 |
|----------|---------|---------|
| S / SS / SSS | **AE-S** | 社交用药 + 清醒丸/活力水/佩诺西林/精神茶（数量取携带面板配置）+ 4 种强化血清 |
| A / B | **AE-AB** | 同 AE-S 配置，但**不含血清** |
| C / D / X | **AE-CDX** | 社交用药 + 清醒丸 + 精神茶（活力水/佩诺西林仅 AB/S 档，血清仅 S 档） |

**关于强化血清**：强力血清（JuggernautSerum）、钢血血清（MetalbloodSerum）、思滞血清（MindNumbSerum）与虚空视界血清（VoidsightSerum）是 Anomaly DLC 特殊物品，**没有 Comp_Drug 组件**，不会出现在药品政策 UI 的药品列表里。但 `Pawn_InventoryTracker.FirstUnloadableThing` 只检查政策里已有的条目，因此自动生成的 AE-* 政策会为 S 档写入血清条目并设置 `takeToInventory`，确保 AutoCarry 携带的血清不会被游戏丢下。

### RimWorld DrugPolicy 机制（反编译验证 2026-08-10）

- **默认初始化**：`new DrugPolicy(id, label)` 构造函数调用 `InitializeIfNeeded()`，为所有 `IsDrug` 物品创建默认条目（仅 `allowedForAddiction=true`，其他默认 false/0）
- **`takeToInventory` 是核心**：`Pawn_InventoryTracker.FirstUnloadableThing` 遍历 DrugPolicy，`takeToInventory>0` 的药品加入"保留列表"，背包中 `takeToInventory=0` 的药品会被自动卸下——这是"携带了会自己丢掉"的根因
- **自动补库存**：`JobGiver_MoveDrugsToInventory` 自动派发 TakeInventory Job，按 `takeToInventory - 当前背包数量` 补充
- **`takeToInventoryTempBuffer`**：UI 文本框缓冲，需同步设置避免政策 UI 显示空

### 基本配置（所有档共用）

3 套政策的基本配置均在 RimWorld 默认条目基础上修改字段（**不清空列表**，保留默认所有药品条目）：

| 药品 | allowedForJoy | allowedForAddiction | allowScheduled | daysFrequency | takeToInventory |
|------|--------------|--------------------|---------------|--------------|----------------|
| 啤酒（Beer） | true | true | false | — | 面板配置（默认 0） |
| 烟叶（SmokeleafJoint） | true | true | false | — | 面板配置（默认 0） |
| 精神茶（PsychiteTea） | true | true | **true** | **2** | 面板配置（默认 1） |
| 魔鬼素（Luciferium） | false | true | false | — | 面板配置（默认 0） |
| 清醒丸（WakeUp） | false | true | false | — | 面板配置（默认 1） |
| 薄片（Flake） | false | **false** | false | — | 面板配置（默认 0） |
| 亚咯（Yayo） | false | **false** | false | — | 面板配置（默认 0） |
| 仙馔（Ambrosia） | false | true | false | — | 面板配置（默认 0） |

**设计要点**：
- **危险成瘾品禁止**：薄片（Flake）与亚咯（Yayo）为 psychite 系强成瘾品，显式设 `allowedForAddiction=false`（覆盖 RimWorld 默认 true），成瘾者不再自动服用，强制戒断
- 计划服用（`allowScheduled`）只允许精神茶（2 天 1 次）与佩诺西林（AB/S 档，5 天 1 次）
- 魔鬼素不预支不计划服用（仅满足依赖，永久成瘾者每天自动服用）
- 清醒丸不计划服用但预支 1 个备用
- 其他成瘾品默认 `allowedForAddiction=true`（RimWorld 自带，满足依赖；薄片/亚咯除外）

### 叠加规则

AB/S 档额外叠加：

| 药品 | allowedForAddiction | allowScheduled | daysFrequency | takeToInventory |
|------|--------------------|---------------|--------------|----------------|
| 活力水（GoJuice） | true | false | — | 面板配置（默认 1） |
| 佩诺西林（Penoxycyline） | true | **true** | **5** | 面板配置（默认 1） |
| 强力血清（JuggernautSerum） | false | false | — | 面板配置（默认 1，仅 S 档） |
| 钢血血清（MetalbloodSerum） | false | false | — | 面板配置（默认 1，仅 S 档） |
| 思滞血清（MindNumbSerum） | false | false | — | 面板配置（默认 1，仅 S 档） |
| 虚空视界血清（VoidsightSerum） | false | false | — | 面板配置（默认 0，仅 S 档） |

- **CDX 档**：基本配置（不含活力水/佩诺西林/血清）
- **AB 档**：基本 + 活力水 + 佩诺西林
- **S 档**：AB + 4 种强化血清

### 携带数量同步

AutoDrugPolicy 每次重建 AE-* 政策时，会把【自动】→ 自动携带面板里的逐项数量写入 `takeToInventory`：

- 面板数量为 0 → 政策"携带"列为 0（该药品/血清不会被预支携带）
- 低于档位允许范围的药品强制 0：门槛统一取 `CarryItemDef.MinTier`（活力水/佩诺西林 A，血清 S）
- 未开启自动用药方案时，AutoCarry 按 `min(面板数量, 政策携带列)` 派发，避免"拿了又被系统丢地上"
- 开启自动用药方案时，AutoCarry 也按 `MinTier` 跳过低于门槛的物品，与政策口径一致

### 关键字段说明

`DrugPolicyEntry` 字段（探针验证全部公开）：

| 字段 | 类型 | 含义 |
|------|------|------|
| `drug` | ThingDef | 药品定义 |
| `allowedForJoy` | bool | 是否允许娱乐服用 |
| `allowedForAddiction` | bool | 是否允许满足依赖服用（RimWorld 默认 true） |
| `allowScheduled` | bool | 是否启用计划服用 |
| `takeToInventory` | int | **携带到背包的目标数量（>0 才不会被游戏自动卸下）** |
| `daysFrequency` | float | 计划服用频率（天） |
| `onlyIfMoodBelow` | float | 仅当心情低于此值时服用 |
| `onlyIfJoyBelow` | float | 仅当娱乐低于此值时服用 |
| `takeToInventoryTempBuffer` | string | UI 文本框缓冲（需同步 takeToInventory） |

### 政策生命周期

- **创建**：MOD 启动后首次启用 `autoDrugPolicyEnabled` 时，检查 DrugPolicyDatabase 中是否存在 `AE-S`/`AE-AB`/`AE-CDX` 三套政策，不存在则创建并按预设修改字段
- **幂等重置**：已存在的同名政策**重新填充字段**（覆盖旧内容，确保最新预设生效）——修复旧版本漏设字段的 bug
- **补全条目**：`FillPolicyEntries` 反射调用 `InitializeIfNeeded(false)` 补全缺失的 RimWorld 默认药品条目
- **保留列表**：不清空 entriesInt，只修改对应药品字段，其他药品保持 RimWorld 默认（`allowedForAddiction=true`）
- **分配**：按 `CombatEvaluator.GetCombatTier` 评级自动分配对应政策到 `pawn.drugs.CurrentPolicy`

### 触发方式

- **周期触发**：每 3000 tick（约 50 秒，与评级周期一致）自动重分配
- **事件触发**：殖民者数量增加时立即重分配（新增殖民者需分配对应政策）
- **【自动】面板开启**：玩家在面板勾选时立即执行一次（弹消息框反馈）
- **不需战斗过滤**：分配 DrugPolicy 不取消 Job，可在战斗中安全执行

### RimWorld 1.6 API 兼容

`DrugPolicy.entriesInt` 字段与 `InitializeIfNeeded` 方法在编译 DLL 中为私有，统一用反射访问：
- `DrugPolicyPresets`：反射读取 `entriesInt` 字段、调用 `InitializeIfNeeded(false)` 补全条目、添加新条目到列表
- `AutoDrugPolicyManager`：反射读取 `DrugPolicyDatabase.policies` 列表，构造 `new DrugPolicy(id, label)` 后添加

### 入口

- **MOD 选项** → 启用/禁用"用药方案"（`AESettings.autoDrugPolicyEnabled`，默认关闭）
- **底部【自动】→ 自动携带面板** → "成瘾品"块底部的"用药方案"勾选框
  - **勾选时**：立即创建政策并分配
  - **取消勾选时**：仅停止自动执行，已分配的政策不变
  - **默认关闭**
  - **持久化**：同 AutoCarry，开关状态变化经统一写盘管线防抖落盘（关闭面板立即强制落盘；存档键 `ae_autoDrugPolicyEnabled`），重启游戏保留

## 架构模型

### 目录结构

```
Source/AutoEverything/
├── AutoEverything.csproj                  # C# 7.3 项目文件
├── Core/                                  # → namespace AutoEverything.Core
│   ├── ModController.cs                   # MOD 入口，StaticConstructorOnStartup
│   ├── HarmonyPatches.cs                  # Harmony 补丁：DoSingleTick 全局入口 + 角色定位图标 + 地图高价值标记
│   ├── AutoEverythingMod.cs               # Mod 设置入口
│   ├── AutoEverythingGameComponent.cs     # GameComponent：仅旧存档兼容（新存档不再写入，Tick 入口已改 DoSingleTick）
│   ├── AESettings.cs                      # ModSettings 持久化 + 设置窗口（主 partial）
│   ├── AESettings.TierTag.cs              # AESettings partial：评级标签应用/清除/排序
│   ├── ColonistBarSortMode.cs             # 殖民者栏排序枚举
│   ├── ColonistBarRoleGrouping.cs         # 殖民者栏按角色分组（Entry.group 重编 + 绘制位置重算）
│   ├── DLCCompat.cs                       # DLC API 安全包装（IsGhoul）
│   ├── AEDebug.cs                         # AEDebug 日志工具
│   ├── PawnSuitabilityChecker.cs          # Pawn 适配性过滤（仅 Humanlike 通过）
│   ├── PawnJobGuard.cs                    # 医疗/休养/仪式/聚会/保护活动守卫（避免打断手术/仪式/睡眠等）
│   ├── PawnCollector.cs                   # 殖民者+食尸鬼统一收集（AllManagedPawns）
│   ├── TierCacheService.cs                # 评级共享缓存（2500 tick TTL，自动 cleanup）
│   ├── SettingsFlushRules.cs              # 设置写盘防抖判定纯逻辑（停改 0.25s 后落盘，可单测）
│   ├── CustomTierRules.cs                 # 自定义评级条目解析/匹配/旧格式迁移纯逻辑（ADR 0003，可单测）
│   ├── CombatSignalRules.cs               # 玩家侧战斗信号判定纯逻辑（狩猎不算战斗，可单测）
│   ├── SchedulerRules.cs                  # 调度到期/首次错峰偏移/重阶段选择纯逻辑（可单测）
│   ├── CombatGate.cs                      # 按地图战斗阻塞集合（AutoExecutor 写入，分配器只读）
│   ├── UiActionQueue.cs                   # UI 延迟重动作位标队列（入队去重、固定顺序出队，可单测）
│   ├── TierTagHelper.cs                   # 评级前缀剥离工具
│   ├── TraitDefCache.cs                   # TraitDef 查询缓存
│   ├── PassionHelper.cs                   # VSE 兼容 passion tier 映射
│   ├── AutoExecutor.cs                    # 自动执行调度器（评级/工作/标记/携带/装备）
│   ├── RuntimeState.cs                    # 会话切换入口：换档/读档时统一重置各模块运行时静态状态
│   ├── RuntimeStateCore.cs                # 会话切换判定纯逻辑（tick 回退兜底，可单测）
│   ├── AESettings.Equip.cs                # AESettings partial：自动装备配置与白名单持久化
│   └── CombatTier.cs                      # 全局价值档次枚举
├── RoleEvaluation/                        # → namespace AutoEverything.RoleEvaluation
│   ├── PawnRole.cs                        # 角色检测 + ArmorPreference（用于 IsBackRow 狩猎判定）
│   ├── GearContext.cs                     # 情境检测（内部判定，无界面展示）
│   ├── GearContextCore.cs                 # 温度情境判据与对称滞回状态机（纯逻辑，可单测）
│   └── CombatEvaluator.cs                 # 评级计算 + 档内精排技能和
├── AutoWork/                              # → namespace AutoEverything.AutoWork
│   ├── WorkAllocator.cs                   # 工作优先级自动分配（主 partial + WorkAllocationConfig 内嵌 struct）
│   ├── WorkAllocator.Assignment.cs        # WorkAllocator partial：单工作/组分配 + 辅助工作分配
│   └── WorkAllocator.Comparer.cs          # WorkAllocator partial：三因子排序比较器 + ApplySkillFloor
├── AutoMarkPawn/                          # → namespace AutoEverything.AutoMarkPawn
│   ├── PawnMarker.cs                      # S+ 高价值扫描通知（全人类单位扫描 + 消息通知）
│   ├── RoleIconDef.cs                     # 角色定位判定（前排/远程/手工/贸易 4 种 + 统一深红色常量）
│   └── RoleIconTextures.cs                # 角色定位纹理（程序化生成 4 个 32x32 RGBA 纹理）
├── AutoCarry/                             # → namespace AutoEverything.AutoCarry
│   ├── CarryPolicy.cs                     # 携带物品清单（食物总量 + 逐项目录策略 + CarryEntry struct）
│   ├── CarryAllocator.cs                  # 携带分配器（周期派发 TakeInventory Job）
│   └── PawnCarryChecker.cs                # 殖民者携带适用性检查（硬过滤 + 软过滤）
├── AutoEquip/                             # → namespace AutoEverything.AutoEquip
│   ├── EquipRules.cs                      # 角色装备白名单（纯逻辑，可单测）
│   ├── EquipPolicy.cs                     # 武器比较器/换装阈值（纯函数）
│   ├── WeaponClassifier.cs                # 近战/远程/投掷/特化武器识别与战斗特性价值读取
│   ├── WeaponScorer.cs                    # 武器战斗评分（DPS/命中/射程/穿甲）
│   ├── ApparelScore.cs                    # 护甲评分内核（档案/预设权重/整套评分，纯逻辑可单测）
│   ├── ApparelScorer.cs                   # 从 Pawn 与 Apparel 读取护甲/绝缘/偏移数据并构造整套输入
│   ├── ApparelSelector.cs                 # 着装政策筛选、冲突件收集、意识形态/头衔要求保护
│   └── EquipAllocator.cs                  # 装备分配器（扫描/Reserve/派发 Job/双档案状态机）
└── UI/                                    # → namespace AutoEverything.UI
    ├── MainTabWindow_AutoEverything.cs          # 底部【自动】配置窗口入口/标签栏/生命周期/共享绘制工具
    ├── MainTabWindow_AutoEverything.Rating.cs   # 人员评级页
    ├── MainTabWindow_AutoEverything.Person.cs   # 分组标记页（角色分组 + 头像标识规则 + 高价值标记）
    ├── MainTabWindow_AutoEverything.Work.cs     # 工作自动页
    ├── MainTabWindow_AutoEverything.Carry.cs    # 自动携带页（含用药方案配置块）
    ├── MainTabWindow_AutoEverything.Equip.cs    # 自动装备页
    ├── MainTabWindow_AutoEverything.General.cs  # 通用调试页
    ├── UiScope.cs                               # UiScope / SectionScope 作用域封装（统一状态恢复与卡片绘制）
    └── ConfigTabLayout.cs                       # ConfigTab 枚举 / 标签启用圆点规则 / 滚动与卡片几何纯逻辑
```

**模块职责说明：**
- **Core**：基础工具与全局状态（MOD 入口、GameComponent、Harmony 补丁、设置、调试、DLC 兼容、Pawn 适配性、医疗/仪式/保护活动守卫、Pawn 收集、评级缓存、前缀工具、特质缓存、VSE 兼容、自动执行调度、全局价值档次）
- **RoleEvaluation**：角色与情境评价（角色检测、情境检测、角色评级评估）
- **AutoWork**：工作优先级自动分配（主分配器 + 分配 + 比较器三 partial）
- **AutoMarkPawn**：殖民者栏角色定位图标（前排/远程/手工/贸易 4 种，基于特质组合判定）+ S+ 全人类单位扫描消息通知
- **AutoCarry**：背包物资自动补给（食物/药品/血清）
- **AutoEquip**：按角色白名单自动选择主武器与服装/护甲，副武器/手雷放入背包
- **UI**：玩家界面（底部【自动】配置窗口）

> 旧 AutoEquipment 模块（全图贪心 + 跨殖民者扒装）已移除；AutoEquip 是白名单制的独立重写版本。

未来扩展（自动机械族/自动训练等）可在 `Source/AutoEverything/` 下新增独立模块文件夹，按上述命名空间约定扩展。

### 评估周期

| 路径 | 周期 | 说明 |
|------|------|------|
| Harmony Postfix on `TickManager.DoSingleTick` | 每 tick | 调用 `AutoExecutor.TryTick()`；不向存档注入 GameComponent，旧存档残留组件双路调用由 60 tick 门控保证幂等 |
| `RuntimeState` 会话切换检测 | 每 tick（轻量引用比较） | `TryTick` 第一行检查 `Current.Game` 引用变化或 tick 回退：换档/读档/新开局时统一重置各模块运行时静态状态（主开关关闭时同样执行） |
| `AutoExecutor` 殖民者检查 / 合并扫描 | 60 tick | 单次 `SweepWorldSignals` 同时产出殖民者计数、人类like 计数、玩家侧战斗阻塞地图与敌对存在标志（按需惰性计算）；殖民者数量增减时标记 `work.pending`，增加时立即触发评级 |
| `AutoExecutor` 工作重配 | 事件驱动 + 配置周期（默认 3600 tick）+ 冷却 2500 tick + 按地图战斗阻塞 | 殖民者增减时标记待触发；重阶段调度每检查周期最多执行一个，逾期最大者优先（并列 work → equip → carry），被延后者保持到期状态；仅跳过被阻塞地图的 Pawn，【自动】面板手动触发先刷新信号、全部地图阻塞时拒绝 |
| `AutoExecutor` 人员评级 | 3000 tick | 周期 + 新增殖民者 + 【自动】面板"立即评级"触发（不占重阶段名额） |
| `AutoExecutor` 自动装备 | 配置周期（默认 6000 tick）+ 装备生成/销毁事件 + 按地图战斗阻塞 | 扫描未阻塞地图的武器/服装，按角色白名单派发 Equip/Wear/TakeInventory；战斗阻塞、医疗、仪式、睡眠中跳过；每 Pawn 每轮最多一个 Job |
| `AutoExecutor` 全人类单位检查 | 60 tick（合并扫描结果） | 可管理人类like 数量增加时立即触发 Mark 扫描，有新高价值目标时弹消息 |
| `AutoExecutor` 高价值标记 | 殖民者栏 Postfix 绘制 + 人员变动事件 | 殖民者栏 Rect 右上角绘制角色定位图标（前排盾/远程弓/手工锤/贸易钱袋，统一深红色）；S+ 单位扫描消息通知；与相机缩放解耦；【自动】面板切换时全局重扫描并弹消息；取消勾选自动停止绘制 |
| 角色缓存 | `RoleCacheInterval`（2500 tick） | 避免每 tick 重复检测 |
| 死亡 Pawn 字典清理 | 60000 tick | `RoleDetector`/`ContextDetector` 残留条目清理 |

## 设计原则：逻辑杜绝而非事后清理

动物、机械族、昆虫、异常实体等不适用类别**绝不进入**自动管理流程（食尸鬼属 Humanlike，按下面分模块策略处理）：

| 入口 | 防御 |
|------|------|
| `PawnSuitabilityChecker.CanManageGear` | 仅 `race.Humanlike` 通过（食尸鬼通过），用于工作分配候选收集、AutoMarkPawn 标记目标判定 |
| `DLCCompat.IsGhoul` | 工作分配候选收集时跳过食尸鬼（食尸鬼不参与工作分配，但仍参与评级标签与高价值标记） |
| `TickManager.DoSingleTick` 入口 | Harmony Postfix 零拦截，零 ThingDef.comps 注入，零存档组件写入，从源头杜绝与其他 MOD 的 Comp 注入冲突与存档残留 |

**食尸鬼处理策略**（分模块）：评级标签应用（`AESettings.ApplyTierTagsToAllPawns` 经 `PawnCollector.AllManagedPawns` 收集食尸鬼）、高价值标记（`PawnMarker.IsMarkableTarget` 不排除食尸鬼，归为 Colonist 类别标金星）；工作分配（`WorkAllocator.ReallocateAll` 通过 `DLCCompat.IsGhoul` 跳过食尸鬼，因为食尸鬼不参与 RimWorld 工作系统）。

**医疗/休养守卫**：全局工作重配入口 `WorkAllocator.ReallocateAll` 调用 `PawnJobGuard.ShouldSkipForMedical(pawn)` 跳过正在执行医疗工作（治疗/手术/救援）或卧床休养的殖民者，避免 `SetPriority` 取消手术 Job 导致手术死循环或重伤者死亡。

**仪式/聚会守卫**：`PawnJobGuard.IsInRitualOrGathering(pawn)` 跳过仪式/聚会/商队组建参与者（Lord 的 `LordJob_VoluntarilyJoinable` 覆盖 Ideo 仪式/婚礼/派对/音乐会/演讲/授予仪式，`LordJob_PsychicRitual` 覆盖 Anomaly 心灵仪式，`LordJob_FormAndSendCaravan` 覆盖商队组建），`SetPriority`/`TryTakeOrderedJob` 取消 Job 都会中断活动；参与者下个周期（仪式结束后）补配。

**玩家命令守卫**：`pawn.CurJob?.playerForced == true`（玩家右键手动指派）时跳过工作重配与取药派发——玩家命令优先级最高，优先级变化触发的 Job 重评估会取消玩家命令。

**保护活动守卫**（仅 AutoCarry）：`PawnJobGuard.IsDoingProtectedActivity(pawn)` 跳过正常睡眠（`LayDown`）、冥想（`Meditate`/`MeditatePray`）、死眠（`Deathrest`）、实体研究（`StudyInteract`）——取药打断会丢 psyfocus/deathrest 加成与研究进度；吃饭（`Ingest`）不拦，原生 Job 也常打断吃饭属正常节奏。

## 奴隶处理

奴隶（Ideology DLC）参与自动工作分配（作为殖民地劳动力）：

| 流程 | 奴隶处理 |
|------|---------|
| `WorkAllocator.ReallocateAll` 工作重配 | **奴隶参与分配**（通过 `map.mapPawns.SlavesOfColonySpawned` 收集） |
| 辅助工作 | 奴隶固定 priority=1（承担搬运/清洁） |
| 专业工作 | 按兴趣/技能标准规则分配 |

**奴隶收集**：`mapPawns.FreeColonistsSpawned` 不含奴隶，需单独遍历 `mapPawns.SlavesOfColonySpawned`。无 Ideology DLC 时该方法返回空列表，不影响无 DLC 环境。

## 性能约束

遵循 RimWorld MOD 开发的高性能约定：

- Tick 路径禁止 LINQ、禁止 `new List<>()`、禁止 `OrderBy`
- 集合用静态缓存或实例字段复用
- 评估日志走 `AEDebug.Log`，受 `debugLogging` 开关短路
- 可疑评分日志用 `Log.WarningOnce` 防刷屏

## 兼容性

- DLC API 调用前必须 `ModsConfig.XActive` 检查
- `DefDatabase.GetNamed` 后必须 null 检查
- 仅依赖 Harmony，无其他 MOD 依赖
- 兼容外星人 MOD（任何 `race.Humanlike` 种族）
- 支持存档中途添加

### Vanilla Skills Expanded（VSE）兼容

启动时反射检测 VSE 是否加载，构建 passion → tier 映射，运行时 O(1) 查询，无 Tick 路径反射开销。无 VSE 时仅处理原版 3 档（None/Minor/Major），行为与原版完全一致。

VSE 扩展的 6 种 passion 按以下规则统一处理：

| VSE passion | 中文名 | PassionTier | 处理规则 |
|-------------|--------|-------------|----------|
| `VSE_Apathy` | 冷漠 | -1 | 视为"无火及以下"：不参与评级 Major/Minor 计数；研究型判定满足"无火及以下" |
| `None` | 无火 | 0 | 原版无火 |
| `Minor` | 单火 | 1 | 原版单火 |
| `Major` | 双火 | 2 | 原版双火 |
| `VSE_Natural` | 自然 | 2 | 等同双火：评级 Major 计数；角色检测按双火处理 |
| `VSE_Critical` | 临界 | 3 | 高于双火：评级 Major 计数 |

设计要点：
- **Apathy 不加分**：Apathy(-1) 与 None(0) 均不计入评级 Major/Minor 计数
- **Major 计数含 Natural/Critical**：评级判定中 `tier >= Major` 含 Natural/Critical，符合"按双火处理"
- **Minor 计数不含 Major 及以上**：避免双计数，`tier == Minor` 严格匹配
- **反射失败降级**：VSE 检测异常时降级为原版 3 档，不阻断主功能

## 本地化

中英文双语，面向玩家的字符串均通过 `"Key".Translate()` 获取，禁止硬编码。

## 图片资源

| 资源 | 路径 | 用途 |
|------|------|------|
| Preview | `About/Preview.png` | Steam Workshop 预览图 |
| ModIcon | `Textures/UI/Icons/ModIcon.png` | Mod 列表图标（`About.xml` 的 `modIconPath`） |
| 角色图标 | `Textures/UI/Icons/Role/Role_{Tough,Ranged,Worker,Trader,Bond,BondHatched,Frontline,Default}.png` | 殖民者栏头像图标与分组框标签图标 |

### 资源加载时机

`ColonistBarRoleGrouping` 标记 `[StaticConstructorOnStartup]`，角色图标通过 `LongEventHandler.ExecuteWhenFinished` 延迟到主线程加载完成后填充，避免跨线程 `ContentFinder` 访问崩溃：

- **禁止**在普通类的静态字段初始化器中调用 `ContentFinder`——类型首次访问可能在非主线程（DefDatabase 扫描、Harmony 反射），触发 `Tried to get a resource from a different thread` 异常
- `reportFailure=false` 时未找到返回 null，调用方处理 null 回退为纯色标签

### 面板文字防换行

中文文字超宽时 `Widgets.Label` 默认换行，会撑乱单行布局导致显示不全。本 MOD 强制约定：

- 所有徽章/标签/数值行绘制前 `Text.WordWrap = false`，绘制后恢复
- 标签宽度用 `Text.CalcSize(labelText).x + 留白` 动态计算，禁止固定宽度
- 超宽文字截断优于换行：截断只丢尾部，换行会撑乱整个布局
- 完整信息放 `TooltipHandler.TipRegion`，徽章/标签本身只做概览

## 构建

```bash
make check          # 验证零警告零错误（规则强制）
make build          # 构建
make rebuild-check  # 完整重建后检查
```

要求 `.NET` SDK 与 RimWorld 1.6 的 `Assembly-CSharp.dll` 引用路径已配置。

## 测试

```bash
make test           # 编译并运行控制台测试，无需进游戏
```

测试运行器位于 `Test/AutoEverything.Tests/`，零外部测试框架依赖（不使用 xUnit/NUnit），通过 `InternalsVisibleTo("AutoEverything.Tests")` 调用主程序的 `internal` 方法。

### 纯逻辑核心模式

RimWorld 运行时依赖 `Pawn`/`Map`/`Faction` 等游戏内对象，难以脱离游戏进程构造。为支持单元测试，所有可测纯逻辑统一抽取为 `*Core` 静态方法，输入参数为简单 struct 或基础类型：

| 模块 | 纯逻辑方法 | 输入 struct | 说明 |
| --- | --- | --- | --- |
| `CombatEvaluator` | `EvaluateAutoTierCore` | `TierEvaluationInput` | 自动评级档次判定 |
| `WorkAllocator` | `ApplySkillFloorCore` | `int priority, int skillLevel` | 工作优先级保底规则 |
| `PawnMarker` | `GetMarkerCategoryCore` | `PawnMarker.CategoryInput` | 派系/状态 → 类别判定 |
| `PawnMarker` | `FormatMessageCore` | `List<MessageEntry>` + 文本参数 | 高价值列表消息拼装 |
| `PawnMarker` | `ComputeNewlyMarkedIds` | `HashSet<int>` + `List<int>` | dedup 跟踪纯逻辑 |
| `TierTagHelper` | `Strip` / `HasPrefix` | `string` | 评级前缀剥离/识别（已是纯 public，无需 `*Core` 抽离） |
| `RoleDetector` | `GetArmorPreference` / `IsBackRow` / `GetRoleOrder` | `Role` | 角色 → 护甲偏好/后排/排序优先级（已是纯 public，无需 `*Core` 抽离） |
| `CustomTierRules` | `TryParse` / `Matches` / `MigrateLegacy` | `CustomTierEntry` / `CustomTierPawnKey` | 自定义评级条目解析、ID+名字双条件匹配与旧格式迁移 |

**约定**：

1. `*Core` 方法不引用 `Pawn`/`Verse`/`RimWorld` 类型，输入参数为 struct 或基础类型
2. 生产方法（`GetMarkerCategory(Pawn)` 等）从 Pawn 收集字段填入 struct，再转调 `*Core`
3. `*Core` 标记 `internal`，通过 `InternalsVisibleTo` 暴露给测试程序集
4. 性能敏感路径（如 `ScanAndMark`）保留内联实现，`*Core` 仅供测试，避免额外遍历分配

当前覆盖：1166 个用例（含 `UiActionQueueTests` 29 / `TabStatusRulesTests` 24 / `ConfigTabLayoutTests` 26 / `CustomTierRulesTests` 60 等）。

## 文档同步检查清单

修改以下任一代码/规则时，**必须同步更新本 README 对应章节**，否则视为未完成：

| 修改的代码 | 同步的 README 章节 |
|-----------|-------------------|
| `PawnRole.cs` / `RoleDetector` | `## 角色检测规则` 表格 |
| `GearContext.cs` / `ContextDetector` | `## 情境检测规则` 表格 |
| `CombatEvaluator.cs` 评级规则 | `## 全局价值评级档次（CombatTier）` 表格 |
| `CombatEvaluator.cs` 评级方法分层 | `### 评级方法分层` 表格 |
| `AESettings.cs` 自定义评级 | `### 自定义评级识别码` |
| `AESettings.cs` 评级标签 | `### 全局人物评级标签` |
| `AESettings.cs` 排序 | `### 殖民者栏默认排序` 表格 |
| `WorkAllocator.cs` 分配规则 | `## 自动工作分配` 分配规则表格与统一四大原则 |
| `WorkAllocator.cs` 奴隶收集/狩猎限制 | `## 奴隶处理` |
| `AutoExecutor.cs` | `## 自动执行（AutoExecutor）` + `### 评估周期` 表格 |
| `PawnMarker.cs` / `AutoMarkPawn` 模块 | `### 高价值自动标记（AutoMarkPawn）` |
| `MainTabWindow_AutoEverything.cs` 底部开关与配置项 | `## 自动执行（AutoExecutor）` 入口章节 |
| `HarmonyPatches.cs` Tick 入口 / `AutoEverythingGameComponent.cs` 兼容策略 | `## 自动执行（AutoExecutor）` 入口章节 + `### 评估周期` 表格 + `## 设计原则：逻辑杜绝而非事后清理` |
| `RoleIconDef.cs` 图标缓存 / `PawnMarker.cs` 类别缓存 | `### 高价值自动标记（AutoMarkPawn）` + `### 评估周期` 表格 |
| 设计原则（不适用 Pawn 处理） | `## 设计原则：逻辑杜绝而非事后清理` |
| 新增/删除源文件 | `### 目录结构` 代码块 |
| 新增/修改图片资源 | `## 图片资源` 表格与 `### 资源加载时机` |
| `ColonistBarRoleGrouping.cs` 静态资源加载 | `### 资源加载时机` |
| 面板文字绘制逻辑 | `### 面板文字防换行` |

## 许可证

详见 [LICENSE](./LICENSE)。
