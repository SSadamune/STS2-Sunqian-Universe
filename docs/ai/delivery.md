# 分支、版本适配与工坊发布

[返回指南](README.md) · [工坊文案约定](../../AGENTS.md) · [构建依赖](../../lib/README.md) · [验收入口](verification.md)

## 先选基线，再选 Git 操作

| 用户目标 | 推荐做法 | 交付检查 |
| --- | --- | --- |
| 从 main 开始新功能 | 核对最新远端与本地差异，从指定提交建分支，记录起点 | 起点正确，已有工作区改动未混入 |
| 保留尚未合并的修改再修缺陷 | 找包含所需提交且没有其他大功能的最近基线 | 例如 0.3.12 的预览修复接在博望拆牌之后，避开新角色开发 |
| 把一项修复带到另一分支 | 检查依赖和目标分支差异，按依赖顺序 cherry-pick 相关提交，必要时适配 | 对照两边的牌池、版本号、文案和测试。源分支通过不能替代目标分支验证 |
| 将最新 main 合入功能分支 | 更新远端引用，确认合并方向，按语义保留功能分支特有内容 | 合并后再核对源端是否前进。检查角色、设置迁移、资源和兼容接口 |
| 分批提交、推送、更新 PR | 按可独立审阅的行为分组，逐个文件或片段暂存，复查暂存差异。查询同一来源与目标是否已有 PR 或草稿 | 用提交号核验远端，PR 描述覆盖整条分支相对目标的最终变化 |
| Squash 合并和清理 | 按指令核对 PR、目标分支、最新提交和合并结果。同步本地时先检查能否快进 | 清理需另核对本地、远端和工作树范围。Squash 会改变祖先关系，结合 PR 合并记录、内容差异、后续独有提交和未跟踪文件判断 |

例如「奶龙出山」在主线拆为衍生牌，移植到 `feature/new-character` 时用户明确要求保留在轮回囚徒池。分支例外影响注册、展示和测试预期。遇到冲突逐项比较，避免整文件选一侧。

```powershell
git status --short --branch
git worktree list
git diff --stat
git diff --cached
git diff --cached --check
git branch -vv
```

这些命令只检查本地状态。声称「已推送」需核对实际远端分支指向。工作树清理前确认没有未保存成果或仅存于该目录的证据，清理工作树和删除分支分开处理。

## 适配游戏版本

先填一行环境记录，再构建。历史对照取自 `22613e7` 和 `ff559ed`，以后从目标分支的 [清单](../../sunqian-universe.json)、[项目文件](../../sunqian-universe.csproj)、[安装](../../install.ps1)和[测试脚本](../../tests/run-tests.ps1)重读。

| 当时的 Git 分支 | 模组版本 | 游戏版本 | 安装与测试默认目标 |
| --- | --- | --- | --- |
| `main` | `0.3.12` | `0.115.0` | Steam 游戏目录 |
| `release/public-version` | `0.3.12-public` | `0.111.0` | 仓库内 `.builds/game-0.111.0/` |

1. 分开确认游戏目录、数据目录实际指向、`lib/` 编译引用、RitsuLib 编译包和运行时兼容层、测试运行器版本。检查启动日志中的游戏版本与加载的兼容层。需要两套环境时隔离目标，保护原有 Steam 安装。
2. 按差异分类处理。原版缺少「拉伸」「悲伤」「喜悦」时，公开版用本地实现补齐。缺失整套角色和牌池时从候选及登记路径排除。API 签名变化还要查伤害预览、联机选择和资源释放的真实行为。
3. 在目标环境单独运行常规和可用的联动组。核对联动模组最低游戏版本，明确列出不兼容而未跑的组。不同分支的参数可能不同，例如先确认联合脚本是否支持 `-YjcmOnly`。
4. 安装前确认 `GameDir`，脚本会覆盖相应 `mods/sunqian-universe/` 内的文件。DLL 被占用时保留用户游戏进程，先做其余独立检查。导出异常时核对新生成的 PCK、资源和加载日志，避免把旧包当成新结果。

## 准备发布、上传和核验

### 准备发布

- 确认上次正式发布基线、目标提交、模组版本、最低游戏版本和依赖。最后一批修改也要计入验证范围。工坊文件可能在仓库外，仓库干净不能证明备包已同步。
- 按 [AGENTS.md](../../AGENTS.md#steam-创意工坊更新日志) 同步 `changeNote`。中文定稿后逐条核对英文名称、数值、顺序和分类，省略临时方案与内部实现。用户要复制时中英文放在同一个纯文本代码块，JSON 只存正文。
- 本机历史工作区在 `../ModUploader-win-x64/sunqian-universe/`。核对 `mod_id.txt`、`workshop.json` 和 `content/`。本轮只准备上传时，报告改了哪些文件、哪些尚未同步，停在上传之前。
- 对比清单、DLL、PCK 的版本与文件哈希。检查包内没有测试运行器、玩家数据、原版程序集或 RitsuLib 副本。脚本默认输出路径示例如下，只有准备过上传副本后才比较。

```powershell
$workspace = '..\ModUploader-win-x64\sunqian-universe'
Get-Content -Raw -Encoding UTF8 "$workspace\workshop.json" | ConvertFrom-Json |
    Select-Object minBranch, maxBranch, changeNote
foreach ($source in @('.\sunqian-universe.json', '.\.builds\sunqian-universe.dll', '.\.builds\sunqian-universe.pck')) {
    $copy = Join-Path "$workspace\content" (Split-Path -Leaf $source)
    Get-FileHash -LiteralPath $source, $copy -Algorithm SHA256 -ErrorAction Stop
}
```

### 获准上传后

1. 区分 Git 分支、游戏兼容版本和 Steam 工坊分支。先核实条目、当前线上版本、目标分支范围及非目标分支的基线。`visibility` 只涉及可见性。分支字段为空或工具行为不明时，不能据此认定只会更新公开版。
2. 只更新 `public` 时，使用已确认能限定目标范围的发布方式，保留 `public-beta` 的版本和文件证据。上传前再核对最终内容、依赖、变更说明，避免顺带覆盖共享元数据。
3. 提交超时先查线上变更记录和分支查询结果，再决定是否重试。核实目标版本已生效、非目标分支内容未变。若只能确认上传工具成功，说明尚未独立核验的项目。
4. 分开报告 Git 提交、远端、PR、安装和 Steam 状态。上传工坊不代表已经合并 PR，反之亦然。
