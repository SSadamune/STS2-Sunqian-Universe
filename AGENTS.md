# 孙乾宇宙项目约定

## AI 开发指南

[按任务查阅开发指南](docs/ai/README.md)，涵盖卡牌与剧本、画面与音效、排障与测试、分支与发布。历史案例中的版本、分支和授权仅适用于当时的任务。

## Steam 创意工坊更新日志

每次更新模组版本时，同步更新工坊工作区 `sunqian-universe/workshop.json` 中的 `changeNote`。以上一版正式发布的内容为基准，概括玩家能感知到的最终变化。

- 先写完整中文，再写完整英文。两种语言的条目、顺序和数值一一对应，名称和关键词沿用游戏内本地化。英文「体验优化」固定写作 `【Quality of Life】`。
- 按下方模板排列分类。标题独占一行，标题后和分类之间各空一行，正文使用 `- ` 列表。没有改动的分类在中英文中同时省略。
- 卡牌修改先写牌名。重做标明「重做」或「Reworked」，直接写新效果。数值调整用「旧值→新值」，例如「格挡值4→6」「伤害加成3(+1)→3(+2)」。用 `3(4)` 表示升级前后数值，用 `3(+2)` 表示基础值和每级增量。新增或移除的词条、机制直接点明，相同改动可合并列出多张牌。
- 界面修改写玩家能看到或操作的变化。体验优化包括性能优化、便利性改进和问题修复，说明受影响的场景及改善结果。
- 省略内部实现、测试与发布流程、临时改动及无须告知玩家的设置细节。例如只写新增的卡面和切换入口，省略更新时的默认选择和偏好保存逻辑。
- 在聊天中提供可复制文案时，将中英文放进同一个纯文本代码块。写入 `changeNote` 时只保留正文，不含代码围栏。

格式示例（每次按实际改动替换）：

```text
【卡牌修改】

- 「杂兵」新增“素材复用”词条，打击牌伤害加成3(+1)→3(+2)。

【界面修改】

- 「文关羽」「武关羽」的状态图标、悬停提示及剧本集纸页显示剩余进度。

【体验优化】

- 修复联机选牌后能力牌残留在结算区的问题。


【Card Changes】

- Grunt: Added the Material Reuse keyword. Bonus damage for Strike cards 3(+1) → 3(+2).

【UI Changes】

- Civil and Martial Guan Yu now display remaining progress on their status icons, in tooltips, and on their Script Collection pages.

【Quality of Life】

- Fixed Power cards remaining in the play area after card selection in multiplayer.
```
