# Flex 查分板插件开发

插件是带 `fsw-plugin.json` 清单的 npm 包或 GitHub 仓库。普通插件页面运行在隔离的 WebView2 中，只能通过 `window.fsw` 访问宿主；显式声明 `native` 的高风险插件可在用户确认后加载原生扩展并运行在宿主进程内。

## 安装与持久化

- 插件文件：`%LOCALAPPDATA%\FlexScoreboard\Plugins\<插件 id>`。
- 插件设置：`%LOCALAPPDATA%\FlexScoreboard\plugin-settings.json`。
- 这些路径不在 MSIX 安装目录中，更新宿主版本不会删除插件或设置；重新安装同一 `id` 的新版本会覆盖插件文件，但保留设置。
- 在应用「插件」页的安装框输入内容后点击「安装」，应用会按格式自动识别来源：npm 包名（支持 `@scope/name` 和 `name@version`）、GitHub 仓库地址（`owner/repo`、完整仓库地址或 `git@github.com:owner/repo.git` 等 SSH 地址），或本地目录路径（完整路径、`.\相对目录`、带反斜杠的相对路径、`file:///` 地址，或当前目录下已存在的文件夹名）。本地目录安装直接复制该目录，不联网；建议填写完整路径，例如 `D:\Plugins\my-plugin`。插件目录或压缩包内必须包含 `fsw-plugin.json`。
- 插件市场读取 GitHub `topic:fsw-plugin` 的仓库，以及 npm 带有 `fsw-plugin` 关键词的包，显示描述和 README / 仓库中的图片。
- 卸载会移除插件目录和该插件保存的设置。重新安装同一 `id` 的新版本会覆盖插件文件但保留设置。
- 原生 DLL 在插件更新或卸载时自动释放并重新加载；无需重启宿主即可使用新版本。

## 最小清单

```json
{
  "id": "fsw-plugin-hello",
  "name": "Hello 插件示例",
  "version": "1.0.0",
  "description": "插件说明",
  "author": "你的名字",
  "homepage": "https://github.com/owner/repo",
  "icon": "icon.png",
  "entry": "index.html",
  "runtime": "sandbox",
  "contributions": {
    "pages": [
      { "id": "hello", "title": "Hello 插件", "entry": "index.html" }
    ],
    "overviewCards": [
      {
        "id": "hello-overview",
        "title": "Hello 概览",
        "entry": "overview.html",
        "game": "maimai",
        "defaultSize": "medium",
        "defaultVisible": true
      }
    ],
    "settings": [
      {
        "key": "nickname",
        "title": "昵称",
        "type": "text",
        "defaultValue": "Flex 玩家"
      }
    ],
    "menus": [
      {
        "id": "open-hello",
        "label": "打开 Hello 插件",
        "action": "open-page:hello",
        "location": "player"
      }
    ],
    "ui": [
      { "id": "hello-banner", "slot": "plugins", "entry": "ui.html" }
    ]
  }
}
```

`id` 只能包含小写字母、数字、点、下划线和连字符。`entry` 和各贡献的 `entry` 必须是插件目录内的相对路径。

## 插件市场图标

在 `fsw-plugin.json` 中用 `icon` 指定相对于清单所在目录的图片，例如 `"icon": "icon.png"`；确保该图片随 GitHub 仓库或 npm 包一起发布。图标使用包内相对路径，不支持绝对路径或跨目录引用。建议使用不超过 256 KiB 的 PNG；市场也接受 JPEG、GIF、BMP 和 WebP 图片，暂不支持远程 SVG 图标。

GitHub 市场优先读取仓库中最浅层的 `fsw-plugin.json`；没有该文件时，读取 `package.json` 中的 `fsw-plugin` 或 `fswPlugin` 清单。npm 市场读取最新版本包根目录的 `fsw-plugin.json`；该文件不存在时，使用 npm 元数据中内嵌的 `fsw-plugin` 或 `fswPlugin` 清单。npm 图标文件通过 jsDelivr 读取，请确认图片包含在发布后的 npm 包中。

没有指定图标、图标无法加载、文件过大或格式不受支持时，市场使用应用内置的默认图：浅色模式显示黑色线稿，深色模式显示白色线稿。

## 扩展点

| 扩展点 | 行为 |
| --- | --- |
| `pages` | 在左侧导航增加入口；点击后用 WebView2 打开 `entry`。 |
| `overviewCards` | 在 `maimai` 或 `chunithm` 概览页加入 HTML 卡片；可在概览「自定义」里调整位置、大小和可见性。 |
| `settings` | 插件页自动生成 `text`、`toggle`、`number`、`select` 控件，值保存在宿主之外。 |
| `menus` | `location: "player"` 的项会出现在左上角玩家概览右键菜单；支持 `open-page:<pageId>` 和 `open-url:<https://...>`。 |
| `ui` | 目前支持 `slot: "plugins"`，在插件页顶部显示一条插件 HTML 横幅。 |
| `nativeScoreRules` | 经用户启用后，自定义受支持的原生成绩列表的单曲 Rating 计算和颜色；具体范围见下文。 |

## 插件 JavaScript API

宿主在每个插件页、概览卡片和 UI 插槽中注入 `window.fsw`。所有异步方法失败时会 reject 一个 `Error`，并带有 `.code`（如 `invalidArgument`、`snapshotExpired`、`accountChanged`、`notAuthenticated`、`gameUnavailable`、`navigationCancelled`、`settingRejected`、`nativeCallFailed`、`timeout`、`aborted`）。响应信封为 `{fswResponse:true,id,ok:true,result}` 或 `{fswResponse:true,id,ok:false,code,error}`。

```js
const player = await window.fsw.getPlayer();
const scores = await window.fsw.getScores(20);
const chuniScores = await window.fsw.getChuniScores(20);
const firstPage = await window.fsw.getLxnsScores("maimai", { limit: 100 });
const nextPage = firstPage.nextOffset === null ? null : await window.fsw.getLxnsScores("maimai", {
  snapshot: firstPage.snapshot, offset: firstPage.nextOffset, limit: 100
});
const bests = await window.fsw.getBests("maimai");
const trend = await window.fsw.getTrend("chunithm");
const heatmap = await window.fsw.getHeatmap("chunithm");
const settings = await window.fsw.getSettings();
await window.fsw.setSetting("nickname", "新的昵称");
await window.fsw.openPage("hello");
await window.fsw.openUrl("https://github.com/owner/repo");
await window.fsw.notify("消息");
```

所有现有方法都支持可选的末尾 `options = { timeoutMs, signal }`：`timeoutMs` 为正数时超时 reject `TimeoutError`（`code:"timeout"`），`AbortSignal` 取消时 reject `AbortError`（`code:"aborted"`）。`getLxnsScores(game, apiOptions, requestOptions)` 的请求选项是第三个参数。

- `getPlayer()` 始终可调用，不因未登录抛错。返回 `authenticated`、`game`、`gameAvailable`、`games`（当前可用游戏 id 数组）、`account`（未登录为 `null`，否则 `{id,name}`）、`player` 和 `chunithm` 摘要。`player` 包含 `name/rating/best15Total/best35Total/totalRating/scoresCount/best15Count/best35Count/apCount/fcCount`；`chunithm` 包含 `name/rating/best30Count/new20Count/scoresTotal/ajcCount/ajCount/fcTotalCount/fullChainCount`。中二 `best30Count/new20Count` 是条数；兼容字段 `best30Total/new20Total` 也保留为条数，但新代码应使用 `*Count`。舞萌 `best15Total/best35Total` 仍是 Rating 总和。不可用游戏的摘要为空/零值，不泄露示例或旧账号数据。
- `getScores(limit)` 返回舞萌成绩摘要，`getChuniScores(limit)` 返回中二 **Best 30 ∪ New 20** 去重后的摘要（最多实际 50 条，不是全部中二成绩）。两者 `limit` 省略或 `null` 为 50；必须是整数 1–300，越界或非数字 reject `invalidArgument`，不再静默夹取。要全部中二成绩请用 `getLxnsScores("chunithm", ...)`。行字段：舞萌 `songId,title,artist,type,difficulty,level,constant,achievements,dxRating,dxScore,dxStar,metricsAvailable,fc,fs,rate,coverUrl`；中二 `songId,title,artist,difficulty,difficultyIndex,level,constant,score,rating,overPower,clear,metricsAvailable,fullCombo,fullChain,rank,coverUrl`。`type/difficulty/fc/fs` 是宿主枚举名，不一定是机台显示文案。
- `getLxnsScores(game, { offset, limit, snapshot }, requestOptions?)` 返回当前已授权账号的全部成绩分页；`game` 为 `maimai` 或 `chunithm`，`offset` 省略为 0，`limit` 省略或 `null` 为 100，必须是整数 1–300。首次请求 `offset:0`；后续请求必须传入首次返回的 `snapshot`。返回 `{game,source,snapshot,offset,limit,total,nextOffset,items}`；`nextOffset` 在最后一页为 `null`。`items[i]` 有宿主整理字段，`items[i].lxns` 是lxns原始成绩对象，已递归过滤常见凭据字段。每个 WebView 为每个游戏保留独立快照（最多两个，可并存）；同游戏并发首屏会合并为一次后端读取并共享 token。账号切换、登录状态变化、对应游戏重新同步、游戏不可用或页面导航都会使该游戏快照失效；导航中在飞请求会 reject `navigationCancelled`，不会永久挂起。每个游戏最多缓存 100,000 条；超过会报 `snapshotTooLarge`。目前不透传 Best 榜单或历史记录的原始响应。
- `getBests(game)` 返回当前宿主快照中的 Best 列表：`maimai` 为 `{game,source,best15Total,best35Total,best15,best35}`（总分为 Rating 之和）；`chunithm` 为 `{game,source,best30Count,new20Count,best30,new20}`（兼容字段 `best30Total/new20Total` 为条数）。`getTrend(game)` 返回 `{date,total,standardTotal,dxTotal}`（舞萌）或 `{date,rating,bestsRating,selectionsRating,recentsRating,newBestsRating}`（中二）；`getHeatmap(game)` 返回 `{date,count}`。全部字段均为 camelCase。
- `window.fsw.callNative(hook, payload, options?)` 用于调用插件自己声明的原生扩展（见下文）；没有 native 配置时 reject `nativeCallFailed`，保留具体原因。
- `setSetting(key, value)` 只能修改清单中声明的设置项，且值必须符合声明类型：`text` 为字符串、`toggle` 为布尔、`number` 为有限数字、`select` 为选项中的字符串；失败 reject `settingRejected`。key 不区分大小写，持久化使用清单声明的大小写。`getSettings()` 返回已声明且有默认值或保存值的键值对象；无默认值且未保存的键不会出现。
- `openPage(pageId)` 只能打开当前插件清单中声明的页面，大小写不敏感；未声明 reject `pageNotFound`，无主窗口 reject `windowUnavailable`。
- `openUrl(url)` 只允许 http/https，并等待系统打开结果；无法打开时 reject `launchFailed`。
- `notify(message)` 在主窗口显示一个插件通知条（最多 500 字），成功返回 `true`；空消息、非字符串或过长 reject `invalidArgument`，无可用窗口时 reject `windowUnavailable/notificationsUnavailable`。

插件不接收 OAuth 令牌、客户端密钥或完整好友码。需要更多数据时请优先通过 `window.fsw` 暴露的摘要接口，不要把个人数据发到第三方。插件页面的来源被严格限制为 `https://plugin.local`；导航到外部站点后桥接会失效。
## 原版成绩页面的计算与样式

插件可在 `contributions.nativeScoreRules` 中声明受限规则；每条规则必须关联一个插件设置中的 `toggle`，且该开关为 `true` 时才生效。例如：

```json
{
  "settings": [
    { "key": "customRating", "title": "启用自定义计算", "type": "toggle", "defaultValue": false }
  ],
  "nativeScoreRules": [
    {
      "game": "maimai",
      "enabledSetting": "customRating",
      "ratingScale": 0,
      "constantFactor": 20,
      "scoreFactor": 0.1,
      "ratingOffset": 0,
      "minScore": 100,
      "ratingColor": "#FF8A4C",
      "ratingBackground": "#333D251B",
      "achievementColor": "#FFCB6B"
    }
  ]
}
```

默认计算式为 `原单曲 Rating × ratingScale + 定数 × constantFactor + 原分数 × scoreFactor + ratingOffset`；舞萌的原分数是达成率，中二的原分数是整数分数。也可以在规则中提供 `ratingExpression` 来替代默认计算式，例如：

```json
{
  "game": "maimai",
  "enabledSetting": "customRating",
  "ratingExpression": "score >= 100 ? round(rating * 0.8 + constant * 12) : min(rating, 300)",
  "minScore": 99,
  "maxScore": 101
}
```

表达式支持变量 `rating`、`originalRating`、`constant`、`score`、`level`，运算符 `+ - * / %`、比较运算 `> >= < <= == !=`、三元表达式 `? :`，以及 `min`、`max`、`abs`、`round`、`floor`、`ceil`、`clamp`、`if` 函数。`rating` 是当前输入（多条规则链式时是上一条规则的结果）；`originalRating` 是整条规则链开始前的原始单曲 Rating，不会随链式规则变化。表达式长度最多 512 字符；未知变量、未知函数、非法语法或非字符串的 `ratingExpression` 会使该条规则被忽略并记录诊断。它不是 JavaScript，不会访问文件、网络或宿主代码，结果也会限制在合理范围。三元表达式和 `if` 会预先求值所有分支（非短路），需要保护分母或范围时请使用 `clamp` 或避免在未选分支产生无效运算。

`minScore` 和 `maxScore` 可限制参与计算的分数区间。`ratingColor`、`ratingBackground` 和 `achievementColor` 分别控制 Rating 文字色、Rating 背景色和达成率或分数的文字色，接受 `#RRGGBB` 或 `#AARRGGBB`；分数区间只限制计算，不限制颜色。多个启用的规则按插件 ID 和清单顺序依次计算，样式则按每个属性最后一次声明的值生效；停用开关或卸载插件后会恢复原数据。

目前规则作用于舞萌「全部成绩」、概览、Selection、Best 15、Best 35、AP、FC、搜索，以及中二「全部成绩」、概览、Selection、New 20、Best 30、AJ、FC 的单曲 Rating 显示和列表排序；「全部成绩」的最高值也使用插件计算。页面会标记“插件计算”。榜单只对既有条目重新排序，不重新选取榜单曲目；总 Rating、榜单总分和平均值仍是原始值。规则不修改lxns数据，也不覆盖曲目详情页；规则只支持上述受限表达式和颜色选项，任意 JavaScript/原生代码请使用高风险 `native` 扩展。规则参数有范围限制，完整行为以宿主实现为准。

插件不能新增或替换 Windows 小组件。启用 `nativeScoreRules` 后，列表型内置小组件（Best 15、Best 35、全部成绩、AP、FC、Selection、Search 等对应卡片）会收到同一套投影后的单曲 Rating、顺序和三色样式；三色在 Adaptive Card 中会映射为最接近的语义前景色或容器背景色。舞萌列表不再在投影前截断，中二 Best 30 / New 20 标题平均值仍使用官方原始列表。**概览小组件只显示官方总 Rating 与计数，不包含单曲计算值**；舞萌全部成绩小组件是 Best 15 + Best 35 的分页列表，中二为 Best 30 + New 20 + Selection，不等于全量成绩页。官方总 Rating、榜单总分、榜单成员和上游数据不变。小组件仍由宿主的 Adaptive Card 提供程序渲染，不执行插件 JavaScript。

## 发布到插件市场

1. 把插件放在仓库根目录，或 npm 包根目录，包含 `fsw-plugin.json`。
2. npm 包也可以把同样的清单放在 `package.json` 的 `fsw-plugin` 字段，并在 `package.json` 的 `keywords` 中加入 `fsw-plugin`。
3. GitHub 仓库添加 topic：`fsw-plugin`。
4. 在 GitHub 仓库的 README 中加入截图；市场会读取 README 的 Markdown / HTML 图片，并在没有 README 图片时查找仓库中的 png/jpg/gif/webp 图片。

`examples/fsw-plugin-hello` 已带 `package.json` 和可被市场识别的 `icon.png`。发布前可先打包检查内容：

```powershell
cd examples/fsw-plugin-hello
npm pack --dry-run
npm publish --access public
```

依赖和入口文件都要包含在 npm tarball 中；GitHub 安装读取默认分支，npm 安装默认读取 `latest`，只支持精确版本号（如 `name@1.2.3`），不支持 semver 范围。市场刷新时会重新读取 README 图片、清单风险标签和图标；GitHub API 未认证有频率限制，失败项可能暂时没有图标或风险标签，重要插件建议重新打开插件页确认后再安装。安装/升级的本地调试可以先在应用「插件」页用 npm/GitHub 入口重装或卸载后重新安装同一个插件。

## 许可证与再分发

独立第三方插件可使用自己的许可证（MIT、Apache-2.0 或商业许可等），无需采用 MPL-2.0，也无需公开源码。复制或修改本项目的源文件时，这些文件仍按 MPL-2.0；原生插件同进程加载不改变这一点。Hello 示例插件为 MIT，可直接用作插件起点。详见 [README 的许可证部分](../README.md#许可证)。

## 高风险原生扩展

插件可以显式声明高风险运行时，风险由安装者自行判断。市场卡片会显示风险标签（`native`/`runtime:"native"` 为“高风险 · 原生代码”，`scripts`/`runtime:"script"` 为“需确认 · 扩展脚本”），关键字段不区分大小写。安装流程会先下载并校验真实清单，再带着该清单的风险标签弹出确认提示；取消不会替换现有插件。

```json
{
  "runtime": "native",
  "native": {
    "assembly": "MyPlugin.dll",
    "type": "MyPlugin.Entry",
    "method": "Invoke"
  },
  "scripts": []
}
```

托管程序集必须位于插件目录内，并提供一个同步或可等待的 public static 方法；签名必须是 `(string hook, string payload)` 或 `(string payload)`，不能用泛型、`params` 或其他参数类型。返回值可以是字符串（若是 JSON 字符串会解析为对象）、其他可序列化对象或 `Task<T>`。安装校验只检查路径和配置，类型/方法是否存在要等首次 `callNative` 才会加载确认。插件页面通过：

```js
const result = await window.fsw.callNative("score.detail", { value: 42 });
```

非托管库使用 `library`、`export` 配置，导出函数必须按 `cdecl` 导出未修饰名，接收一个 UTF-8 JSON 字符串指针并返回 UTF-8 字符串指针；`hook` **不会**传给非托管导出，只能传在 `payload` 里。返回值 `nullptr` 映射为 `null`，非 JSON 文本原样作为字符串返回；返回内存在运行时读取完成前必须保持有效，且运行时不会释放它。`scripts` 文件会被校验，暂时不会自动执行，插件页面里的 JavaScript 仍运行在 WebView2 沙箱中；只有显式调用 `callNative` 才会进入原生代码。托管和原生库按插件根目录管理缓存，更新或卸载时会释放旧版本并重新加载，无需重启宿主；请只在插件目录内放置程序集/库文件。

**高风险提示：** 原生扩展运行在宿主进程内，可访问当前用户能访问的文件、网络、进程内存和本地数据，也可能导致宿主崩溃。请只安装你信任的插件；宿主不会对原生代码提供沙箱。

本仓库的 [Hello 示例插件](../examples/fsw-plugin-hello/fsw-plugin.json) 可直接作为起点。
