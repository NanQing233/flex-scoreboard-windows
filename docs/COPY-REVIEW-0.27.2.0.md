# 文本审阅清单（2026-12-30）

这份清单把这次插件安装入口改动新增或改写的文字列在一起，方便直接指出哪些表述要改。

## 一、本次改动（0.27.2.0）新增或修改的界面文案

### 插件页 · 安装卡片

- **说明行（改为）**
  `输入插件的包名、GitHub 仓库地址或本地目录路径。插件包必须包含 fsw-plugin.json。`
  （原：`支持 npm 包名（包括 @scope/name）和 GitHub 仓库（owner/repo 或完整仓库地址）。插件包必须包含 fsw-plugin.json。`）
- **输入框示例（改为）**
  `例如 fsw-plugin-example、owner/repo 或 C:\Plugins\my-plugin`
  （原：`例如 fsw-plugin-example 或 owner/fsw-plugin-example`）
- **输入框无障碍名称（改为）**
  `插件包名、GitHub 仓库地址或本地目录路径`
  （原：`插件包名或 GitHub 仓库`）
- **安装按钮（新增 · 合并后）**
  `安装`
  （原有两个按钮：`从 npm 安装`、`从 GitHub 安装`）

### 插件页 · 已安装卡片

- **空列表提示（改为）**
  `还没有安装插件。可以从 npm、GitHub 或本地目录安装，也可以打开下方插件市场看看。`
  （原：`还没有安装插件。可以从 npm 或 GitHub 安装，也可以打开下方插件市场看看。`）

### 安装确认框

- **来源标签（新增）**
  `本地目录`
  （与原有的 `npm`、`GitHub` 并列使用）
- **确认正文（改为）**
  `将从「{source}」安装「{displayName}」。` 后接原有提示：
  `插件由第三方提供，安装后会运行本机代码并可能访问网络；请只安装你信任的插件。`
  （原为 `将从 {source} 安装「{displayName}」。`，现给来源加了书名号式引号，本地目录读作「将从「本地目录」安装「xxx」。」）

### 输入提示与错误提示（代码内文案）

- **空输入时**
  `请输入插件的包名、GitHub 仓库地址或本地目录路径。`
- **无法识别输入时**
  `无法识别输入。请输入插件的包名、GitHub 仓库地址或本地目录路径。`
- **file:// 本地地址格式错误时**
  `本地目录路径格式不正确。`
- **原有、本次未改的报错**（本地目录路径会用到）
  `插件目录不存在。`、`目录中缺少 fsw-plugin.json。`、`GitHub 仓库格式应为 owner/repo，例如 NanQing233/flex-plugin-example。`

### 本次同步更新的文档文字

- **README.md**
  - `插件页支持从 npm 包名、GitHub 仓库或本地目录安装扩展，也可以浏览 GitHub 与 npm 上带有 fsw-plugin topic 的插件市场。`（原：`插件页支持从 npm 包名或 GitHub 仓库安装扩展…`）
  - `插件市场和 npm / GitHub 在线安装使用设置中的「插件下载」代理；本地目录安装直接读取本机文件夹，不联网。`（原：`插件市场和 npm / GitHub 安装使用设置中的「插件下载」代理；`）
- **docs/PLUGINS.md**
  - `在应用「插件」页的安装框输入内容后点击「安装」，应用会按格式自动识别来源：npm 包名（支持 @scope/name 和 name@version）、GitHub 仓库地址（owner/repo、完整仓库地址或 git@github.com:owner/repo.git 等 SSH 地址），或本地目录路径（完整路径、.\相对目录、带反斜杠的相对路径、file:/// 地址，或当前目录下已存在的文件夹名）。本地目录安装直接复制该目录，不联网；建议填写完整路径，例如 D:\Plugins\my-plugin。插件目录或压缩包内必须包含 fsw-plugin.json。`
- **docs/CHANGELOG.md** 新增节 `## 0.27.2.0 插件安装入口合并`：
  - `插件安装：原来的「从 npm 安装」「从 GitHub 安装」两个按钮合并为一个「安装」按钮；输入框提示改为输入插件的包名、GitHub 仓库地址或本地目录路径。`
  - `本地目录安装：按输入格式自动识别 npm 包名、GitHub 仓库地址或本地目录路径；本地目录直接读取本机文件夹，不经过网络。`
  - `验证：核心测试（含 43 项输入识别用例）全部通过；Debug/Release 构建 0 警告 0 错误；打包安装 0.27.2.0 后实测插件页。`
- **设置页版本显示**
  - `v0.27.2.0`（原：`v0.27.0.0`）

## 二、上一轮 0.27.0.0 新写入的说明文字（供一并审阅）

> 如果你说的「刚才新增加的所有文本内容」是指上一轮 0.27.0.0 审计修复，下面按文件列出当时补丁里新增/重写的段落；正文与文件里一字不差地保留。代码错误提示另见末尾小项。

### README.md

- 插件是包含 `fsw-plugin.json` 清单的 npm 包或 GitHub 仓库。普通插件页面运行在隔离的 WebView2 中；显式声明 `native` 的高风险插件可在用户确认后加载原生扩展。插件文件和设置保存在 `%LOCALAPPDATA%\FlexScoreboard`，更新宿主版本不会删除插件或设置。
- 插件页面可通过 `window.fsw` 调用宿主数据：`getPlayer()`、`getScores()`、`getChuniScores()`、`getLxnsScores()`、`getBests()`、`getTrend()`、`getHeatmap()`、`getSettings()`、`setSetting()`、`openPage()`、`openUrl()`、`notify()`，以及高风险扩展的 `callNative()`。接口失败会返回带 `code` 和具体说明的错误。
- 完整的清单格式、扩展点、`window.fsw` API 与返回字段见 [插件开发文档](docs/PLUGINS.md)，起点见 [Hello 示例插件](examples/fsw-plugin-hello/fsw-plugin.json)。

### docs/PLUGINS.md

- 插件是带 `fsw-plugin.json` 清单的 npm 包或 GitHub 仓库。普通插件页面运行在隔离的 WebView2 中，只能通过 `window.fsw` 访问宿主；显式声明 `native` 的高风险插件可在用户确认后加载原生扩展并运行在宿主进程内。
- 卸载会移除插件目录和该插件保存的设置。重新安装同一 `id` 的新版本会覆盖插件文件但保留设置。
- 原生 DLL 在插件更新或卸载时自动释放并重新加载；无需重启宿主即可使用新版本。
- 表达式支持变量 `rating`、`originalRating`、`constant`、`score`、`level`，运算符 `+ - * / %`、比较运算 `> >= < <= == !=`、三元表达式 `? :`，以及 `min`、`max`、`abs`、`round`、`floor`、`ceil`、`clamp`、`if` 函数。`rating` 是当前输入（多条规则链式时是上一条规则的结果）；`originalRating` 是整条规则链开始前的原始单曲 Rating，不会随链式规则变化。表达式长度最多 512 字符；未知变量、未知函数、非法语法或非字符串的 `ratingExpression` 会使该条规则被忽略并记录诊断。它不是 JavaScript，不会访问文件、网络或宿主代码，结果也会限制在合理范围。三元表达式和 `if` 会预先求值所有分支（非短路），需要保护分母或范围时请使用 `clamp` 或避免在未选分支产生无效运算。
- 目前规则作用于舞萌「全部成绩」、概览、Selection、Best 15、Best 35、AP、FC、搜索，以及中二「全部成绩」、概览、Selection、New 20、Best 30、AJ、FC 的单曲 Rating 显示和列表排序；「全部成绩」的最高值也使用插件计算。页面会标记“插件计算”。榜单只对既有条目重新排序，不重新选取榜单曲目；总 Rating、榜单总分和平均值仍是原始值。规则不修改lxns数据，也不覆盖曲目详情页；规则只支持上述受限表达式和颜色选项，任意 JavaScript/原生代码请使用高风险 `native` 扩展。规则参数有范围限制，完整行为以宿主实现为准。
- 插件不能新增或替换 Windows 小组件。启用 `nativeScoreRules` 后，列表型内置小组件（Best 15、Best 35、全部成绩、AP、FC、Selection、Search 等对应卡片）会收到同一套投影后的单曲 Rating、顺序和三色样式；三色在 Adaptive Card 中会映射为最接近的语义前景色或容器背景色。舞萌列表不再在投影前截断，中二 Best 30 / New 20 标题平均值仍使用官方原始列表。**概览小组件只显示官方总 Rating 与计数，不包含单曲计算值**；舞萌全部成绩小组件是 Best 15 + Best 35 的分页列表，中二为 Best 30 + New 20 + Selection，不等于全量成绩页。官方总 Rating、榜单总分、榜单成员和上游数据不变。小组件仍由宿主的 Adaptive Card 提供程序渲染，不执行插件 JavaScript。
- 插件可以显式声明高风险运行时，风险由安装者自行判断。市场卡片会显示风险标签（`native`/`runtime:"native"` 为“高风险 · 原生代码”，`scripts`/`runtime:"script"` 为“需确认 · 扩展脚本”），关键字段不区分大小写。安装流程会先下载并校验真实清单，再带着该清单的风险标签弹出确认提示；取消不会替换现有插件。
- 托管程序集必须位于插件目录内，并提供一个同步或可等待的 public static 方法；签名必须是 `(string hook, string payload)` 或 `(string payload)`，不能用泛型、`params` 或其他参数类型。返回值可以是字符串（若是 JSON 字符串会解析为对象）、其他可序列化对象或 `Task<T>`。安装校验只检查路径和配置，类型/方法是否存在要等首次 `callNative` 才会加载确认。
- 非托管库使用 `library`、`export` 配置，导出函数必须按 `cdecl` 导出未修饰名，接收一个 UTF-8 JSON 字符串指针并返回 UTF-8 字符串指针；`hook` **不会**传给非托管导出，只能传在 `payload` 里。返回值 `nullptr` 映射为 `null`，非 JSON 文本原样作为字符串返回；返回内存在运行时读取完成前必须保持有效，且运行时不会释放它。`scripts` 文件会被校验，暂时不会自动执行，插件页面里的 JavaScript 仍运行在 WebView2 沙箱中；只有显式调用 `callNative` 才会进入原生代码。托管和原生库按插件根目录管理缓存，更新或卸载时会释放旧版本并重新加载，无需重启宿主；请只在插件目录内放置程序集/库文件。
- `examples/fsw-plugin-hello` 已带 `package.json` 和可被市场识别的 `icon.png`。发布前可先打包检查内容：

  ```powershell
  cd examples/fsw-plugin-hello
  npm pack --dry-run
  npm publish --access public
  ```

- 依赖和入口文件都要包含在 npm tarball 中；GitHub 安装读取默认分支，npm 安装默认读取 `latest`，只支持精确版本号（如 `name@1.2.3`），不支持 semver 范围。市场刷新时会重新读取 README 图片、清单风险标签和图标；GitHub API 未认证有频率限制，失败项可能暂时没有图标或风险标签，重要插件建议重新打开插件页确认后再安装。安装/升级的本地调试可以先在应用「插件」页用 npm/GitHub 入口重装或卸载后重新安装同一个插件。

### docs/CHANGELOG.md

- 新增节 `## 0.27.0.0 插件接口审计修复`：
  - `风险提示：市场风险标签忽略字段大小写；安装确认改为下载并校验真实清单后弹出，取消不会替换旧插件；风险标签与图标读取仍共用市场预加载。`
  - `native DLL：按插件根目录/文件哈希管理托管与非托管扩展，更新后释放旧版本并加载新版本，卸载不再留下被锁 DLL 的残缺目录；托管入口按精确签名选择并支持等待 Task<T>，非托管保持 cdecl UTF-8 ABI。`
  - `数据接口：未绑定游戏不再泄漏示例数据；所有数据接口统一鉴权/游戏可用性；getLxnsScores 按游戏独立快照、同游戏并发首屏复用 token、中二刷新独立失效；错误带 code 与具体原因；导航中在飞请求返回 navigationCancelled；桥接支持 timeoutMs/AbortSignal；getTrend/getHeatmap 统一 camelCase；中二新增 best30Count/new20Count；limit 统一严格整数 1–300；openUrl/openPage/notify/setSetting 不再空成功或吞错。`
  - `设置：setSetting 按清单类型校验，持久化使用声明大小写，读取时兼容旧的大小写键。`
  - `原生规则：舞萌小组件不再投影前截断，按未取整 double 排序后分页；中二平均 Rating 使用官方原始值；全部成绩页传递真实等级；三色样式透传到小组件（Adaptive Card 语义色映射）；originalRating 保持规则链开始前的值；非字符串 ratingExpression 忽略整条规则；TryCompile 不再用虚拟数值误拒表达式。`
  - `文档与示例：同步接口契约、错误码、分页/并发、风险提示和 native ABI；Hello 示例补充 package.json 和 PNG 图标。`
  - `验证：核心 125 项通过；后端 463 项通过；Debug/Release 构建 0 警告 0 错误；native 生命周期复测（托管/非托管 v1→v2、卸载）全部通过。`

### docs/PLUGIN_API_AUDIT.md

- `> 本文记录 0.26.0.0 的修复前审计结果；0.27.0.0 已修复其中高风险项，详见 CHANGELOG.md。`

### 上一轮代码里新增的用户可见提示（供核对措辞）

- 风险标签：`高风险 · 原生代码`、`需确认 · 扩展脚本`
- 安装/取消：`已取消安装。`、`用户取消安装。`
- 原生/清单校验：`native 只能声明 assembly 或 library 之一。`
- 设置校验：`text 设置必须是字符串。`、`toggle 设置必须是布尔值。`、`number 设置必须是有限数字。`、`select 设置必须是字符串。`、`select 设置值不在允许的选项中。`、`不支持的设置类型。`
- 安装/保存失败：`npm 版本不能为空。`、`插件包解压后超过大小限制。`、`保存插件设置失败：`
