# 插件接口审计（2026-12-30，0.26.0.0）

> 本文记录 0.26.0.0 的修复前审计结果；0.27.0.0 已修复其中高风险项，详见 `CHANGELOG.md`。

本次由 5 个独立子代理按 `docs/PLUGINS.md` 审计并做隔离测试：JS/WebView 接口、原生计算规则与小组件投影、市场/安装/风险流程、native DLL 桥接、第三方开发者上手体验。未修改生产源码，未联网、未读取真实凭据，未用 CUA 操作真实窗口。

## 结论

核心链路可以工作：表达式计算、主页面的榜单计算、常见 npm/GitHub 解析、回滚、风险标签、托管/非托管 native 调用均通过隔离测试。但当前接口还不足以视为稳定的第三方契约，主要问题集中在：

1. **高风险提示可被绕过**，手动安装不能读取实际下载清单上的风险。
2. **数据接口生命周期和返回契约不一致**：并发快照、中二重同步、PascalCase/camelCase 混用、同名字段含义不同。
3. **native 热更新和卸载不可靠**：更新后继续执行旧 DLL；已加载 DLL 卸载会部分删除后失败。
4. **原生规则在小组件/部分页面不一致**：截断、平均分污染、漏传 level、颜色未透传。
5. **开发者文档与示例不足以完成真实第三方发布和调试**。

## 高优先级

### 数据与 JS 接口

- **未绑定舞萌时可能暴露示例数据给插件。** 启动 `Store` 为示例数据；首次加载未绑定舞萌（404）时 `accountChangeOwner=false`，Store 未被清空，且 `MaimaiAvailable=false`。`getPlayer/getScores/getBests/getTrend/getHeatmap` 不检查游戏可用性，插件会拿到 `authenticated:true` 的示例/上一账号数据。
  - 证据：`App.xaml.cs:44,194-205,228-236`、`PluginWebHost.cs:147-158,213-248,303-350`。JS harness 已复现 `MaimaiAvailable=false` 仍返回 5 条成绩、15 条 bests。
- **`getLxnsScores` 每 WebView 只有单槽。** 同页面并发两次首屏会互相覆盖 token（2 个成功，只有最后 1 个可翻页）；随后请求另一游戏会驱逐当前游戏 token。文档只写“最多一个快照”，未提示请求另一游戏会立即作废。
  - 证据：`PluginWebHost.cs:24,57-70`，JS harness 已复现。
- **仅中二刷新不会使中二快照 token 失效。** 失效判断只看 `App.Store.SnapshotVersion`，中二 State 替换不影响它，与文档“重新同步后快照失效”矛盾。
  - 证据：`PluginWebHost.cs:32-33`，JS harness 已复现。
- **`notify()` 是空实现。** 永远返回 true，不显示通知；文档和 Hello 示例暗示它会通知。
  - 证据：`PluginWebHost.cs:186-187`。
- **字段契约混乱。**
  - `getTrend/getHeatmap` 返回 PascalCase（`Date/Count/Total...`），其余接口是 camelCase。
  - 中二 `best30Total/new20Total` 是条数，舞萌 `best15Total/best35Total` 是 Rating 总和；文档统一称为“总分”。
  - `getChuniScores` 实际只是 Best30∪New20（≤50），不是 300 条全成绩；`getScores` 默认 50、夹 1–300、错类型抛错，桥接 `limit || 50` 又让 0 变成 50。
  - `fc/fs/type/difficulty` 是 C# 枚举名或混合值，不是机台原文（如 `ApPlus` 而非 `AP+`）。
  - 证据：`PluginWebHost.cs:106-140,213-350`、`WidgetData.cs`、`ChuniModels.cs`。
- **错误全部被吞。** 13 种不同失败（非法 game、越界、快照过期、未声明设置/native、无窗口等）都只返回同一句“插件接口调用失败…”，没有错误码；插件无法诊断。`openPage` 无窗口仍返回 true，`openUrl` 忽略系统打开结果。
  - 证据：`PluginWebHost.cs:84-88,169-185,352-356`。
- **无超时/取消，导航中请求永不 settle。** 桥接无 `AbortSignal`；导航导致版本不匹配时不回包；`Respond` 捕获序列化异常后静默吞掉，返回不可序列化对象会让 Promise 永久挂起。
  - 证据：`PluginWebHost.cs:61-63,81-88,106-121,352-356`。
- **setSetting 不校验类型、大小写持久化有缺陷。** text 可写对象、toggle 可写字符串、number 可写数组；用非规范大小写 key 写入后，重启可能读不到已保存值（`values[declared.Key]` 未使用、反序列化内层字典为 ordinal）。无默认值且未保存的键不会出现在 `getSettings()`。
  - 证据：`PluginWebHost.cs:159-168`、`PluginManager.cs:222-240,271-292`，JS harness 已复现。
- **可信来源校验本身通过。** 外域/协议/端口/伪造来源全部拒绝；但外链导航后桥接会永久失效，文档未说明。`getPlayer.game` 是 UI 全局当前游戏，不是请求作用域。

### 原生规则与小组件

- **舞萌小组件在投影前截成 8 条。** `WidgetStateFactory` 先 `Take(8)`，规则把第 9–15/35 名抬前时小组件看不到；页面按完整列表排序。页面顺序与小组件顺序可完全不同。
  - 证据：`WidgetStateFactory.cs:38-45`、`WidgetProjection.cs:16-21`、`Best15Page.xaml.cs:30-34`，harness 用 15 条成绩复现 `9..15` 消失。
- **先取整再排序丢失小数差异。** 小组件先把 `DxRating` 四舍五入成 int 再排序，主页面按 double 排序；100.49 与 100.3 在页面 `[A,B]`，小组件变 `[B,A]`。
  - 证据：`WidgetProjection.cs:70-85`、`NativeScoreProjection.cs:31-41`。
- **中二小组件平均 Rating 被插件值污染。** 小组件用投影后的 Best30/New20 重算标题平均值；主页面按原始列表算“原始平均 Rating”，官方平均在小组件上被改写。
  - 证据：`WidgetProjection.cs:46-47`、`ChuniWidgetCards.cs:69-73,230-236`、`ChuniRating.cs:14-54`，harness 复现 15→16.5。
- **全部成绩页漏传 `level`。** `FullScoresPage.RefreshNativeRows` 调 `rule.Apply(rating.Value,row.Constant,score)` 缺第 4 个参数，`level` 表达式默认 0，与其它页面不一致；最高单曲指标也基于错误值。
  - 证据：`FullScoresPage.xaml.cs:213-230,240-303`、`NativeScoreProjection.cs:8-12`，harness 复现 `level*100+rating` 正常 1700，全成绩页 300。
- **小组件三色未透传；桌面 Selection/概览缺少 `ratingBackground`。** 状态没有颜色字段，卡片 Rating 固定 `Accent`，achievement 不应用颜色；FullScores 最高指标不应用 `ratingColor`。文档对 `ratingBackground` 和小组件一致性的描述过宽。
  - 证据：`WidgetProjection.cs:30-64`、`B15WidgetCard.cs:314-317`、`WidgetCards.cs:535-555`、`ChuniWidgetCards.cs:504-515`、`SelectionPage.xaml.cs:180-296,322-444`、`OverviewPage.xaml.cs:495-533`、`ChuniOverviewPage.xaml.cs:554-590`。
- **概览小组件不含计算值，全部成绩小组件名不副实。** 概览卡只显示官方总 Rating/计数；舞萌“全部成绩”小组件只是前 8 条 Best15+Best35，中二只是 Best30+New20+Selection。文档“概览、全部成绩等显示计算值一致”不成立。
  - 证据：`WidgetCards.cs:110-155`、`ChuniWidgetCards.cs:75-126`。
- **表达式边界与文档不符。**
  - `originalRating` 实际是 `rating` 的别名；多规则链式时它是上一条结果，不是原始 Rating。
  - `ratingExpression` 为非字符串/null 时回退默认仿射公式，不是文档说的忽略整条规则。
  - `TryCompile` 用虚拟输入 `(1,1,1,1)` 求值，`rating / (score - 1) + 100` 因虚拟除零被误拒，真实成绩可算出有限值。
  - `if`/三元会预先求值所有分支，非短路；规则错误全部静默丢弃，用户/作者看不到规则索引和原因。
  - `originalRating`、非短路、默认 `defaultValue:true` 自动生效等未写入文档。
  - 证据：`NativeScoreExpression.cs:17-31,85-96,216-234`、`NativeScoreRule.cs:30-72`、`PluginManager.cs:215-220`。
- **已验证正常**：仿射公式、阈值、中二整数分数、颜色合并、非法颜色剔除、主页面 B15/B35 不重选成员且总分保持原始、表达式无任意代码执行。

### 市场、安装与风险

- **风险标签可被 JSON 大小写绕过。** `ReadRisk` 区分大小写查 `native/scripts/runtime`，但清单反序列化大小写不敏感；`"Native"`/`"Runtime"`/`"Scripts"` 能通过校验并运行原生代码，市场标签却为空。native harness 已实际安装并执行大写 `Native` 插件，标签为空。
  - 证据：`PluginMarketplace.cs:111-130`、`PluginManifestIO.cs:7-13`、`PluginPage.xaml.cs:141-151`。
- **手动安装确认不读取实际下载清单。** 输入 npm/GitHub 地址时 `marketItem=null`，确认框在下载前弹出，拿不到风险；列表→点击安装之间清单变化也会让缓存标签过期。
  - 证据：`PluginPage.xaml.cs:71-99,141-151`。应在 staging 后对实际清单重新计算风险再确认。
- **GitHub 限流会静默清空风险标签/图标。** 一次搜索只取 18 个结果也会发约 54 个 core API 请求（`/readme` 18 + `git/trees` 36）；tree/readme 失败被吞，子目录清单仓库的高风险标签可能变空，界面仍像正常。证据：`PluginMarketplace.cs:37-50,84-87,339-388`，mock harness 统计 54 次。
- **去重误删和“已安装”误判。** 只凭 npm 包名等于 GitHub 仓库名就删 npm 卡（不同仓库也被删）；已安装判断用 `Homepage.Contains(fullName)`（`demo` 会匹配 `demo2`），npm 用 manifest id 与包名比较（不同则永远未安装），GitHub 转换安装不填 Homepage。
  - 证据：`PluginMarketplace.cs:157-174,246-247,305-306`、`PluginInstaller.cs:265-272`，mock harness 复现。
- **解压大小检查在写完整条 entry 后。** 压缩炸弹可先写满临时磁盘再报错；tar/zip 都如此。证据：`PluginInstaller.cs:293-305,321-326`。
- **安装确认/卸载存在重入隐患。** `async void` 点击处理，确认对话框不在 try/catch，`_busyInstall` 在确认后才置位；快速双击或已有 ContentDialog 时 `ShowAsync` 抛异常可能逃逸。卸载无互斥。
  - 证据：`PluginPage.xaml.cs:71-100,352-377`。
- **其他已确认缺口**：卸载后市场卡不刷新 `Installed`；`PluginHttp` 大小限制错误恒报 64 MB；包名解析 `foo@`、`@scope/foo@latest`、`foo@^1.2.3`、`owner/..` 等边角不一致；`scripts` 字符串在反序列化直接抛 JSON 异常；`PersistSettings` 吞写盘失败；卸载不清市场卡、设置持久化失败后可能“复活”；重装/更新后旧 native 缓存见下。
- **已验证正常**：常见 GitHub/npm 解析、有效升级、无效升级提前拦截并保留旧版本/设置、失败回滚、卸载删除设置、图标路径防穿越、SVG 被拒绝、依赖大小写不敏感校验、风险基本标签均通过。

### 原生 DLL

- **更新后仍执行旧 DLL。** 托管/非托管缓存只按路径；安装器把磁盘更新到 v2 后，同进程调用仍返回 v1（无论旧 `InstalledPlugin` 还是重新 `Find`）；旧文件留在 `PluginStaging/backup-*`。改 export 也仍调用旧导出。
  - 证据：`PluginNativeRuntime.cs:16-17,41-42,60-61`，真实托管/非托管 v1/v2 fixture 复现。
- **已加载 DLL 卸载失败并留下半删除目录。** `PluginManager.Uninstall` 删 DLL 时 `UnauthorizedAccessException`，清单/入口已删、DLL 仍在，旧对象还能执行，`IsInstalled` 仍为 true；托管与非托管都复现。必须重启宿主或先卸载 ALC/释放模块。
- **托管入口校验不严谨。** 只按方法名 + 参数个数选重载，不检查参数类型/泛型；`BadInt(int)`、`BadTwo(string,int)`、泛型、`Params` 都过 Validate，调用时抛异常；同时有 `Overload(int)` 与 `Overload(string)` 会选错。类型不存在、方法不存在、导出不存在也等到首次调用才失败。
- **非托管 ABI 细节未写清。** `hook` 被直接丢弃（`_ = hook`），导出只能拿 payload；未写调用约定 cdecl、未修饰导出名、返回值内存所有权、null/非 JSON 行为；返回 `Task<string>` 被序列化成 Task 对象（不支持异步）；同时配置 assembly+library 时校验都接受，但实际优先 library。
- **文档矛盾**：`docs/PLUGINS.md:3` 和 `README.md:144` 仍称“不加载 .NET DLL/不运行原生代码”，与后文高风险 native 扩展冲突；`PluginModels.cs:7-8` 注释也过期。
- **已验证正常**：规范托管/非托管加载、hook/payload（托管）和 UTF-8 字节（非托管）、JSON/普通字符串/null/可序列化对象返回、多次调用、子目录路径、风险高信任标记；native 无配置/缺文件时异常清晰（但插件只看到泛化错误）。`Task` 不支持、WebHost 端到端 harness 未跑通（stub 问题，不构成产品缺陷）。

### 第三方开发者视角

- **安全模型前后矛盾**：开头说只读静态文件，后文允许宿主进程内 DLL；README 也说不加载 .NET DLL。
- **“可直接下载的示例”不成立**：Hello 示例没有 `package.json`，市场只支持光栅图标（PNG/JPEG/GIF/BMP/WebP），示例清单却写 `icon.svg`；`InstallFromLocalFolderAsync` 有实现但插件页没有本地目录安装入口，文档没给本地开发流程。
- **README 残留旧说法**：还提“小组件模板令牌”“plugins 等 UI 插槽”，`PLUGINS.md` 已没有模板章节，UI 插槽只支持 `plugins`。
- **文档缺少可开发契约**：绝大多数接口只有一两句话，没有返回字段表、类型、单位、默认值、枚举词表、错误码、空值语义、JSON 样例；未说明 `getChuniScores` 范围、`best30Total` 是条数、`getTrend/getHeatmap` PascalCase、`getScores` 夹取/抛错、并发限制、`notify` 空实现。
- **发布/调试/协作信息不足**：无 npm 发布命令、scope/版本/默认分支规则、本地热重载、DevTools/日志位置、错误排查、API 版本协商/更新回滚；无插件间通信/事件/生命周期。
- **升级/卸载文档缺失**：卸载会删除设置；native 更新需重启宿主（且当前缓存行为导致旧代码）；旧文档没有提示。
- **接口设计本身可改进**：`getTrend/getHeatmap` 应统一 camelCase；`best30Total/new20Total` 应改名 `*Count`；枚举应返回机台原文或独立 `display` 字段；错误应结构化 `{code,message}`；并发请求应复用同一首屏请求或按 game 分槽；手动安装应在下载 staging 后读取真实清单再弹风险确认。

## 测试/产物

- `audit-js`：真实 `PluginWebHost`/`PluginManager` 链接到 net10 控制台 + WebView2/App/Launcher 桩；124 PASS / 4 FAIL（4 个为缺陷确认型断言）；Bridge 脚本 Node vm 32 PASS；见 `.tools/cat45/audit-js/evidence.txt`。
- `audit-rules`：只读源码 + 临时 harness，见 `.tools/cat45/tmp/native-rules-audit/`；复现 15→8 截断、取整反转、中二平均污染、全成绩页漏 level。
- `audit-market`：生产 `PluginMarketplace/PluginInstaller/PluginManager` + 内存假 HTTP，115/115 现有单测通过；见 `.tools/cat45/market-audit/Program.cs`。
- `audit-native`：真实托管 v1/v2 + MSVC 非托管 v1/v2 DLL，见 `.tools/cat45/native-audit/logs/`。
- 未验证：真实 WebView2 GUI、真实 OAuth/lxns账号端到端、真实 Windows 小组件提供程序、真实网络 GitHub/npm、访问违例崩溃；这些需后续实机验收。

## 建议修复顺序

1. 先修数据正确性和风险安全：清理未绑定游戏的示例数据；所有数据接口统一鉴权/可用性；`ReadRisk` 与清单统一大小写不敏感；手动安装走 staging 后风险确认。
2. 修 native 生命周期：按版本/哈希独立 ALC、卸载/更新前释放、失败明确提示重启；Validate 签名/导出；非托管 ABI 明确或把 hook 编入入参。
3. 统一返回契约：camelCase、字段名/单位、错误码、默认值与枚举；实现 notify 或删除；增加超时/取消、导航回包、setSetting 类型校验。
4. 修小组件投影：先全量投影/排序再截断；保存官方平均与显示值分离；补 `level`；补三色或改文档。
5. 修市场/安装：合并 GitHub tree 请求、缓存、限流状态、风险未知态、去重和 Installed 精确匹配、流式解压上限、对话框互斥。
6. 重写开发文档和示例，补本地安装/调试入口与回归测试（包括超过 8 条、取整并列、中二平均、native 更新/卸载）。
