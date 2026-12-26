# 排障、性能与回归测试

[返回指南](README.md) · [测试环境与覆盖](../../tests/README.md) · [联合模组测试](../../tests/JOINT_MOD_TESTS.md)

## 从玩家反馈到可复现问题

| 步骤 | 怎么做 | 判断依据 |
| --- | --- | --- |
| 核实现场 | 对照日志时间、启动段和末尾动作。核对游戏、模组、RitsuLib、实际加载列表、存档槽、单人或联机 | 最新的 `godot.log` 可能只记录重启。管理器显示禁用也要查运行日志 |
| 缩小范围 | 分开记录白屏、进程未响应、进程退出、卡牌视觉残留、战斗状态分歧。对齐多次日志、截图和玩家手势 | 最后一行只说明执行到了哪里。同一存档重复在相同操作后出错，才提高该路径的优先级 |
| 重建条件 | 用副本保留原始存档、随机状态、奖励条件和回放。按玩家版本建立基线，固定同一组输入 | 仅凭种子推算的奖励要用实际生成结果核实。避免覆盖玩家存档或现有开发安装 |
| 逐项对照 | 原版与修复版使用相同操作。再切换一个可疑模组或回调，记录调用栈、事件次数、牌区与伤害历史 | 能复现时写清最小组合。没有复现时列出已排除项、未验证项和最有用的下一份证据 |
| 固化回归 | 针对根因写最小失败条件，保留正常路径及一个反例。公共约束尽量枚举注册模型 | 同时证明不再出错和原效果仍在。用例有必要依赖外部模组时才放入联合组 |

反馈给玩家时保留复现操作、受影响版本、可行处理和验证范围。日志中账号目录、存档和个人标识不要写进公开报告。

## 三个可复用的案例

### 光剑刺杀的升级预览

**症状**　战后选牌悬停时未响应。旧版本生成三级预览时为了隐藏重复「保留」调用 `RemoveKeyword`。即使集合没有变化也可能发出 `KeywordsChanged`，其他模组监听后要求重绘，同帧再次生成描述。

**定位**　对照旧版配合监听器、拦截重绘请求、修复版配合同一监听器。统计描述生成、关键词通知和重绘次数。升级可能被其他模组阻止是另一处风险，单独测试，不把它写成这次循环的根因。

**修复与回归**　[光剑刺杀](../../Cards/LaserSwordAssassination.cs)在副本上有界升级，每步检查等级确实前进。[显示补丁](../../Patches/RowKeywordsCardPatch.cs)只过滤重复文本。[专例](../../tests/SunqianUniverse.Tests/Cards/LaserSwordAssassinationTests.cs)验证绿色「保留」和剩余等级。主线 0.3.12 的[全卡回归](https://github.com/SSadamune/STS2-Sunqian-Universe/blob/22613e7795ed28f427bb36bed1a347eb8780cbf0/tests/SunqianUniverse.Tests/Cards/CardKeywordRenderingTests.cs)同时检查关键词快照和事件次数，覆盖奖励、牌组、手牌和悬停副本，新注册牌自动纳入，无需安装冲突模组。

### 灼烧致死后仍要传伤

[灼烧](../../Powers/BurningPower.cs)在伤害前保存战斗上下文和铁索能力。死亡清理可能让 `Owner.CombatState` 变空。[铁索连环](../../Powers/IronChainPower.cs)用保存的上下文找到存活目标，按实际伤害和层数逐次传伤。只加空值返回会吞掉应有的传伤。

[回归用例](../../tests/SunqianUniverse.Tests/Powers/BurningPowerTests.cs)给第一个敌人 3 生命、10 灼烧、2 铁索。断言它死亡，另一个敌人共掉 6 生命，伤害历史为 `[3, 3]`。只检查总量会漏掉合并成一击的错误。

### 联机选牌后卡牌残留

先对照战斗模型的牌区和界面节点。队友打出「种地将军」进入选牌时，能力牌飞行动画可能已把 `NCard` 归还对象池。恢复时该节点可能代表另一张手牌。[联机显示补丁](../../Patches/MultiplayerCardChoiceVisualPatch.cs)只借用仍在结算区的非能力牌，其他情况走独立预览。

重放时同时核对出牌顺序、状态分歧、暂停前后节点对应的卡牌，以及结算区是否清空。恢复了一条回放，只能说明该路径的表现。未复现的另一张截图、真实双端延迟和不同模组组合单列。

## 性能对照怎么做

1. 固定玩家版本、回放事件区间、出牌数、前后台、分辨率、帧率上限和速度。冷启动、第一次触发、预热后分别测。受后台限帧或回放加速影响的样本单列。
2. 先计数再改。检查每帧或每次可打出查询是否扫描全部卡牌、重复算意图和费用、查无关节点、同步加载贴图或反复扫描程序集。不要仅凭玩家猜测锁定打出率或特效。
3. 小步替换后重跑同一段，记录 P95 帧耗时、最长帧、超过 100 ms 的帧数和对应动作。资源预热还要测总耗时、最长单帧、内存和显存、退出后释放及重进后的重建。画质保持不变时附同场景对照。
4. 框架补丁限制到已确认的版本和签名，保留安全回退。例见 [RitsuHookQueryPatch](../../Patches/RitsuHookQueryPatch.cs)。再次适配时检查上游是否已经修复。

## 怎么选测试

在仓库根目录执行。先读当前分支脚本的 `GameDir` 和依赖。脚本通常会构建、安装并同步测试文件，多个工作树同用一个游戏目录时串行运行。只有确认安装包与待测代码及资源一致时才用 `-SkipModInstall`。

```powershell
.\tests\run-tests.ps1 -ListOnly
.\tests\run-tests.ps1 -Filter LaserSwordAssassinationTests
# 仅在 -ListOnly 列出该类时运行。新角色分支最初只移植了光剑刺杀专例。
.\tests\run-tests.ps1 -Filter CardKeywordRenderingTests
```

把 `-Filter` 后的值换成下表中**一个**相关类名。先看用例断言，缺少新行为时补测试，过滤命中零项要检查筛选条件。

| 变更 | 起步用例 | 扩大范围的理由 |
| --- | --- | --- |
| 牌池、拆牌、描述 | `SunqianCardPoolTests`、`BowangParadoxTests`、`MilkDragonEmergesTests`、`TextSynchronizationTests` | 改公共渲染时加全卡关键词检查 |
| 剧本与进度 | `GuanDiFormTests`、`ScriptUpgradeLifecycleTests`、`MaterialReuseTests` | 改共享选择或结算顺序时加 `ScriptSystemTests`、`AllScriptCardsTests` |
| 灼烧、候选与多人 | `BurningPowerTests`、`MetamorphosisTests`、`MultiplayerAsyncRegressionTests` | 影响跨模组预览、联机显示时补联合验证或回放 |
| 牌框、特效、声音 | `CardFrameTests`、`StagePresentationTests`、`ExecutionCommanderScriptTests` | 着色器、实际可读性、音量与时序另做[实机检查](presentation.md) |

公共机制改动稳定后、发布前或用户要求全量时，运行常规全套。按环境和受影响的联动分别选下列入口。联合组不能用常规通过数代替。

```powershell
.\tests\run-tests.ps1
.\tests\run-tests.ps1 -DefenseAwareDebuffPreviewTests -Filter DefenseAwareDebuffPreview
# 仅一将成名，适用于支持 -YjcmOnly 的公开版脚本
.\tests\run-joint-mod-tests.ps1 -YjcmOnly
# 完整联合测试，包含一将成名和新三国
.\tests\run-joint-mod-tests.ps1
```

两个联合测试入口按需选用。可选模组还要检查未加载时的降级。报告各组通过、失败、跳过和未运行原因。全量失败后只重跑定向组，就分别写两次结果。纯文档维护通常检查链接、引用、命令和差异即可。
