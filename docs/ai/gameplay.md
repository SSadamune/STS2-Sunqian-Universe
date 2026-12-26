# 卡牌、剧本与战斗规则

[返回指南](README.md) · [机制与结算顺序](../MECHANICS.md) · [联动 API](../MOD_INTEGRATION.md) · [测试选择](verification.md)

## 先还原卡牌在游戏里的身份

例如要拆分「博望悖论剧本」和「奶龙出山」，先找到双语文案、注册和引用，再决定哪些关系需要解除。

```powershell
rg -n '博望悖论|奶龙出山' sunqian-universe/localization/zhs
rg -n -i 'bowang_?paradox|milk_?dragon' Cards Powers Combat Script Character tests sunqian-universe/localization
```

| 问题 | 到哪里确认 | 常见遗漏 |
| --- | --- | --- |
| 谁能获得它 | `[RegisterCard]` 的池、`StableEntryStem`、构造函数的稀有度和生成条件 | `VisualCardPool` 决定外观。共用插画也不代表能互相转化 |
| 打出时做什么 | `CanonicalVars`、`CanonicalKeywords`、`OnPlay`、`OnUpgrade` 和对应 Power | 改了打出值，漏了升级差值、选项牌或后续记录 |
| 哪些机制认得它 | `SquCardTags.cs`、`SquKeywords.cs`、`Combat/`、`Interop/` | 「打击」查 `CardTag.Strike`。群体意图用 `MultiTargetCardIntent`，场上只剩一个敌人也可能是群攻 |
| 玩家在哪里看到它 | 卡面、关联悬停、状态、剧本纸页、奖励和图鉴 | 旧转换预览、旧关键词、图标或声音仍然出现 |

**盘点与设计**　分开统计可入池、初始、衍生、记录及可选内容。分析流派时列出启动牌、资源来源、消耗手段、防守、过牌和跨流派联动，再按费用、稀有度和第一幕可获得性找缺口。把「代码已实现」和「建议新增」分栏，用户只要建议时停在方案。

**新增或拆牌**　从目标分支找一个同类模型，明确注册池、费用、类型、目标、升级和资源。以公开版为例，[博望悖论剧本](../../Cards/BowangParadoxScript.cs) 注册在 `SunqianCardPool`，是罕见技能牌。[奶龙出山](../../Cards/MilkDragonEmerges.cs) 注册在 `TokenCardPool`，共用插画，独立二选一。除了断言能拿到新牌，还要查旧牌不会进入错误的池、旧「稍作修改」入口和预览已经移除。移植到其他角色分支时重新核对例外。

**改名与资源**　查[命名同步清单](../../.cursor/rules/card-content-rename-sync.mdc)和[资源伴生文件](../../.cursor/rules/godot-rename-sidecar-files.mdc)。检查关联能力、选择提示、路径、测试和旧引用。稳定标识涉及存档与外部调用，改动前查兼容影响。新增脚本和图片同步检查 `.cs.uid`、`.import`。共享素材先查所有使用方。

## 数值与事件要按结算顺序验证

1. 写清单位。`8(11)` 表示基础与升级后，`8(+3)` 表示基础和每级增量。区分每次打出、每次额外结算、每段命中、每个目标和每次越过门槛。
2. 写清数据来源。卡面预测、实际命中、格挡后扣血、被消耗的资源可能各不相同。预览和打出尽量共享纯计算，消耗、播音及发奖励留在实际结算回调。
3. 写清先后。若结算期间又获得同类资源，记录本次使用量。例如[无双乱舞](../../Cards/MusouAttack.cs)消耗起手时的拉伸，保留攻击期间「武关羽」新增的拉伸。用 `GuanDiFormTests` 中 `Musou_spends_only_the_stretch_it_started_with_and_keeps_new_martial_rewards` 检查。
4. 跨 `await` 后目标可能已经死亡、移出战斗或更换牌区。先保存仍需使用的上下文，再按实际结果处理后续目标。致死连锁见[灼烧案例](verification.md#灼烧致死后仍要传伤)。
5. 涉及多人和随机选择时，用正确的持有者、`PlayerChoiceContext` 和既有随机流。核对重放顺序、自动打出是否等待手选、候选为空时的行为。即使最后选中所有目标，跳过洗牌也会改变后续随机结果。

## 剧本分三层查

| 层 | 入口 | 负责什么 |
| --- | --- | --- |
| 来源牌 | [ScriptCardTemplate](../../Cards/ScriptCardTemplate.cs) | 打出自身效果，准备记录和选择 |
| 剧本集记录 | [ScriptRecordCardTemplate](../../Cards/ScriptRecordCardTemplate.cs) | 等级、累积内容、切换后要保留的进度及纸页 |
| 激活能力 | [ScriptSystem](../../Script/ScriptSystem.cs) 与 `Powers/` | 读取记录，执行激活、持续触发和失效，通知界面刷新 |

- **同名替换**先按旧记录结算失效，再提交升级与累积，最后激活。手动重选与只替换冲突项的路径分别核对。素材复用首次加入、再次打出升级来源、单次升级保留高等级的差异见[升级表](../MECHANICS.md#升级)。
- **双分支**看[博望悖论用例](../../tests/SunqianUniverse.Tests/Cards/BowangParadoxTests.cs)。首次写入两条记录，激活所选分支。进军和放火各在激活时处理相应弃牌。旧[手测表](../testing/MANUAL_TEST_CASES.md)中「失效时弃灼烧牌」已过时，可复用混合手牌的准备方法。
- **累计触发**看[关羽记录](../../Cards/GuanYuScriptRecord.cs)和[能力](../../Powers/GuanYuScriptPower.cs)。文关羽先得 7 格挡，再得 12，累计 19，跨过两次 8 的门槛，逐次发奖励，余 3，距下一次还差 5。切走再激活应保留余数，失效期间不累计。检查奖励角标、剩余角标、悬停和激活纸页，避免各自维护计数器。
- **跨角色候选**从 [MetamorphosisCandidateProvider](../../Cards/MetamorphosisCandidateProvider.cs) 查可用池。区分「千变万化」的候选、角色登记和返费，与「轧戏」「人体炼成」各自的排除条件。检查强依赖原角色资源的牌及可选模组缺席时的行为。公开版 v0.111.0 没有愚者。

## 双语文案与预览

- 中文名查 `sunqian-universe/localization/zhs/` 的 `.title`，英文查同级 `eng/`。同步 `cards.json`、`powers.json` 和相关关键词、选项、提示。核对变量名、颜色标记、升级高亮及单复数。能力牌直接写效果，避免重复同名能力悬停和自动展示的关键词。自定义注释标题用 `SquCommonL10n.AnnotationTitle()`。
- 固定效果之间的换行由牌面管理。独占一行的可选前缀自带末尾 `\n`，可选后缀自带开头 `\n`。角色分支「类人生物」用 `{SelfHarmText}{SummonText}`，两者间再加换行会出现空行。两种语言都查片段出现和消失两种状态。相邻关键词合并交给 [RowKeywordsCardPatch](../../Patches/RowKeywordsCardPatch.cs)，保留[剧本规则行的例外](../MECHANICS.md#关键词换行)。
- 已绑定卡牌在渲染、悬停、升级预览时保持关键词集合不变，也不发 `KeywordsChanged`。新建副本可在绑定前初始化。重复词条在最终文本层处理。验证方式见[光剑刺杀案例](verification.md#光剑刺杀的升级预览)。
