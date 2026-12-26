# Repository instructions

## Player-facing text

- Keep card, power, and keyword descriptions concise and focused on gameplay.
- Omit implementation details that do not affect player decisions or understanding. Keep technical explanations in developer documentation.
- Preserve user-provided wording and formatting exactly when specified; do not add unsolicited caveats or explanations.
- Card changes implicitly last for the current combat. Omit that duration from player-facing text; explicitly label exceptions such as permanent or this-turn changes.

## Card description line breaks

- Put line breaks between fixed effects in the card description.
- When an optional clause occupies its own line, include the separator in that clause so it disappears with the text. Prefixes such as `{SelfHarmText}` end with `\n`. Suffixes such as `{ChargeText}` and `{SlightRevisionText}` begin with `\n`.
- Never repeat a separator supplied by a clause. For example, write `{SelfHarmText}{SummonText}` in both languages. Leave adjacent keyword merging to `RowKeywordsCardPatch`.
- Check Chinese and English descriptions with each optional clause shown and hidden for leading, trailing, or doubled line breaks.

## Unreleased renames

- Renames introduced on this branch have not shipped. Rename code and localization identifiers directly; do not add old-save compatibility aliases or migration patches for these renames.

## Delegating to DeepSeek Harness or Cursor

These rules apply when the user requests delegation to DeepSeek Harness / DSH or Cursor / Grok, or explicitly selects dsh-baton or worker-router. They do not automatically delegate ordinary tasks.

- For DSH, use the separate dsh-baton MCP directly. For Cursor, use worker-router with worker="cursor-grok". In both cases, use this repository as the working directory. If the selected executor is unavailable, report the blocker; do not silently switch executors or implement the task in Codex. Do not run both executors concurrently against this repository.
- Codex defines the specification, permitted scope, and acceptance criteria, then performs the final review. Include these requirements and the following testing responsibilities in the delegated task.
- Delegate implementation, automated test authoring, test execution, failure analysis, and fixes to the selected executor (DSH or Cursor). Explicitly instruct that executor to run the relevant tests and provide results, rather than leaving test execution to Codex. Use the repository's actual build/test workflow; do not assume an npm-based project. Do not skip tests, weaken assertions, or relax acceptance criteria to obtain a passing result.
- Where supported, supply the agreed acceptance commands through the selected MCP's `checks` (dsh-baton or worker-router) so they run independently on the execution side. Do not add redundant repeated test runs without a concrete verification reason.
- Require evidence: exact commands, working directory, exit codes, test counts when available, failure summaries, and paths to full logs. Clearly distinguish passed, failed, blocked, and not-run checks. Request a requirement-by-requirement completion report with file references.
- To conserve Codex usage, review the returned evidence, change summary, and requirement report first. Do not routinely rerun the same tests in Codex or read complete logs. Prefer asking the selected executor to supply missing evidence or run targeted follow-up checks. Inspect relevant code or independently verify specific concerns when evidence is inconsistent, incomplete, or the change warrants it.
- Use the selected MCP's long-wait mechanism instead of frequent status checks or progress summaries, unless the user requests progress reports. Send corrections back to the same Harness or Cursor conversation when appropriate.
- An execution-completed status or the worker's own success claim is not acceptance. Report the final outcome, test evidence, and remaining limitations honestly; ask the user about unresolved decisions rather than answering on their behalf without authorization.

## Git commits

- Write commit subjects and bodies in concise English and follow the existing commit style.
- Every commit created or amended by Codex, including merge commits, must include this trailer after a blank line:

  Co-authored-by: Codex <codex@openai.com>

- Preserve existing authors and co-author trailers. Do not add the Codex trailer more than once.
- After committing, inspect the final commit message with `git log -1 --format=%B` and verify the trailer is present before reporting completion.

## This branch's new cards

- On `feature/new-character`, new cards belong to the Reincarnation Prisoner (`轮回囚徒`), implemented as `LiubeiCharacter` / `LiubeiCardPool`, unless a card explicitly specifies another pool.
- Do not draw new card illustrations on this branch. Use the existing `res://images/cards/PrisonerPlaceholder.png` placeholder unless explicitly told otherwise.

## Card timing wording

- "When played" effects resolve before the card's effects; "after played" effects resolve after the card's effects.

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
