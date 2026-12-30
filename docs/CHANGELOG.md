# 改动记录

## 1.0.0 正式版

- 版本：应用升级为 v1.0.0，MSIX 版本为 1.0.0.0。
- 收尾：完善插件安装与拼图图标，更新 README 截图与 MPL-2.0 许可证声明。
- 示例：Hello 示例插件改为 MIT 许可证。
- 验证：核心测试 168 项、后端测试 463 项全部通过；Release 构建 0 警告 0 错误。

## 0.27.3.3 插件拼图图标与许可证声明精简

- 图标：导航栏「插件」、插件页面及已安装插件卡片统一改用拼图图标（Segoe Fluent Icons `U+EA86`）。
- 许可证：移除单独的第三方声明文档；README 许可证部分只按组件列出许可证与仓库内对应文本的超链接。
- 文档：重新截取插件页并放入 README；构建、测试和 MSIX 安装验证。

## 0.27.3.2 GitHub 标志与第三方许可证

- 设置页：作者行恢复 GitHub 标志，不再误用地球图标。
- 许可证：补充 MPL-2.0 全文、第三方组件清单与随包许可证/声明；明确 GitHub 标志、Microsoft 组件、.NET 运行时与游戏素材不按 MPL-2.0 授权。
- 插件：说明 MPL-2.0 的文件级边界和对独立第三方插件、示例插件的适用范围。
- 验证：构建、核心测试、MSIX 打包安装和设置页截图；MSIX 包内包含第三方声明和许可证全文。

## 0.27.3.1 透明头像与许可证标注

- 个人概览：玩家名片头像去掉底色；中二头像仅在无头像或加载失败时显示企鹅占位。
- 许可证：应用设置页的许可证按钮和 README 的许可证链接文字改为 MPL-2.0。
- 验证：核心测试 168 项全部通过；Debug/Release 构建 0 警告 0 错误；打包安装 0.27.3.1 后重拍 README 截图。

## 0.27.2.0 插件安装入口合并

- 插件安装：原来的「从 npm 安装」「从 GitHub 安装」两个按钮合并为一个「安装」按钮；输入框提示改为输入插件的包名、GitHub 仓库地址或本地目录路径。
- 本地目录安装：按输入格式自动识别 npm 包名、GitHub 仓库地址或本地目录路径；本地目录直接读取本机文件夹，不经过网络。
- 验证：核心测试（含 43 项输入识别用例）全部通过；Debug/Release 构建 0 警告 0 错误；打包安装 0.27.2.0 后实测插件页。

## 0.27.0.0 插件接口审计修复

- 风险提示：市场风险标签忽略字段大小写；安装确认改为下载并校验真实清单后弹出，取消不会替换旧插件；风险标签与图标读取仍共用市场预加载。
- native DLL：按插件根目录/文件哈希管理托管与非托管扩展，更新后释放旧版本并加载新版本，卸载不再留下被锁 DLL 的残缺目录；托管入口按精确签名选择并支持等待 `Task<T>`，非托管保持 cdecl UTF-8 ABI。
- 数据接口：未绑定游戏不再泄漏示例数据；所有数据接口统一鉴权/游戏可用性；`getLxnsScores` 按游戏独立快照、同游戏并发首屏复用 token、中二刷新独立失效；错误带 `code` 与具体原因；导航中在飞请求返回 `navigationCancelled`；桥接支持 `timeoutMs`/`AbortSignal`；`getTrend`/`getHeatmap` 统一 camelCase；中二新增 `best30Count/new20Count`；`limit` 统一严格整数 1–300；`openUrl`/`openPage`/`notify`/`setSetting` 不再空成功或吞错。
- 设置：`setSetting` 按清单类型校验，持久化使用声明大小写，读取时兼容旧的大小写键。
- 原生规则：舞萌小组件不再投影前截断，按未取整 double 排序后分页；中二平均 Rating 使用官方原始值；全部成绩页传递真实等级；三色样式透传到小组件（Adaptive Card 语义色映射）；`originalRating` 保持规则链开始前的值；非字符串 `ratingExpression` 忽略整条规则；`TryCompile` 不再用虚拟数值误拒表达式。
- 文档与示例：同步接口契约、错误码、分页/并发、风险提示和 native ABI；Hello 示例补充 `package.json` 和 PNG 图标。
- 验证：核心 125 项通过；后端 463 项通过；Debug/Release 构建 0 警告 0 错误；native 生命周期复测（托管/非托管 v1→v2、卸载）全部通过。

下面是 0.20.2.41 之前的开发笔记。产品说明见仓库根目录的 README。

# MaiBoard · 舞萌 DX / 中二节奏本地查分小组件

一个打包为 MSIX 的 Windows 11 原生应用：**WinUI 3 主窗**通过本地 ASP.NET Core 后端读取lxns开发者 API 的真实缓存数据；**18 张 Windows 11 系统小组件**（舞萌 DX 9 张 + 中二节奏 9 张）与主窗同步；主窗内置舞萌 / 中二节奏切换、全部小组件对应页面、账号凭据页与游戏配色。

![舞萌九张小组件（真实账号，国服小熊图标）](screenshots/widgets-maimai-final.jpg)

![中二节奏九张小组件（真实账号，国服企鹅图标）](screenshots/widgets-chunithm-final.jpg)

应用图标使用你提供的透明底白猫贴纸图，**完整角色透明底显示，不再加奶油底/圆角底，也不再裁切**：[应用图标预览](screenshots/app-icon.png)。小组件定义图标：舞萌 DX 用[国服官网 apple-touch-icon（小熊）](https://maimai.wahlap.com/maimai-mobile/apple-touch-icon.png)，中二节奏用[国服官网 apple-touch-icon（企鹅）](https://chunithm.wahlap.com/mobile/apple-touch-icon.png)。

> 当前版本 **0.20.2.25（Flex 查分板 / Flex Scoreboard，OAuth 版）**。应用显示名已改回 **Flex 查分板**（英文环境为 **Flex Scoreboard**；包身份仍是 `MaiBoard.Prototype`）。26 张小组件定义已挂载；应用不再提供 QQ/好友码任意查询，只支持登录lxns账号后同步本人数据。本机已配置 `C:\secrets\lxns-oauth.json`（由你提供的 `lxns-oauth.txt` 转换而来），并已用真实lxns OAuth 登录验证通过。未登录时主窗只显示「未登录」，整个 RATING 栏（含标签与数值）隐藏；小组件显示未登录占位卡，不再展示示例成绩；只有显式设置环境变量 `MAIBOARD_SAMPLE_MODE=1` 的本地调试会话才会加载示例数据。

## 0.20.1.1 这轮改动（成绩页显示条数）

- 设置页新增“成绩页显示条数”：50 / 100 / 200 / 500 / 1000，默认 100，保存到 LocalSettings。
- “全部成绩”页按该设置截断渲染；两游戏共用。
- 删除状态栏和页脚里的“仅显示前 xx 条 / 最多展示 xx 条，可用搜索缩小范围”描述，只保留“显示 x / 共 y 条”和排序/统计说明。
- 实测 50 条时状态为“显示 50 / 共 1,026 条”，恢复默认后为“显示 100 / 共 1,026 条”，页脚无限制提示。截图 `settings-score-count.jpg`、`full-scores-count.jpg`。

## 0.20.2.0 这轮改动（卡片目录与无上限）

- 成绩页显示条数新增 **1500 条** 与 **无上限**；无上限时全部成绩按筛选结果完整渲染（实测 1,026 / 1,026）。
- 概览“添加卡片”目录补齐到每游戏 13 张：玩家名片、成绩统计、Rating 构成、Best 15/35 或 Best 30/New 20、Selection 10、全部成绩、AP 或 AJ、FC、Rating 趋势、上传热力、单曲聚焦、收藏品。
- 小组件定义从 16 张补齐到 **26 张**：新增舞萌/中二的概览、全部成绩、AP或AJ、FC、收藏品；原有 16 张保留。安装包 manifest 与注册表均为 26 项。
- 收藏品小组件当前显示收藏品类型说明（widget state 尚无收藏品明细）；其余新卡片使用真实成绩/趋势/热力数据。
- 验证：Release 0 警告 0 错误；Core 59/59；后端 436/436。截图 `settings-unlimited.jpg`、`full-scores-unlimited.jpg`、`overview-maimai-cards.jpg`、`overview-chuni-cards.jpg`。

## 0.20.2.1 这轮改动（预览滚动与按钮排布）

- 概览添加卡片预览条接管纵向滚轮，转为横向滚动；页面主体不再跟着滚。
- 玩家装饰收藏卡删除重复说明、压缩间距，避免当前卡片高度下底部“在收藏品页查看”被裁。
- 单曲聚焦预览页的“关注单曲 / 返回单曲聚焦”改为同一行，去掉“临时查看”说明；关注后按钮显示“已关注”，固定页显示“取消关注”。
- 验证：Release 0 警告 0 错误；Core 59/59；后端 436/436。截图 `overview-preview.jpg`、`focus-preview.jpg`。

## 0.20.2.5 修正（预览滚动根节点接管）

- 上次滚轮监听挂在 ScrollViewer 本身，空区域/内部控件会吞掉事件；现改为**窗口根节点 AddHandler(handledEventsToo=true)**，并先判断指针是否位于预览条区域。
- 预览条外层加透明命中容器，显式启用横向滚动、禁用纵向滚动，横向滚动条常显。
- UIA 实测预览条 HorizontalScrollPercent 可到 30%；真实滚轮受当前 CUA/WinUI 合成输入限制，未做指针级验证。

## 0.20.2.6 修正（卡片滚轮锁定）

- 概览滚轮改为按光标位置路由：预览条内优先横向滚动；仪表盘卡片内部则只滚该卡片的 ScrollViewer。
- 卡片可滚动时即使到达顶部/底部也保持事件已处理，外层页面不会连锁滚动；光标不在可滚动卡片内时仍正常滚页面。
- UIA 实测内卡 VerticalScrollPercent 0→30 时外层页面保持 0；真实滚轮未做指针级验证。

## 0.20.2.7 修正（列表滚动回弹）

- 移除根节点对卡片内部 `ChangeView` 的重复驱动；卡片滚动完全交给其原生 ScrollViewer，根节点只负责在光标位于卡片内时锁定外层页面。
- 这样不会和原生滚轮/惯性滚动叠加，修复列表 offset 被拉回的问题。
- UIA 重置所有滚动条后，内卡 0→30、外层保持 0；真实滚轮未做指针级验证。

## 0.20.2.8 修正（预览条回弹）

- 用户录屏显示添加卡片预览条先向右滚、停滚后弹回最左；根因是 `ChangeView` 默认开启动画，连续滚轮反复取消/重启动画。
- 预览条改为 `ChangeView(..., disableAnimation: true)` 即时滚动；卡片原生滚动逻辑不变。
- UIA 设置预览条 30% / 70% 后等待均保持原位；真实滚轮未做指针级验证。

## 0.20.2.9 修正（预览滚动抽搐）

- 预览卡片是纯展示内容，但内部 ScrollViewer 仍会接收滚轮，与外层横向滚动同时响应，造成抽搐。
- 预览 Viewbox 改为 `IsHitTestVisible=false`，只保留外层预览按钮可点击；横向滚动条独占滚轮输入。
- UIA 实测预览条 30% / 70% 保持稳定，13 个预览添加/移除按钮仍可 Invoke；真实滚轮未做指针级验证。

## 0.20.2.11 修正（移除重复横滚）

- 查 Microsoft WinUI 源码示例确认：`ScrollViewer` 不能纵向滚动时，**原生就会把纵向滚轮转成横向滚动**（`Samples/TableViewSampleApp/Controls/CodeBlock.xaml.cs` 注释明确说明）。
- 此前我们既保留原生横向滚动，又在窗口根节点手动 `ChangeView`，同一滚轮被处理两遍才导致抽搐。现已把手动横滚分支和 offset 状态全部删除，预览条只由原生 `ScrollViewer` 滚动。
- 保留 `VerticalScrollMode=Disabled`、`HorizontalScrollMode=Enabled`、预览卡 `IsHitTestVisible=false`，确保滚轮落到预览条而不是内部卡片。

## 0.20.2.12 修正（AP+/AP 数值分色）

- 成绩页顶部指标卡支持混合色文本：舞萌 AP+ 用金色 `#FFC94A`，AP 用黄色 `#FFD166`，中间 `/` 用默认正文色 `#F7F9FC`。
- 中二节奏对应 AJC / AJ 同步采用相同分色。
- 截图 `ap-colors.jpg`（舞萌 3 / 7）、`ap-colors-chuni.jpg`（中二 0 / 3）；UIA 仍读出完整文本“3 / 7”。

## 0.20.2.13 修正（AP+/AP 明显分色）

- 上一版 `#FFC94A` / `#FFD166` 两个色值过近，实际看不出区分；改为 AP+ 深金色 `#E6B800`、AP 亮黄色 `#FFE066`，斜杠仍为默认正文色 `#F7F9FC`。
- 中二 AJC / AJ 同步使用新色；新增 `GoldStrongBrush` / `YellowBrush`，不影响其它金色徽章。
- 截图像素分区验证：左数字只匹配深金、右数字只匹配亮黄、斜杠只匹配正文色；截图已更新 `ap-colors.jpg`、`ap-colors-chuni.jpg`。

## 0.20.2.14 修正（AP+ 亮金色）

- 按用户澄清调整亮度关系：AP+ 用更亮的亮金色 `#FFD54A`，AP 用较暗的黄色 `#E6C200`，斜杠仍为默认正文色 `#F7F9FC`。
- 中二 AJC / AJ 同步；色值命名为 `GoldBrightBrush` / `YellowDeepBrush`。
- 截图像素分区：AP+ 区域 52 像素匹配亮金、0 像素匹配深黄；AP 区域以深黄为主（40 像素，少量抗锯齿混色）；斜杠 48 像素匹配正文色。

## 0.20.2.16 修正（AP+ 近白金色）

- 用户要求 AP+ 更偏白、更明亮；改为近白暖金 `#FFF6D5`，AP 保持深黄 `#E6C200`，斜杠保持默认正文色 `#F7F9FC`。
- 试用渐变时 WinUI Run 实际只呈现起始近白色，因此改为可预测的纯色 `ApPlusWhiteGoldBrush`；中二 AJC / AJ 同步。
- 放大截图直接确认“3 / 7”为近白 / 默认白 / 黄色；像素分区 AP+ 81 像素匹配近白金、0 匹配深黄，AP 40 像素匹配深黄。

## 0.20.2.18 修正（概览默认布局与编辑）

- 从概览卡片目录删除“收藏品”卡片及构建方法；收藏品页面保留。旧布局中的收藏品配置会被自动忽略。
- 自定义模式按钮由“添加”改为“编辑”，无障碍名称同步为“编辑卡片”。
- 概览默认布局固化为当前排布：玩家名片（大）、成绩统计（中）、Rating 构成（中）、Best 15/35 或 Best 30/New 20（大）、Selection 10（中）、全部成绩（中）；AP/AJ、FC、趋势、热力、单曲聚焦默认隐藏。
- 中二默认顺序为 Best 30 → New 20；舞萌为 Best 15 → Best 35。截图 `overview-edit.jpg`。

## 0.20.2.19 修正（成就统计口径与文案审计）

- 全部成绩页“最高 Rating”改为“最高单曲 Rating”；“FC 数”改为“全连数”，明确包含 AP/AP+ 或 AJC/AJ。
- FC 页面仅统计 FC / FC+，两个信息块分别为 FC、FC+；AP 页面仅统计 AP / AP+，两个信息块分别为 AP、AP+。中二 AJ 页面仅 AJC / AJ；FC 页面仅 FC，Full Chain 作为独立标记。
- 概览与小组件的 FC 统计同步排除 AP/AJ 等高阶成就；单曲聚焦小组件“最高分曲目”改为“聚焦曲目”；中二 All Scores 改为“已收录成绩”，数量与展示列表范围一致。
- 统一“当前版本”、CLASS 段位 / 勋章、趋势页 Best 30 / New 20 全称、排序文案；搜索页改为“AP / AP+ 也计入 FC 及以上”。
- 实测：全连 266 = AP+ 3 + AP 7 + FC/FC+ 256；FC 页 167+89=256，AP 页 7+3=10；中二 FC 页 2、Full Chain 0。截图 `fullscores-labels.jpg`、`fc-page.jpg`、`ap-page.jpg`、`chuni-fc-page.jpg`。

## 0.20.2.21 修正（页面说明与 FC 分色）

- 去掉全部成绩、AP、FC、Selection 10、收藏品页标题下方说明；中二全部成绩、AJ、FC 与共享页面同步。
- AP 页 AP 数值同步深黄 `#E6C200`，AP+ 同步近白暖金 `#FFF6D5`。
- 全部成绩页 FC 信息块拆为 FC / FC+：FC 绿色 `#53D58A`，FC+ 亮淡绿 `#A8F0C0`，斜杠默认正文色；中二仅显示 FC。
- FC 页两个数值同步绿色 / 淡绿色；中二 FC 页 FC 数值同步绿色。
- 修复中二 FullScores 的 FC Kind 映射，全部成绩页 FC 统计与 FC 页面口径一致；截图 `fullscores-fccolors.jpg`、`ap-page.jpg`、`fc-page.jpg`、`chuni-fullscores-fc.jpg`。

## 0.20.2.22 修正（FC+ / FC 顺序）

- 全部成绩页 FC 信息块调换为 FC+ 在前、FC 在后，标签同步为“FC+ / FC”，页脚同步。
- UIA 实测文本“89 / 167”、标签“FC+ / FC”；截图 `fullscores-fccolors.jpg` 已更新。

## 0.20.2.23 修正（AP+ / FC+ 渐变）

- 所有页面的 AP+ 数值改为近白→暖金横向渐变；FC+ 数值改为近白绿→淡绿→绿色横向渐变。
- 覆盖全部成绩、AP 谱面、FC 谱面页面的信息块；普通 AP/FC 与斜杠保持原色。
- `MetricCard` 混合色文本改为独立 TextBlock 横向排列，确保 TextBlock.Foreground 渐变真实渲染；截图 `fullscores-fccolors.jpg`、`ap-page.jpg`、`fc-page.jpg` 已更新。

## 0.20.2.25 修正（成绩块颜色补齐）

- Best 15 / Best 35、中二 New 20 / Best 30 顶部第三块改为 AP+ / AP、AJC / AJ 分色：加号档用斜向渐变，普通档用深黄，斜杠用正文色。谱面张数仍写在平均达成率那一块。
- 概览「成绩统计」舞萌改为 AP+ / AP、FC+ / FC 分色；中二 AJC 用 AP+ 渐变、AJ 用深黄、仅 FC 用绿色。Full Chain 仍用青色。
- 「Rating 构成」里的平均数字改回正文色，不再套 Rating 段位色。空值仍是浅色破折号。
- 小组件文字没有自定义渐变，AP / AP+ / AJ / AJC 用系统金色（Warning），FC / FC+ 用系统绿色（Good）。曲目行上的成就标记也按这个改，不再把 AP 画成绿、FC 画成蓝。

## 0.20.2.24 修正（斜向渐变）

- AP+ / FC+ 渐变方向改为左上角 `(0,0)` → 右下角 `(1,1)`，颜色站与覆盖页面不变。
- `Gradient` 增加可指定起止点重载；仅这两组文本渐变使用斜向，其它渐变保持原方向。
- 截图像素验证：AP+ 左上 (227,225,204)→右下 (220,202,119)，FC+ 左上 (198,226,214)→右下 (125,201,159)。

## 0.20.0.5 这轮改动（手动选择单曲聚焦）

- **单曲聚焦默认不选曲**：显示“可在其它页面选中曲目添加到这里。”，不再自动聚焦 B15/B30 第一名。
- **成绩查询页点击预览**：Best 15/35、AP/FC、中二 New 20/Best 30/AJ/FC、Selection 10、全部成绩、成绩查询页的曲目行点击后，临时打开该曲目的单曲聚焦详情。
- **预览页操作**：显示“添加到单曲聚焦”和“返回单曲聚焦”；添加到后按钮变为“已添加到单曲聚焦”。固定页显示“取消固定”。
- **按游戏分别保存**：舞萌/中二各保存一个固定曲目，写入 LocalSettings，重启后保留；固定成绩优先从当前快照解析，旧快照仅作回退。
- **历史上拉**：新增 OAuth 任意曲目历史接口，预览/固定页按需加载上传历史，不再依赖快照里自动 FeaturedSongProgress 的那一首。
- 成绩行统一使用可 Invoke 的透明 Button 容器，支持鼠标与键盘；验证覆盖 Best 15、全部成绩、Selection 10、中二 Best 30 的点击→预览→加载历史→添加→返回→取消固定。截图 `focus-empty.jpg`、`focus-preview.jpg`、`focus-pinned.jpg`。

## 0.19.5.2 这轮改动（卡片排布与留白）

- 列表从 `UniformGridLayout` 改为**响应式 Grid + Auto 行**：每行按该行最高卡片自适应，短卡片不再全局预留两行文字，长卡片也不会被首行高度裁掉。
- 卡片收紧为 `Padding=10`、`MinHeight=112`、封面 64；标题 15px、艺术家 11px，仍最多两行。常见标题回到一行，上下留白明显减少。
- 封面、文本、评分三列统一 `VerticalAlignment=Center`；去掉徽章面板的额外最小高度，避免徽章少时文本视觉中心被顶上。
- 序号改为 32px 叠放，但增加实色底：前三名用段位色，其余用深色面 + 描边，不再透明压在花曲绘上。
- 实测舞萌封面/文本/评分中心差 ≤5 物理像素，中二同样 ≤5；行距舞萌 211、中二 194 物理像素。窄窗口单列、宽窗口三列仍正常，排序与指标不变。截图 `best15.jpg`、`best15-narrow.jpg`、`chuni-best30.jpg`。

## 0.19.4.3 修正（评级行与全站徽章排查）

- 右侧评分列从固定 `Width=126` 改为 `MinWidth=126` + Auto 列，按 `SSS+`、数值和 `DX RATING` / `RATING` 的实际宽度增长；评级与数值加最小宽度并禁止换行，彻底修掉 `SSS+` 被挤成 `SS+`。
- 紧凑成绩行 `ScoreListRowTemplate` 也改用 `BadgeWrapPanel`，中间列预留 `MinHeight=90`。
- 代码构建的 Selection、全部成绩、单曲聚焦、ChuniUi 成绩行共 8 个多徽章容器全部改用 `BadgeWrapPanel`；FullScores 代码行中间列预留 `MinHeight=90`。
- 实测 Best 15 首行 `SSS+` 文本宽 54 物理像素，评级/数值/说明从 x=1786 到 2013 无重叠；中二 `SS`、`15.68`、`RATING` 完整；全部成绩徽章 `Lv.13+` / `定数 13.6` 完整。

## 0.19.4.2 修正（徽章与艺术家完整显示）

- 新增 `Controls/BadgeWrapPanel`：每个徽章按自己的内容宽度测量并换行，替换会按第一个徽章等宽分配的 `VariableSizedWrapGrid`。
- 标题、艺术家改为最多两行；卡片 `MinHeight=160`、中间列 `MinHeight=132`，用纵向空白换完整内容，避免后面的长内容被等高布局裁掉。
- 实测旧布局 `Lv.13+` 文本只有约 17 逻辑像素、`定数 13.6` 约 17；新布局分别约 34 / 50，完整显示。长艺术家名（シカ部…）像素取证为两行；中二 `Ultima`、`Lv.14+`、`定数 14.5` 同样完整。

## 0.19.4.1 这轮改动（成绩卡片空间利用）

- **序号叠到曲绘左上角**，不再单独占一列；中间标题/艺术家/徽章列宽增加。
- **右列固定 126 逻辑像素**，压缩评级、数值和 `DX RATING` / `RATING` 说明的字号与间距，保持同一行。
- **徽章自然换行**：去掉 `MaximumRowsOrColumns=2`（它会把六个徽章挤成三行），至少预留两行高度。
- **列表最小列宽 420 → 480**：窄窗口退成单列，不再硬塞两列；移除卡片 `MaxWidth=560`，单列卡片拉满可用宽度。
- 实测默认窗口：标题列 258 → 370 物理像素，徽章从三行变一行，卡片行距 271 → 222；窄窗口单列标题列 992 物理像素；宽窗口三列仍完整。截图 `best15.jpg`、`best15-narrow.jpg`、`chuni-best30.jpg`。

## 0.19.3.0 这轮改动（Selection 布局/滚动修正 + Rating 构成纠正）

- **Selection 排序栏位置**：从单独一行移到页面标题右侧、游戏徽章下方，与页头同一区域；不再横跨页面单开一行。
- **滚动回弹**：Selection 列表不是懒加载——行在页面构造时已经完整生成。问题来自 `ItemsRepeater` 在滚动过程中重新实现/布局；现改为**非虚拟化的自适应 Grid**（最多 20 行，按宽度 1/2/3 列，带列数切换滞回，避免滚动条出现时抖动）。Grid 不会边滚边新增条目，因此不需要底部加载动画。UIA 实测滚动到 50% 后 8 秒仍稳定在 50%。
- **舞萌 Selection 10**：「DX Selection 10」改为「新版本 Selection 10」；副标题/空态/页脚同步改名。两段说明改为「现版本/旧版本谱面候选曲目，不参与 DX Rating 计算」。
- **中二 Selection 10**：只有一个分区，去掉重复的小标题、说明和数量 Chip；页面标题 + 排序栏 + 列表直接显示。
- **Rating 构成纠正**：确认舞萌总 DX Rating **只由 Best 15 + Best 35 相加**，Selection 10 不参与（[DXRating 计算器](https://dxrating.net/rating?locale=zh-Hans)、[舞萌 DX 算法说明](https://www.frkovo.uk/posts/maimai/maimaidx-algo)、[lxns API 文档](https://maimai.lxns.net/docs/api/maimai)）。舞萌概览「Rating 构成」因此改为两格 **Best 15 / Best 35**，标题说明改为「DX Rating = Best 15 + Best 35」，删除 Selection 10 格；中二的 Selection 10 确实参与 CHUNITHM Rating，仍保留三格。
- 验证：Release 0 警告 0 错误；Core 59/59；后端 425/425；最终安装 0.19.3.0，应用保持打开。截图 `selection-maimai.jpg`、`chuni-selection.jpg`、`overview-board.jpg`。

## 0.19.2.0 这轮改动（成绩查询页统一排序）

- 新增共用排序栏 `Controls/ScoreSortBar`，四个选项与「全部成绩」一致：**单曲 Rating 从高到低 / 得分或达成率从高到低 / 定数从高到低 / 难度从高到低**；不提供字母排序。
- 已接入：舞萌 Best 15、Best 35、AP 谱面、FC 谱面；中二 New 20、Best 30、AJ 谱面、FC 谱面；两个游戏的 Selection 10。切换后列表与 `#01` 序号立即重排，指标卡/徽章/总数不变。
- 列表页副标题改为中性描述（如「现版本谱面最佳成绩」），不再写死排序方式；当前顺序由排序栏表示。
- 遗留的「成绩查询」页（SearchPage）也改为同样四项，删除「曲名 A → Z」；核心 `ScoreSortMode` / `ScoreSearchService` 新增定数、难度排序。
- 单曲聚焦是同一张谱面的上传历史，排序指标无意义，仍保持按时间从新到旧。
- 验证：Release 0 警告 0 错误；Core 59/59（新增两条排序测试）；后端 425/425；最终安装 0.19.2.0，应用保持打开。截图 `best15.jpg`、`chuni-new20.jpg`、`chuni-selection.jpg`。

## 0.19.1.0 这轮改动（页面自适应与空间利用率）

- **上传热力折线图**
  - 纵轴贴合数据：步长取 {1,2,5}×10^k、刻度段数 4–8，选「顶值 − 最大值」最小的组合。671 → 0…700（原来 0…800，折线只到 84%），189 → 200，15 → 16。
  - 高度自适应并占满页面：页面改成 Grid（标题 / 指标卡 / 小节标题 / 图表 `*` 行，MinHeight 260），图表高度取实际可用高度。实测默认窗口 Canvas 高 441 → 733 物理像素，窗口高 1600 时 1043；窗口很矮时页面滚动。
  - 悬浮、滚轮缩放、拖动平移、双击还原都保留。
- **概览卡片行高自适应**：行高不再写死 158，改为按「视口可用高度 ÷ 行数」计算，范围 158–240——不低于调好的默认值（窗口矮时保持 158 并滚动），窗口足够高时卡片整体变高占满页面。名片详情与统计卡内容在卡片变高时垂直居中 / 拉伸，不再在底部留大块空白。
- **列表多列**：全部成绩、Selection 10、Rating 趋势、单曲聚焦的行列表改成 `ItemsRepeater + UniformGridLayout`（最小列宽 520），内容宽 ≥ 约 1052 变 2 列、≥ 约 1572 变 3 列，窄窗口仍是单列。
- **列表卡片宽度**：`CollectionBoard` 最小列宽 460 → 420，卡片最大宽度 560；徽章放不下时自动换到第二行（原来会被裁掉）。
- **外壳**：记住上次窗口尺寸（重启后恢复，仍夹在工作区内）；最小窗口 1000×640；窗口逻辑宽 < 1180 时导航栏改为可折叠（出现「打开导航」按钮），≥ 1180 恢复固定展开。
- **账号 / 设置页**：内容限宽 880 并居中。**收藏品页**：超宽屏（≥ 1620）加到 4 列。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.19.1.0，应用保持打开（窗口已恢复默认 1320×860）。截图 `heatmap.jpg`、`overview-board.jpg`、`best15.jpg`、`full-scores.jpg`。

## 0.18.0.0 这轮改动（上传热力改为折线图）

- 0.17.4 / 0.17.5 的柱状图实际没有画出来：柱子用了「居中 + 最大宽度」却没有显式宽度，宽度算成 0，所以只看得见刻度线。0.18.0.0 改用**折线图**（画在 Canvas 上，坐标显式计算），已用截图像素分析确认折线、面积、圆点、刻度和日期标签都画出来了。
- **坐标与尺度**：纵轴按「整齐刻度」自动取整（最大值 ÷ 4 后向上取到 1 / 2 / 2.5 / 5 × 10^k，例：671 → 0/200/400/600/800），横轴按活跃日期从旧到新等距排列，日期标签按可用宽度自动抽稀（首、尾、悬浮点始终显示）。
- **悬浮**：鼠标移到图上时取最近的数据点，其它圆点压暗，被指的圆点放大并显示一条竖向虚线、具体数值（如 `189 次`）和日期；移开恢复。
- **缩放**：滚轮以鼠标所在位置为中心缩放横轴范围；按住左键拖动平移；双击还原全范围。右下角有一行操作提示。
- 指标卡与「活跃日期 · 合计」标题不变。悬浮、缩放、平移都需要真实指针事件，后台指针不触发，未在运行时实测；图表本身已核对。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.18.0.0，应用保持打开。截图 `heatmap.jpg`。

## 0.17.5.0 这轮改动（上传热力改为条形图 + 悬浮高亮）

- **条形图**：上传热力页原来「每行一个日期 + 数值 + 横向进度条」的列表改成竖向柱状条形图——横轴按日期从旧到新排列，每根柱子的高度按当日上传次数占最大值的比例；左侧带 0 / 一半 / 最大值三条刻度线与刻度值；柱子沿用原来的热力配色，最宽 64 逻辑像素（日期很少时也不会变成一整条）。指标卡与「活跃日期 · 合计」标题不变。
- **悬浮交互**：鼠标移到某根柱子上时，其它柱子压暗（不透明度 0.28），被悬浮的柱子保持原亮度，并在柱子顶端显示该日的具体数值（如 `189 次`）；同时横轴显示该日日期。移开后恢复原样。整列都是悬浮命中区，细柱子也容易指到。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.17.5.0，应用保持打开。截图 `heatmap.jpg`。

## 0.17.3.0 这轮改动（上传热力数值统一颜色、开机自启开关贴边）

- **上传热力**：四个指标数值（总上传次数 / 活跃天数 / 最长连续活跃 / 单日最多上传）不再各自着色（原先分别是强调色 / 青 / 金 / 紫），统一使用页面默认的主文字色；每日条目的数值本来就是主文字色，保持不变。热力条颜色与「峰值」标签不受影响。
- **设置页开机自启**：开关去掉右侧的「开 / 关」文字，`HorizontalAlignment=Right` + `MinWidth=0` + `Margin=0,0,-5,0`，使开关本体与同一张卡片里「外观」「关闭主窗口时」下拉框的右边缘对齐。实测开关右边缘 2787px、下拉框 2786px（150% 缩放）。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.17.3.0，应用保持打开。

## 0.17.0.0 这轮改动（两游戏页面按舞萌统一）

- **列表页**：中二 New 20 / Best 30 / AJ 谱面 / FC 谱面全部改用舞萌的 `CollectionBoard`（两列卡片网格 + 同一个 `BestScoreCardTemplate`），不再用单列手写行。新增 `Presentation/ChuniScoreCardView`，与 `ScoreCardView` 同名绑定属性共用模板。实测中二 New 20 行：`#01`、曲绘、标题、曲师、难度名、等级、定数、FC 族徽章、得分、评级、Rating 胶囊、"RATING"。
- **指标卡**：中二四页都改成舞萌的 3 列指标卡（主色、22 号），不再用 5 列彩色指标、汇总卡、小节标题和 Chip。徽章文案对齐舞萌：`N20 总分 x.xx` / `B30 总分 x.xx` / `AJ / AJC n` / `FC 谱面 n`；Best 页页脚统一为「仅展示最佳成绩记录。」。
- **行序号**：中二所有列表行与 Selection 行都带 `#01` 起的序号。
- **AJ / FC 拆分**：导航拆成「AJ 谱面」「FC 谱面」两页（AJ = AJC + AJ；FC = FC + AJC + AJ，另统计 Full Chain）。曲库仍取 Best 30 ∪ New 20 去重。
- **舞萌新增「Rating 构成」卡**：Best 15 / Best 35 / Selection 10 的平均 DX Rating 与曲目数，位于「成绩统计」之后；老布局按默认顺序插入，不打乱用户已有顺序（实测 280.87 / 15 首、284.26 / 35 首、272.10 / 20 首）。
- **导航**：中二 11 项与舞萌一一对应（概览、New 20、Best 30、全部成绩、AJ 谱面、FC 谱面、Selection 10、Rating 趋势、上传热力、单曲聚焦、收藏品），现版本在前。
- **Selection 行**：中二行按舞萌行结构重写（序号、封面 64、标题 15、徽章、右列 104/18），按要求不加 "DX RATING"；保留中二独有的 OP 副行。
- **其余细节**：全部成绩页徽章底色统一为 `AppAccentSoftBrush`；中二死代码 `BuildRatingCard` 删除；舞萌概览与侧栏 RATING 同源（都用玩家 RATING）。
- **模板顺带补齐**：为让两游戏共用模板，列表卡片新增定数徽章，并启用了原先被写死隐藏的 FS 徽章（舞萌显示 SYNC / FS / FDX，中二显示 FULL CHAIN）。
- **保留的中二固有差异**：RATING 分段色（胶囊底色用同色 15% 透明）、Rating 两位小数、难度名、FC 族徽章、Full Chain、没有谱面类型徽章、得分代替达成率、"RATING" 代替 "DX RATING"、OVER POWER。
- 名片未动；中二概览默认卡片顺序改为 名片、成绩统计、Rating 构成、New 20、Best 30、Selection 10（已保存的自定义布局保持原顺序）。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.17.0.0，应用保持打开。截图 `overview-board.jpg`、`chuni-overview-board.jpg`、`chuni-new20.jpg`、`chuni-fc.jpg`、`chuni-selection.jpg`。

## 0.16.13.0 这轮改动（中二好友码 + 两游戏页面差异复查）

### 已修复

- **中二玩家名片补上好友码**：与舞萌名片完全相同的整行「好友码 + 格式化号码 + 眼睛按钮」，位于头像/名字区下方第一行；隐藏/显示状态与舞萌共用 `ShellPreferences.FriendCodeHidden`，点眼睛立即切换并持久化。数据源：小组件共享状态会刻意抹掉好友码（`ChuniWidgetStateFactory.FromSnapshot` 把 `FriendCode` 置 0），因此新增 `App.ChuniFriendCode`，由 OAuth/开发者快照的 `Player.FriendCode` 写入，登出/未绑定/重置时清零；没有数据时显示「—」。
- **为放下好友码行的布局调整**：中二独有的「等级 / 角色等级 / 总游玩」从名片下方的三格卡片改为头像右侧信息列第 4 行的紧凑 chip（`等级 Lv.51` · `角色等级 Lv.11` · `总游玩 375`）；头像 108→116、圆角 27→29、底色改用与舞萌相同的 `AppAccentSoftBrush`、emoji 兜底 56→60；称号字号 12→13；根行距 12→14（均与舞萌一致）。实测中二名片内容区不再出现卡内滚动条（好友码行→OVER POWER/CLASS 行完整显示）。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.16.13.0，应用保持打开（当前在中二概览）。

### 复查结论：除数据/名称外仍存在的 UI 与位置差异（尚未统一）

| 位置 | 舞萌 DX | 中二节奏 |
|---|---|---|
| 身份区字号 | 名字 23 / MaxWidth 208，RATING 文本 12 | 名字 20 / MaxWidth 174，RATING 文本 11（因「CHUNITHM Rating」比「DX Rating」长） |
| 名片下方 | 好友码行 + 段位/阶级/搭档觉醒三块徽章 | 好友码行 + OVER POWER 块 ｜ CLASS 段位块；独有统计改为身份区 chip |
| 概览卡片 | 5 张（名片、成绩统计、Best 15、Best 35、Selection 10） | 6 张，多「Rating 构成」；成绩统计为 4 格 + 合计行页脚（舞萌 3 格无页脚） |
| 列表页框架 | `CollectionBoard`：两列卡片网格、卡最小高 112、曲绘 78、标题 16、主数值 19、右列 116、RATING 强调色胶囊 +「DX RATING」 | `ChuniListPage`：单列行、卡最小高 78、曲绘 64、标题 15、主数值 18、右列 104、RATING 纯彩字 +「RATING」 |
| 指标卡 | 值统一主色、22 号 | 值彩色（金/橙/蓝/青）、24 号；AJ/FC 页多 5 指标、汇总卡、小节标题「AJ / FC 曲目」、Chip「成绩明细 N 首」（舞萌 AP/FC 页 3 指标，无小节标题/Chip） |
| 行序号 | 所有列表行都有 `#01` 序号 | Best 30/New 20 有；AJ/FC 页与 Selection 页没有 |
| Selection 行 | 评级字母 +「DX RATING」+ `+N` | 只有「RATING」+ 数值 |
| 导航 | 11 项，AP 谱面/FC 谱面分开；Best 15（现版本）在前、Best 35（旧版本）在后 | 10 项，AJ / FC 合一；Best 30（旧版本）在前、New 20（现版本）在后 |
| 徽章/页脚 | 「B15 总分 1234」/「仅展示最佳成绩记录。」；徽章底色 FullScores 用 `AppSubtleFillBrush` | 「共 30 首」/「平均 Rating 按当前列表计算。」；徽章底色 `AppAccentSoftBrush` |
| 侧栏 RATING | 概览用 `store.TotalRating`、侧栏用 `player.Rating`（两处不同源） | 两处都用 `state.Rating` |
| 中二内部 | — | `FullScoresPage` 行右列 118/主数值 19，`ChuniUi` 行 104/18（两套行不一致） |
| 空状态/页脚 | `CollectionBoard` 空状态 Padding 28,24、无最大宽；页脚横向居中 | `PageUi.EmptyState` Padding 28 + 最大宽 580 居中；页脚图标 Grid 顶对齐 |
| 死代码 | — | `ChuniOverviewPage.BuildRatingCard` 未注册进 `Configure` |

舞萌有、中二没有：段位/阶级/搭档觉醒徽章、列表多列卡片网格、AP/FC 行序号、导航 AP/FC 两项。中二有、舞萌没有：Rating 构成卡、OVER POWER 进度条、CLASS 徽章、等级/角色等级/总游玩、AJ/FC 汇总卡/小节标题/Chip、5 列彩色指标、行内定数徽章/Full Chain 徽章/rank·OP 副行、🐧 头像兜底。

数据/名称差异（保留）：难度名、FC 族徽章、Rating 整数 vs 0.00、DX SCORE/DX STAR vs OVER POWER、趋势副行、收藏品类型、指标标签、Selection 分组、成绩统计格数、段位/阶级/搭档觉醒 vs OP/CLASS/等级等。

## 0.16.12.0 这轮改动（切换卡文字跟随主题、中二更鲜艳、Mica 保持、拖拽遮挡）

- **舞萌 DX / 中二节奏切换卡**：选中与未选中的前景色都跟随实际主题——浅色模式黑字/深灰字，深色模式白字/浅灰字；不再出现舞萌白字、中二黑字混用。`UpdateGameSwitchVisuals` 现在从 `ThemeService.IsLight` 取色，并在 `ApplyTheme` 中调用。
- **中二节奏背景更亮更鲜艳**：选中态由旧纯色 `#19C7B5` 改为亮水绿渐变（浅色 `#54FADD→#0FE3C4`，深色 `#2CF5D5→#00D2BC`），搭配主题前景色。
- **深浅色切换 Mica 缺失**：根因是 `ApplyTheme` 在显式 Light/Dark 时把 `Root.Background` 设为不透明色，盖住了 `MicaBackdrop`。现在根背景始终透明；每次 `ApplyTheme` 重新创建 `MicaBackdrop { Kind = BaseAlt }` 以刷新浅深着色。实测浅色截图背景为浅色 Mica 渐变，深色为暗色 Mica；恢复「跟随系统」后应用回到深色。
- **拖拽卡片遮挡**：原先拖动时把 wrapper 设为 `Opacity=0.72` 且未提升 Z 序，半透明卡片与下层卡片相互透叠。现在拖动时保持 `Opacity=1`，`Canvas.ZIndex=1000` 提到最上层，并把卡片表面临时换成不透明底色 + 主题强调色 2px 描边；松手/捕获丢失时恢复原样式、Z 序与透明度。拖拽逻辑仍用指针捕获，后台 UIA 不改焦点；0.16.12 之后仅使用后台 UIA/CUA 读取，不再用 `Start-Process explorer` 抢焦点。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.16.12.0，更新后保持打开当前在概览（舞萌，跟随系统/深色）。截图 `overview-board.jpg`、`chuni-overview-board.jpg`、`theme-light-maimai.jpg`、`theme-light-chuni.jpg`。

## 0.16.11.0 这轮改动（RATING 去背景、个人信息卡片继续收紧）

- **RATING 去掉背景**：舞萌名片旁的 `DX Rating 14162` 改为纯文字（按 Rating 着色，无边框/底色/内边距）；中二 `CHUNITHM Rating 15.15` 同样改为纯文字。名字保持完整显示（舞萌名 23 号，中二名 20 号）。
- **个人信息卡片留白**：`OverviewBoard.RowHeight` 回到 158 以保证中卡/列表完整显示；个人名片内部改用更饱满的默认排版（舞萌头像 116、段位/阶级原图标 70、星标 62；中二头像 108、原 CLASS 勋章 80、OVER POWER 23 号、四列统计更紧凑）。默认大卡内文字与图标填满后，舞萌/中二个人信息卡片底部空余从约 60–70px 降到约 15–25px；中二成绩统计与 Rating 构成的底部标签完整显示，不再裁切。截图 `overview-board.jpg`、`chuni-overview-board.jpg`。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.16.11.0。更新后应用保持打开，当前在概览页。

## 0.16.8.0

- 全部成绩排序去掉「曲名 A → Z」，保留：单曲 Rating 从高到低（默认）、达成率 / 分数从高到低、定数从高到低、难度从高到低。UIA 展开排序下拉实测仅这四项（无 A → Z）。截图 `scores-sort.jpg`。
- 安装更新后应用保持打开，当前停留在全部成绩页；释放后不再自动关闭。

## 0.16.7.0 这轮改动（启动淡出、卡片默认尺寸收紧、阶级、全部成绩排序）

- **启动加载淡出**：`MainWindow.OnStartupCompleted` 不再直接隐藏 `StartupSplash`，而是先显示并构建主页面，再对加载遮罩做 340ms `CubicEase(EaseOut)` 的 `Opacity 1→0` Storyboard 淡出，完成后才 `Visibility=Collapsed` 并恢复；淡出期间不再拦截输入（`IsHitTestVisible=false`），内容在遮罩下交叉淡入。
- **卡片默认尺寸收紧**：`OverviewBoard.RowHeight` 从 186 收紧为 158（大卡总高 2×158+12=328），同时放大个人名片内容填充空间：头像 74→104、名字/称号字号提升、舞萌段位与阶级图标高度 46→60、星标 54；中二 CLASS 原图标放大（底条 48、勋章 80）、OVER POWER 数值 22。默认布局下个人名片/成绩统计/Rating 构成等卡片底部不再有大块空位；中二 Rating 构成改为 StackPanel 自动高度，修复底部「30 首 / 20 首 / 10 首」被裁切的问题。截图 `overview-board.jpg`、`chuni-overview-board.jpg`。
- **「友人对战段位」改名「阶级」**：舞萌名片标签改为「阶级」，段位图标 UIA 名称同步为 `阶级 A5`。
- **全部成绩页面排序**：搜索栏右侧新增 `成绩排序方式` 下拉框（UIA 可读），可选：单曲 Rating 从高到低（默认）、达成率 / 分数从高到低、定数从高到低、难度从高到低、曲名 A → Z。切换后立即重排当前过滤结果（示例：选择曲名 A → Z 后 footer 变为「当前排序：曲名 A → Z；…」），搜索与排序可叠加；中二使用分数/单曲 Rating。截图 `scores-sort.jpg`。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.16.7.0。

## 0.16.4.0 这轮改动（改用游戏实际段位/CLASS 图标，不再重绘）

- 纠正 0.16.2 的自绘徽章：`RankBadgeUi` 现在只加载**游戏原始图标资源**，不再用 XAML 形状重绘。
- 素材来源：落雪查分器前端公开仓库 `Lxns-Network/maimai-prober-frontend` 的 `public/assets/maimai/course_rank/*.webp`（24 个段位，0=初学者、8=八段…）、`public/assets/maimai/class_rank/*.webp`（26 个友人对战段位，0=B5、5=A5、25=LEGEND）、`public/assets/chunithm/class_emblem/base/*.webp` 与 `medal/*.webp`（各 1–6）。全部无损转为 PNG 并随包内置在 `src/MaiBoard.App/Assets/Rank/`（共 62 张、约 2.6MB）：`maimai_course/0..23.png`、`maimai_class/0..25.png`、`chuni_emblem/base_1..6.png`、`medal_1..6.png`。
- 舞萌概览：玩家名片段位直接显示 game 的 `course_rank/8.png`（八段绶带），友人对战段位显示 `class_rank/5.png`（A5 奖章），搭档觉醒仍为金色星标 ×194；实测 UIA 名称为「段位 八段」「友人对战段位 A5」，画面与游戏原图标一致。
- 中二概览：CLASS 段位使用游戏原 `class_emblem/medal/4.png`（或 base/medal 叠放）实际图标，不再使用自绘奖章；当前账号 base=0、medal=4 显示实际 IV 勋章。截图 `overview-board.jpg`、`chuni-overview-board.jpg`。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.16.4.0。

## 0.16.3.0 这轮改动（重新排查不存在的接口并删除对应页面/卡片）

### 接口排查结果

依据：本机后端日志（所有 OAuth 上游请求与失败记录）+ lxns OAuth/舞萌/中二 API 文档（`https://maimai.lxns.net/docs/api/oauth`、`/docs/api/maimai`、`/docs/api/chunithm`）+ 实际本地后端调用。

| 接口 | 结果 | 处理 |
|---|---|---|
| OAuth token 端点（authorize/exchange/refresh）与 `GET /api/v0/user/profile` | 存在且登录正常 | 保留 |
| `GET /api/v0/user/maimai/player`、`/player/bests`、`/player/scores`、`/player/heatmap`、`/player/score/history` | 存在，日志显示成功返回 | 保留（概览、Best 15/35、全部成绩、趋势、上传热力、单曲聚焦等） |
| `GET /api/v0/user/chunithm/player`、`/player/bests`、`/player/scores`、`/player/heatmap`、`/player/score/history` | 存在，日志显示成功返回 | 保留（Best 30/New 20、全部成绩、趋势、上传热力、单曲聚焦等） |
| `GET /api/v0/user/maimai/player/{trophies,icons,plates,frames}` | 存在，均成功 | 保留 |
| `GET /api/v0/user/chunithm/player/{trophies,icons,plates,characters}` | 存在，均成功 | 保留 |
| `GET /api/v0/user/friends` | **不存在**，上游返回 404；OAuth 文档无好友 API | 删除「好友」页面与导航项（`FriendsPage.xaml/.cs` 删除；两个游戏导航移除「好友」） |
| `GET /api/v0/user/friends/{game}/score/ranking` | **不存在**，上游返回 404 | 随好友页一起删除，不再请求 |
| `GET /api/v0/user/maimai/player/characters` | **不存在**（舞萌收藏品仅 trophy/icon/plate/frame；上游 500） | 从舞萌收藏品类型中删除「角色」，不再请求；后端在调用上游前拒绝该组合 |
| `GET /api/v0/user/chunithm/player/frames` | **不存在**（中二收藏品仅 trophy/icon/plate/character；上游 500） | 中二收藏品类型不含「头像框」，不再请求；后端在调用上游前拒绝该组合 |

结论：之前日志里的上游失败只有 `friends/ranking`（404）与两类不存在的收藏品（500）；其余已接入接口均成功。后端好友路由现在返回 501 仅作诊断兼容，应用已无任何页面调用；后端 `GetCollectionsAsync` 按游戏限制合法类型，非法组合返回 400 且不访问上游。

### 删除内容

- 删除好友页面 `FriendsPage.xaml`、`FriendsPage.xaml.cs`；舞萌/中二侧栏都移除「好友」；导航映射与主题刷新标签不再包含 `friends`。
- 舞萌收藏品类型移除「角色」，现在只有 称号 / 头像 / 名牌 / 头像框（共 306 件，过滤随机 2 件后头像框 107 件、分类无「随机」）；中二为 称号 / 地图头像 / 名牌 / 角色（共 178 件，无头像框）。
- 实测：侧栏无「好友」；舞萌收藏品类型下拉仅有 名牌/头像/头像框/称号；中二仅有 名牌/地图头像/称号/角色；舞萌头像框分类列表无「随机」。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425（新增验证不支持的 game/type 组合在访问上游前被 400 拒绝）。

## 0.16.2.0 这轮改动（资料/概览/收藏品/主题色/好友诊断等）

- **用户与凭据**：页面标题改为「用户与凭据」，说明改为「登录后同步玩家数据。」；移除「已授权：…」行与已登录账号下方的描述；已登录卡片左下角新增「同步间隔」数字输入（1–1440 分钟，默认 30，SpinButton + 可直接输入），保存到 LocalSettings `SyncIntervalMinutes`；主窗每 30 秒检查一次，到期且已登录时自动调用 `LoadOAuthDataAsync` 同步玩家数据与小组件。实测 UIA 输入 5→30 正常；截图 `account.jpg`。
- **概览精简与合并**：
  - 舞萌/中二概览去掉标题下方描述。
  - 玩家名片不再重复显示 AP/FC 统计；舞萌名片移除 AP/FC/搭档觉醒三格，改为展示「段位」「友人对战段位」「搭档觉醒」三个徽章；RATING 以金色胶囊徽章显示在玩家名称右侧（`DX Rating 14162`）；称号仍无背景并左对齐。
  - 段位/友人对战段位/搭档觉醒改为图片化徽章控件（`Controls/RankBadgeUi.cs`）：红色金边「八段」绶带、粉金 A5 奖章、金色星标 ×194；中二 CLASS 段位也改为蓝金奖章（显示 CLASS 基础值与勋章数）。`SongCatalog.GetClassRankName` 补齐友人对战阶级映射：0=B5…5=A5…24=SSS1、25=LEGEND（用户账号 class_rank=5 → A5，与截图一致）。
  - 中二 RATING 卡片与玩家名片合并：名片内显示 CHUNITHM Rating 金色徽章（名称右侧）、OVER POWER 数值/进度条、Best 30/New 20 平均、CLASS 段位徽章、等级/角色等级/总游玩；独立的 CHUNITHM Rating 卡片移除；成绩总数从名片移除（避免与成绩统计重复）。
  - 舞萌「AP / FC」卡片改名为「成绩统计」并去掉描述，展示 AP/AP+、FC 谱面、成绩总数（不再重复搭档觉醒）；中二「AJ / FC 摘要」改名为「成绩统计」并去掉描述，保留 AJC/AJ/FC/Full Chain 与 FC 合计/成绩总数。截图 `overview-board.jpg`、`chuni-overview-board.jpg`。
- **成绩页面**：Best 15 / Best 35 描述后半句改为「按贡献的 DX RATING 从高到低」；成绩卡片右侧 `SSS+`、`DX 306` 徽章与 `DX RATING` 说明放在同一行（`App.xaml` BestScoreCardTemplate）。截图 `best15.jpg`。
- **上传热力**：去掉标题下方描述和底部提示（`HeatmapPage.xaml/.cs`）。
- **收藏品**：过滤 genre 为「随机/random/ランダム」的收藏品，不显示其分类也不显示这些条目（舞萌名牌/头像框中各 2 条随机项）；称号普通品质改为较暗中性灰，银色改为高对比多段金属渐变（Maimai/Chuni 均调整）；中二移除「头像框」类型并停止请求 frames，类型选项变为 称号/地图头像/名牌/角色，中二 icons 标签改为「地图头像」。截图 `collections-maimai.jpg`、`collections-chuni.jpg`。
- **设置**：去掉「开机自启」下方的说明文字（`StartupHint` 移除）。
- **应用主题色跟随 Windows**：`ThemeService` 读取 `UISettings` 的 `AccentColor` 与 `AccentLight1/AccentDark1`，更新 `AppAccentBrush/AppAccentSoftBrush/AppAccentTextBrush/AppHeroWashBrush/AppHeroOverlayBrush` 并监听 `ColorValuesChanged`（非跟随系统主题时也刷新强调色）；主窗导航选中条、头像底、徽章、最佳成绩卡片等固定橙色改为 ThemeResource/ThemeService 强调色。实测当前 Windows 强调色为紫色时应用导航/徽章/成绩页强调色同步为紫色。截图 `best15.jpg`。
- **好友页面诊断**：lxns OAuth 文档只提供 user profile/token 与各游戏个人 API，没有好友接口；本机后端日志显示 `GET api/v0/user/friends` 返回 404，因此不是本账号没有好友，也不是本应用接口报错，而是上游 OAuth API 未提供该接口。后端 `OAuthDataService` 不再把 404 吞成空好友列表，而是返回 501 `oauth_friends_unavailable` 并附带明确说明；`FriendsPage` 显示「好友接口不可用 / 好友排行接口不可用」及原因。截图 `friends-unavailable.jpg`。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425（更新了阶级名称与好友 404 的测试预期）；最终安装 0.16.2.0。

## 0.15.15.0 这轮改动（添加按钮与完成并排、拖动提示置于按钮上方）

- 概览页右上角重排：舞萌/中二概览的自定义工具区现在位于标题右侧——第一行右对齐显示 `可拖动调整位置` 提示；第二行横向并排 `添加`（左）和 `自定义/完成`（右）。不再在概览内容区单独占一行显示提示或添加按钮。
- `OverviewBoard` 内部旧工具栏移除；`添加` 按钮改由页面标题区承载并调用 `Board.ToggleAddPicker()`；进入/退出自定义时同步切换提示与添加按钮的可见性，添加预览条仍在卡片上方展开。
- 实测：自定义模式下 UIA 几何为提示 `rect=(2664,543,150x29)`、`添加` `rect=(2601,581,101x58)`、`完成` `rect=(2714,581,101x58)`——提示在按钮上方，添加在完成左侧且同一水平行；点击 `添加` 可正常展开卡片预览条并移除/添加卡片；中二概览同样生效。截图：[overview-customize-mode.jpg](screenshots/overview-customize-mode.jpg)、[chuni-customize-mode.jpg](screenshots/chuni-customize-mode.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.15.15.0。

## 0.15.14.0 这轮改动（拖动卡片跟手/更宽容的落点 + 调整大小动画）

- **拖动卡片位置**：卡片被拖动时通过 `CompositeTransform` 实时跟随指针移动（半透明），目标卡片保持橙色描边；落点命中判定增加半格间距容差，避免拖到卡片间隙时丢失目标；拖到卡片区域下方的空白处会移动到末尾。`OnCardPointerReleased` 在释放点重新命中目标，保证快速拖动也能正确重排。CUA 实测：DX Rating 拖到玩家名片上成功交换顺序，再从玩家名片内容区拖回恢复默认顺序。
- **调整大小动画**：每次跨档实时重排时，`LayoutCards(animate:true)` 记录所有卡片旧/新矩形，给发生位移或尺寸变化的卡片启动 280ms `CubicEase(EaseOut)` 的 `Storyboard`，同时动画 `CompositeTransform` 的 `TranslateX/TranslateY`（位置平滑让位）与 `ScaleX/ScaleY`（尺寸从旧比例平滑过渡到 1）；仍保留拖动过程中的实时分档吸附。实测采样：DX Rating 变大动画中 `ScaleY` 依次 0.901 → 0.959 → 0.991 → 1.000（80/120/160/200ms），相邻卡片 `TranslateX` 依次 99.4 → 41.1 → 8.6 → 0；临时诊断日志已删除。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.15.14.0。

## 0.15.11.0 这轮改动（拖拽时实时吸附缩放 + 成绩卡片 % 与 DX 互换）

- **实时分档缩放**：`OverviewBoard` 把布局拆成 `LayoutCards()`，缩放拖动中按光标屏幕位移换算 DIP 并实时吸附到小/中/大档位；一旦跨档，**在拖动过程中**直接更新现有卡片 wrapper 的 `Grid.Row/Column/RowSpan/ColumnSpan` 并重新排布其他卡片，不销毁/重建卡片，因此被拖动的卡片实时变大变小、其他卡片实时让位，指针捕获仍保持在原手柄上，松手后保存布局。无级缩放仍禁用，只有三档离散尺寸。
  - CUA 实测（按下手柄保持不放）：把 DX Rating 从大(2×2)向上拖约 190 物理像素，**鼠标仍按住时**截图已显示它实时缩为中(2×1)且卡片橙色高亮、下方 AP/C 与右侧 Best 15 已即时重排；松手后保持中档。此前向下拖则实时从大→中/大档位变化。
- **成绩卡片 DX 评分与 % 位置/样式互换**：舞萌 Best 15 / Best 35 / Selection 10 成绩行右侧改为——上方大号加粗、按达成率着色的 **`100.6817%`**（主信息）；下方小号次要色 **`DX 306`**（次信息）；左侧曲目副标题去掉重复的百分比，只保留难度/等级/FC 标签。中二成绩卡片不变。截图：[overview-score-swap.jpg](screenshots/overview-score-swap.jpg)、[overview-board.jpg](screenshots/overview-board.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；最终安装 0.15.11.0。测试拖动使用 CUA（窗口定向手势对 WinUI 无效后改用 CUA 系统输入；测试后未保持额外窗口改动）。

## 0.15.10.0 这轮改动（称号对齐、添加预览、手型拖动、边缘拖拽分档缩放）

- **称号位置修正**：玩家名片里的称号 TextBlock 设为 `HorizontalAlignment=Left`，现在与玩家名左对齐（之前受 MaxWidth 影响在列内居中显得歪）；称号仍无背景胶囊。
- **顶部工具栏与「添加」预览**：自定义模式下每张卡片角落的「上移/下移/大小/隐藏」按钮和每卡「自定义模式 · 可拖动」文字全部去掉；顶部只保留左侧提示 `可拖动调整位置` 与右侧 `添加` 按钮（UIA 名称 `添加卡片`）。点 `添加` 后在卡片上方展开横向可滚动的预览条：**显示全部可用卡片的真实缩小预览**，已显示的卡片带橙色描边与 `✓ 已添加`（点击移除），未显示的为 `＋ 添加`（点击添加）；支持反复切换。移除后网格自动回填；全部隐藏时显示引导文案。截图：[overview-customize-mode.jpg](screenshots/overview-customize-mode.jpg)、[overview-add-previews.jpg](screenshots/overview-add-previews.jpg)、[overview-preview-removed.jpg](screenshots/overview-preview-removed.jpg)。
- **手型抓取光标**：自定义模式下卡片改为统一的可命中表面（内容层不再抢占命中测试），指针移到卡片上及拖动时切换为手型抓取光标（`ProtectedCursor=Hand` + Win32 `SetCursor(IDC_HAND)`；实测悬停 DX Rating 卡片时 `GetCursorInfo` 句柄为 `IDC_HAND` 65567，侧栏为箭头）。移动位置不再依赖角落按钮：直接按住卡片拖到另一张卡片上放下即可重排（指针捕获 + 释放点命中检测 + 橙色描边提示目标；实测把 DX Rating 拖到玩家名片上后两卡交换位置与尺寸档位，再拖回恢复）。
- **边缘/角落拖拽分档缩放**：去掉大小按钮，改为卡片右边缘（`SizeWE`）、下边缘（`SizeNS`）、右下角（`NWSE`）三个拖拽手柄（仅显示一个小 ◢ 角标，非按钮）；按住拖动时只高亮边框，松手时按格宽/行高吸附到预设档位——宽 1 列×高 1 行=小，宽 2 列×高 1 行=中，宽 2 列×高 2 行=大；不做无级连续缩放。实测拖右下角向下约 180 物理像素从「中」吸附为「大」（2×2），再拖回「中」；拖右边缘向右从「小」吸附回「中」。
- 卡片顺序/显隐/尺寸仍按游戏保存到 LocalSettings；正常模式卡片内容（好友码眼睛按钮、内部滚动列表）保持可交互。截图：[overview-board.jpg](screenshots/overview-board.jpg)、[overview-scroll.jpg](screenshots/overview-scroll.jpg)、[chuni-overview-board.jpg](screenshots/chuni-overview-board.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.15.3.0 这轮改动（概览改为小组件式卡片面板 + 原地自定义模式 + 好友码隐藏图标）

- **卡片为单位**：概览不再是按信息字段拆开的面板，而是类似 Windows 小组件的卡片面板（`Controls/OverviewBoard`）：响应式 4 列（窄窗口 2 列）网格，卡片支持 **小 / 中 / 大** 三档（1×1、2×1、2×2 单元格，行高 186）；长列表卡片内部使用 `ScrollViewer` 滚动，不再有翻页按钮。
  - 舞萌卡片：`玩家名片`（大）、`DX Rating`（中）、`AP / FC 统计`（中）、`Best 15`（大，滚动 15 首）、`Best 35`（大，滚动 35 首）、`Selection 10`（大，滚动候选）。
  - 中二卡片：`中二玩家名片`（大）、`CHUNITHM Rating`（中）、`AJ / FC 摘要`（中）、`Rating 构成`（中）、`Best 30`（大，滚动 30 首）、`New 20`（大，滚动 20 首）、`Selection 10`（大，滚动候选）。
- **点击右上角「自定义」进入原地自定义模式**：按钮变为「完成」，网格内显示全部卡片（已隐藏卡片变暗）；每张卡片右上角提供 `↑` / `↓` 移动位置、`小/中/大` 调整大小、眼睛图标切换显示/隐藏；卡片本身还可拖动重排（`CanDrag/AllowDrop`，顶部提示「自定义模式 · 可拖动」）。再次点同一按钮退出并保存；布局按游戏保存为 LocalSettings `OverviewLayout_maimai` / `OverviewLayout_chunithm`，重启保留。所有卡片都隐藏时显示空态提示。实测隐藏 `AP / FC 统计` 后网格自动回填；恢复显示、`DX Rating` 中→大→小→中循环、上移/下移换位均正常；隐藏 `Selection 10` 后关闭应用重启仍保持隐藏，再恢复默认。
- **好友码隐藏/显示图标**：舞萌玩家名片的「好友码」行右侧新增眼睛图标按钮（`隐藏好友码` / `显示好友码`，FontIcon `E7B3`/`ED1A`），点一下变为 `•••• •••• •••• ••••`，再点恢复；状态保存到 LocalSettings `FriendCodeHidden`。称号仍保持透明背景，无深色胶囊底。
- 截图：[小组件式概览（舞萌）](screenshots/overview-board.jpg)、[自定义模式](screenshots/overview-customize-mode.jpg)、[隐藏卡片后的回填](screenshots/overview-board-hidden.jpg)、[中二概览](screenshots/chuni-overview-board.jpg)、[Best 15 卡片内部滚动到底](screenshots/overview-scroll.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；内置服务自动启动/登录态延续正常。

## 0.14.2.0 这轮改动（去称号背景 + 概览卡片自定义）

- **称号背景去掉**：舞萌概览与中二概览玩家名称下方的称号现在直接以透明背景彩色文字显示，不再有 `#CC1A1F2B` 深色胶囊底/内边距；称号色笔刷保留。截图：[overview-customize.jpg](screenshots/overview-customize.jpg)、[chuni-overview-clean.jpg](screenshots/chuni-overview-clean.jpg)。
- **概览右上角「自定义」按钮**：舞萌概览与中二概览标题行右侧新增 `自定义` 按钮（UIA 名称 `自定义概览卡片`），点击打开 `自定义概览` 对话框，勾选需要显示的信息卡片后点「完成」；选择按游戏分别保存到应用 LocalSettings，重启后保留。
  - 舞萌卡片：`玩家资料（头像、昵称、称号、同步时间）`、`好友码`、`段位`、`AP / FC / 搭档觉醒`、`DX Rating 与 Best 15 / Best 35 概览`。
  - 中二卡片：`玩家资料`、`等级与角色等级`、`总游玩与成绩总数`、`CHUNITHM Rating（含 OVER POWER、CLASS 勋章）`、`Rating 构成（Best 30 / New 20 / Selection 10）`、`AJ / FC 摘要`。
  - 隐藏左侧全部分组的卡片时自动收起左列；所有卡片都取消时显示「未选择要显示的卡片」空态提示。实测隐藏舞萌「好友码」「段位」后布局正常、重启后仍保持隐藏；再恢复默认全部显示。截图：[overview-customize-dialog.jpg](screenshots/overview-customize-dialog.jpg)、[overview-customize-applied.jpg](screenshots/overview-customize-applied.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；应用自动拉起内置服务与登录态保持正常。

## 0.14.1.0 这轮改动（启动加载画面，隐藏启动状态闪烁）

- 原因：主窗构造时 `App.IsAuthenticated` 还是 false，先按未登录构建导航并进入 AccountPage；`InitializeAsync` 随后把登录态/数据分两次写入并触发 `OnAuthStateChanged`，所以会看到“未登录 → 账户数据 → 完整页面”的多次跳变。
- 修复：新增 `App.IsInitializing` 启动门；主窗构造时若正在初始化，只显示 `StartupSplash` 深色遮罩（`#202020` + 居中透明白猫图标），隐藏 `NavigationView`，**不创建任何 Account/Overview 页面**；初始化期间忽略 `OnDataChanged/OnAuthStateChanged`；等内置后端启动、OAuth 状态检查、首份快照加载全部完成后，`App` 在 `finally` 调用 `MainWindow.OnStartupCompleted()` 一次性隐藏遮罩、构建导航并进入最终页面（已登录直达概览，未登录只显示一次账号页）。
- 原生 MSIX SplashScreen 资源 `Assets\SplashScreen.scale-200.png` 同步改为纯深色 `#202020` + 居中白猫，衔接窗口内的扩展加载遮罩（不再有旧的 MaiBoard 文字底图）。
- 实测 0.14.1.0 启动序列截图：连续截帧 2–5 为深色加载画面（仅居中白猫），第 6 帧起直接为已登录的概览/真实数据，中间没有 AccountPage、未登录或半成品数据页：[startup-splash.jpg](screenshots/startup-splash.jpg)、[startup-sequence.jpg](screenshots/startup-sequence.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.14.0.0 这轮改动（内置服务生命周期、托盘、关闭行为、开机自启）

- **服务内置并随应用启停**：后端以 self-contained single-file 发布为 `Backend\MaiBoard.Backend.exe` 并打进 MSIX（`build.ps1` 每次自动发布）。应用启动时 `LocalBackendHost` 自动拉起服务（`/health` 带 PID，18 秒超时）；关闭应用时同步终止服务。服务进程挂在 Windows Job Object（`KILL_ON_JOB_CLOSE`）上，应用崩溃/被强杀时服务也会被系统回收，避免只遗留服务进程。单实例互斥体：重复启动只唤起已有窗口。服务仍监听 `127.0.0.1:5188`，不再需要预先手动启动。
- **延续登录态**：OAuth token 文件改存 `%LOCALAPPDATA%\Packages\MaiBoard.Prototype_...\LocalState\oauth-tokens.bin`（仍为当前用户 DPAPI 加密，更新应用保留）；已把原来 `.tools\backend-run\oauth-tokens.bin` 的登录态迁移复制到 LocalState，并保留 `%LOCALAPPDATA%\MaiBoard\oauth-tokens.bin` 的自动迁移候选。实测冷启动（无任何后端进程）后应用自动拉起内置服务，`/api/oauth/status` 为 `authenticated=True`，主窗直接显示真实玩家数据，无需重新登录。
- **设置页「启动与关闭」**：
  - `开机自启` ToggleSwitch：使用 MSIX `uap5:StartupTask`（TaskId `MaiBoardStartup`，manifest 仅登记 `MaiBoard.exe`），**不登记任何服务/后端启动项**；开机只启动应用，由应用自行拉起内置服务。实测打开/关闭开关，UIA TogglePattern 状态与系统 StartupTask 状态一致；注册表 Run 项无 MaiBoard 残留。
  - `关闭主窗口时`：`关闭应用`（默认） / `隐藏到托盘`。关闭应用会同时终止后端；隐藏到托盘时应用与后端保留，托盘可再打开或退出。
- **托盘与右键菜单**：原生 Win32 通知区图标（使用 `Assets\AppMark.ico`，透明猫）；右键菜单三项：**个人主页、设置、退出**。实测：点击关闭按钮（隐藏到托盘设置）后窗口隐藏、应用和后端仍运行；托盘菜单可唤起概览（个人主页）与设置页；`退出` 后应用与后端均退出。应用被强杀测试中，仅结束 `MaiBoard.exe`，`MaiBoard.Backend.exe` 随即被 Job Object 回收，`/health` 不可达。截图：[settings-shell.jpg](screenshots/settings-shell.jpg)、[tray-menu.png](screenshots/tray-menu.png)。
- **验证**：Release 0 警告 0 错误；Core 57/57；后端 425/425；安装后冷启动自动拉起内置服务且保留登录态；退出、隐藏到托盘、托盘菜单、开机自启开关、强杀回收均实机验证。MSIX 因内置自包含后端增大到约 59.7 MB。

## 0.13.2.0 这轮改动（回退小组件图标误改 + 修复任务栏图标纯色底板）

- **回退 0.13.1 的小组件图标改动**：用户指出“纯色背景”指的不是小组件游戏图标。已恢复 `ProviderAssets/Widgets/Game_MaimaiDX.png` 与 `Game_Chunithm.png` 为官方国服圆形图标（从华立官网 apple-touch-icon 重新下载并缩到 64×64；舞萌蓝白猫环、中二黄蓝企鹅）。截图：[icons-game-rollback.jpg](screenshots/icons-game-rollback.jpg)。
- **真正问题：任务栏/开始菜单的纯色底板**。应用图标 PNG 本身是透明的，但 MSIX 缺少 Windows 11 任务栏/开始菜单需要的 **target-size unplated** 图标变体，系统回退到 plated 图标并画上系统强调色方形底板（用户截图里的紫色方块）。
- **修复**：从透明 `Square44x44Logo.scale-200.png` 生成 `Square44x44Logo.targetsize-{16,24,32,48,256}_altform-unplated.png` 与 `..._altform-lightunplated.png` 共 10 个透明 PNG；`resources.pri` 已确认包含全部 10 项，安装包 `Assets` 也已包含；应用图标保持透明。预览：[icons-unplated.jpg](screenshots/icons-unplated.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；安装 0.13.2.0 后 `Get-StartApps` 仍为 `Flex 查分板`。

## 0.13.1.0 这轮改动（透明背景图标）

- 用户反馈图标变成纯色背景。核对发现应用图标（AppMark、Square150/44、StoreLogo、LockScreen、B15_Icon）本来就是透明底；**真正带纯色/彩色圆形底的是小组件用的游戏图标** `ProviderAssets/Widgets/Game_MaimaiDX.png`（蓝白圆环底）与 `Game_Chunithm.png`（黄蓝圆底）。
- 重新生成透明背景版本：舞萌保留白猫头像（透明底，无蓝白圆环），中二保留企鹅（透明底，去除黄蓝圆形底与背景）；`ProviderAssets/Widgets/Icon_MaiBoard_*.png` 这些未使用且带深色圆角方块底的旧图标已删除。应用图标未改动，继续透明。
- 像素核对（RGBA）：`Game_MaimaiDX.png` 64×64，alpha=0 占 63.0%、四角 alpha 全 0；`Game_Chunithm.png` 64×64，alpha=0 占 55.4%、四角 alpha 全 0；AppMark/Square150/Square44/StoreLogo/B15_Icon 四角 alpha 全 0。预览：[icons-transparent.jpg](screenshots/icons-transparent.jpg)。
- 实机 0.13.1.0：主窗标题栏白猫透明显示；WidgetBoard 各卡片标题前的猫/企鹅图标不再带圆形纯色底。截图：[widgets-transparent-icons.jpg](screenshots/widgets-transparent-icons.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.13.0.0 这轮改动（舞萌去掉阶级；移除最近游玩；名称改回 Flex 查分板 / Flex Scoreboard）

- **舞萌阶级移除**：`阶级` 是中二节奏的 CLASS 系统，舞萌没有。主窗舞萌概览删除「阶级 / Class N」卡片，只保留 `段位` 与 `段位 · Rank N`；舞萌玩家名片小组件删除 `阶级` 列，保留 `段位 / 搭档觉醒`；`WidgetRegistry`/manifest 的舞萌玩家名片描述去掉阶级。中二概览/中二玩家名片的 `CLASS 勋章`、`等级`、`OP` 保留。全 app 源码检索不再有舞萌阶级展示；截图：[overview-clean.jpg](screenshots/overview-clean.jpg)、[chuni-overview-clean.jpg](screenshots/chuni-overview-clean.jpg)、[widgets-clean.jpg](screenshots/widgets-clean.jpg)。
- **最近游玩移除**：实测lxns OAuth 用户端点 `/api/v0/user/maimai/player/recents`、`/api/v0/user/chunithm/player/recents` 均返回 404；`/player/scores` 是各谱面最高分而非最近游玩记录，不能拿来冒充最近游玩。已移除：主窗两游戏侧栏「最近游玩」入口与舞萌 `RecentPage`、中二 `RenderRecent` 列表；两游戏概览的最近游玩卡片；设置页「舞萌 DX 最近游玩数量」整卡与相关代码；`MaiBoard_Recent` / `MaiBoard_ChuniRecent` 两张小组件（manifest 与 registry 均移除，实际 WidgetBoard 已不再出现）；OAuth 快照不再从最高分推导 `Recents`（真实刷新后状态 `recents=0`），警告文案去掉最近游玩。
- **单曲聚焦不再依赖伪最近记录（0.20 起已由手动选择取代）**：OAuth 快照的 `FeaturedSongProgress` 改选 Rating 最高的 Best 15[0]（中二 Best 30[0]，回退 Best 35/New 20）；页面/小组件标签由「最近游玩单曲」改为「最高分曲目」，仍展示该曲上传历史。
- **名称回退**：中文 **Flex 查分板**、英文 **Flex Scoreboard**；`AppBrand`、双语 resw、manifest DisplayName、开始菜单、标题栏、设置页关于、小组件标题/页脚/错误提示同步改回。`makepri dump` 核对双语值 `Flex 查分板` / `Flex Scoreboard`；`Get-StartApps` 显示 `Flex 查分板`。包名/Widget Id 等技术标识仍为 MaiBoard。
- **验证**：Release 0 警告 0 错误；Core 57/57；后端 425/425；卡片探针 16 定义 / 817 次分页构建 / 21,077 项检查全过；真实账号刷新后 `mai recents=0`、`chuni recents=0`，单曲聚焦选中最高分曲目；WidgetBoard 无「最近游玩」卡片、舞萌玩家名片无阶级、中二名片保留 CLASS。截图：[widgets-clean.jpg](screenshots/widgets-clean.jpg)、[settings.jpg](screenshots/settings.jpg)。

## 0.12.2.0 这轮改动（小组件翻页键改为极简 `‹ 1/3 ›`）

- 用户选择方案一：小组件多页时底部只显示 `‹`、`1/3`、`›` 三个小控件；中间页码是禁用的 `Action.Execute`（`verb=page:indicator`，不会触发翻页），箭头在首页/末页禁用淡出。单页卡片完全不渲染 `actions`，因此没有翻页键。
- Windows 11 小组件基于 Adaptive Cards，没有滚轮事件/可滚动容器，无法做卡片内滚轮；此方案只使用 `Action.Execute`，真实小组件宿主已验证。
- **真实宿主验证（0.12.2.0）**：WidgetBoard 中所有多页卡片显示 `‹ 1/3 ›` / `‹ 1/8 ›` / `‹ 1/17 ›` 等紧凑行（箭头约 45px 宽、页码约 72px 宽）；单页的「玩家名片」卡片没有任何翻页键。通过 UIA InvokePattern 点击 Best 35 的 `›`，页码从 `1/3` 变为 `2/3`；再点 `‹` 回到 `1/3`。截图：[widgets-compact-pager.jpg](screenshots/widgets-compact-pager.jpg)。
- 卡片探针：18 定义 / 946 次分页构建 / 24,143 项检查全过（含单页无 actions、多页恰好三个控件、页码与禁用状态、箭头 verb 检查）；Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.12.0.0 这轮改动（去除“纯”等不明确描述 + 更名 Flex 音游查分板）

- **AJ / FC 文案**：中二概览卡片的 `FC（纯）` 改为 `FC`；AJ / FC 详情页的 `FC（纯 Full Combo）` 改为 `FC`。保留 `AJC · All Justice Critical`、`AJ · All Justice`、`FC`、`Full Chain` 及 `FC 合计（AJC + AJ + FC）` 的明确口径；全应用源码检索 `纯` 已无残留，其它页面也没有“纯 FC / 纯 Full Combo”这类不明确写法。截图：[chuni-overview-ajfc.jpg](screenshots/chuni-overview-ajfc.jpg)。
- **应用更名**：中文显示名 **Flex 音游查分板**，英文显示名 **Flex Rhythm Dashboard**。
  - `Package.appxmanifest` 的 Properties / Application DisplayName 改为 `ms-resource:AppDisplayName`，新增 `Strings/zh-CN/Resources.resw` 与 `Strings/en-US/Resources.resw`（AppDisplayName/AppDescription 双语）；`resources.pri` 已核对同时包含 `Flex 音游查分板` 与 `Flex Rhythm Dashboard`；`Get-StartApps` 本机（中文）显示 `Flex 音游查分板`。
  - 主窗标题栏/窗口标题、设置页关于卡片使用 `Services/AppBrand.Name`（当前 UI 文化为 en 时输出 `Flex Rhythm Dashboard`，否则 `Flex 音游查分板`）；错误提示、小组件标题/页脚/未登录占位卡同步改为新中文名。包名、可执行文件名、Widget Definition Id、命名空间仍保持 `MaiBoard` 技术兼容。截图：[settings.jpg](screenshots/settings.jpg)。
  - 注意：lxns开发者面板里已登记的 OAuth 应用名仍是「Flex 查分板」，授权页显示的是lxns侧应用名；如需一致，请在lxns开发者面板把该 OAuth 应用改名为 Flex 音游查分板（本地代码无法改远端应用名）。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425；实机 0.12.0.0 标题栏/设置页显示 `Flex 音游查分板`，中二概览与 AJ/FC 页只显示 `FC` 与 `FC 合计（AJC + AJ + FC）`。

## 0.11.6.0 这轮改动（收藏品筛选同排 + 跑马灯测量修正）

- **筛选栏改为同一行**：`收藏品类型`（132px）+ `称号稀有度/收藏品系列`（220px）+ 搜索框（最大 280px）放在同一个 Grid 行内，不再分成两行；状态文字仍在下方。截图：[collections-filters.jpg](screenshots/collections-filters.jpg)。
- **跑马灯不再误触发**：原实现用 `ActualWidth` 判定且依赖 `SizeChanged` 时旧宽度，并用手动 `Measure(infinity)` 探测自然宽度；结果一些能放下的短名称也被启动动画，且距离算得过长导致末尾空一大截。现改为把名称 `TextBlock` 放进横向 `StackPanel`（无约束测量），用其真实布局宽度 `ActualWidth` 与事件提供的 `_viewportWidth` 比较；只有 `natural - viewport > 1.5px` 才启动，距离严格等于该差值，动画末帧文字右缘与槽位右缘对齐；文本放得下时完全静止。`Loaded`/`SizeChanged`/`TextBlock.SizeChanged` 重新判定，`Unloaded` 停止。
- **实测 0.11.6.0**：中二名牌页 2 列下，「ノーマル」「チュウニペンギン」「Arcaea【1】」「Arcaea【3】」两张不同时刻截图对应名称区域像素差为 `None`（不滚动）；「プロジェクトセカイ カラフルステージ！ feat. 初音ミク【2】」滚动，12+ 帧拼图显示从开头到末尾来回；逐帧扫描名称亮像素：起始帧右缘约 x=715、末尾保持帧右缘 x=724（槽位右缘约 726），末尾无大空档。拼图：[collections-marquee-frames.jpg](screenshots/collections-marquee-frames.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.11.4.0 这轮改动（中二 SSS+ 与舞萌对齐）

- `GameColors.ChuniRankBrush` 的 SSS+ 改为与舞萌完全相同的渐变：`#FFF3A6 → #FFE95C → #FF9E4A → #FF8FD0 → #9ADFFF`（原先中二 SSS+ 是粉→黄→绿→青→紫的另一套彩虹）。
- 实机验证中二「全部成绩」搜索 `恋ひ恋ふ縁`：1,009,375 / 1,009,353 / 1,009,879 / 1,009,880 等 SSS+ 分数均显示与舞萌一致的金→橙→粉→青渐变；中二其余档位配色不变。截图：[chuni-sssp-ranks.jpg](screenshots/chuni-sssp-ranks.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.11.3.0 这轮改动（按游戏内评级分组的配色）

- 按用户说明重排评级色（舞萌、中二节奏同规则）：
  - **SSS+**：保持原渐变（舞萌金→橙→粉→青；中二彩虹）。
  - **SSS**：金→黄渐变（`#FFD700 → #FFE45C → #FFF176`）。
  - **SS+ / SS / S+ / S**：黄色 `#FFE066`。
  - **AAA / AA / A**：淡红偏粉 `#FFA0B8`。
  - **BBB / BB / B**：淡蓝 `#9AD4FF`。
  - **C**：淡蓝 `#B3E5FF`。
  - **D**：灰色 `#9AA3B2`。
- 实机 0.11.3.0 真实账号核对：舞萌 Best 15 的 SSS+（100.6817/100.7474%）金粉渐变、SSS（100.0015/100.1570% 等）金→黄渐变、SS+（99.8280/99.8202/99.5743%）与 S+（98.1056/98.3392%）均为黄色；中二 Best 30 的 1,007,511（SSS）金→黄、1,007,256/1,001,818（SS+）与 992,690/991,690（S+）黄色。截图：[舞萌 Best 15 上半](screenshots/best15-ranks.jpg)、[舞萌 Best 15 下半](screenshots/best15-ranks-lower.jpg)、[中二 Best 30](screenshots/chuni-best30-ranks.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.11.2.0 这轮改动（全分数段评级配色）

- 用户指出 Best 15 里 SS+/SS 等分数仍显示白色、并非所有分数段都映射到对应评级颜色。已将舞萌全部 14 档评级色补全为互不相同的颜色：
  - SSS+ 金→橙→粉→青渐变；SSS 金 `#FFD700`；SS+ 浅金 `#E8D060`；SS 银 `#D0D0D0`；S+ 银蓝 `#B8C4E0`；S 灰 `#A0A0A0`；AAA `#88AAFF`；AA `#6688EE`；A `#55AA66`；BBB/BB/B/C/D 为递进浅灰（`#B0B6C0/#9EA4AE/#8C929C/#7C828C/#6E7480`）。
- 中二全部档位：SSS+ 彩虹渐变、SSS 金、SS+/SS 浅金、S+/S 浅蓝、AAA 橙、AA 绿、A 蓝、BBB 紫、BB 红、B 浅蓝、C 绿、D 灰。
- 真实 Best 15 截图核对：`100.6817% / 100.7474%`（SSS+）为金→粉渐变；`100.0015% / 100.1691% / 100.1570%`（SSS）为金色；`99.8280% / 99.8202% / 99.5743%`（SS+）为浅金；`98.1056% / 98.3392%`（S+）为银蓝，不再是白色。截图：[Best 15 上半](screenshots/best15-ranks.jpg)、[Best 15 下半](screenshots/best15-ranks-lower.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.11.0.0 这轮改动（收藏品双选单：类型 + 稀有度/系列，多列与跑马灯）

- **两个独立下拉**：`收藏品类型`（称号/头像/名牌/头像框/角色）与 `称号稀有度` / `收藏品系列`（随类型切换）；切换类型只筛选已加载数据，不重新请求；分类选项为“全部…”+ 实际存在的值（带数量）。搜索框保留并叠加筛选。
- **称号按稀有度**：由 `color` 映射普通/铜/银/金/白金/彩虹/究极/特别/图片/其他；卡片徽章 `称号 · 稀有度`。普通称号无缩略图/占位/颜色圆点，名称直接金属色笔刷；仅 `color=image` 显示 trophy 横幅。
- **其它收藏品按系列**：后端 OAuth 收藏品接口补返回 `genre`（lxns真实数据：舞萌 icons/plates/frames 均带系列，如 `しゅわしゅわちほー2`、`イベントちほー`、`10周年記念ちほー2`、`実績`、`デフォルト`）；卡片徽章 `{类型} · {系列}`。**中二 icons/plates/characters 的上游 OAuth 响应只有 id/name，没有 genre，且目录接口对该 OAuth 令牌返回 404**，因此中二这些类型暂时统一显示 `· 其他`（不伪造系列）。
- **响应式多列**：`ItemsGrid` 按可用内容宽度切换列数：≥1220 → 3 列、≥820 → 2 列、否则 1 列；窗口大小变化保留筛选/搜索并重排。1280 截图实测 2 列，拉宽到 2900×1500 实测 3 列（`显示 80 / 共 133 件`，视口填充自动追加）；首屏 40 条、距底 ≤240px 每次追加 40 条直到全部（真实中二角色滚动验证 133/133）。
- **截断跑马灯**：新增 `Controls/MarqueeTextBlock.cs`：名称自然宽度超过卡片可视宽度时用 `Storyboard` 驱动 `TranslateTransform.X` 循环滚动（停 1s → 40px/s 单程最短 2s → 停 1s → 滚回 → 停 1s）；放得下则静止无动画；`Loaded/SizeChanged/Unloaded` 负责测量、重启与停止。实测「東方ダンマクカグラ ファンタジア・ロストちほー その2」在名牌 2 列卡片中截断并滚动（相隔 4 秒的两张截图文字位置不同）；分类/系列徽章过长用省略号防溢出。
- **真实操作验证**：类型=头像→系列选单 `全部系列`，2 列图标缩略图与 `头像 · しゅわしゅわちほー2` 等徽章；类型=名牌→系列 `イベントちほー (43)` 显示 40/43 两列；类型=角色（中二）→ `角色 · 其他` 2 列，拉宽后 3 列；类型=称号→稀有度选 `金 (1)` 显示 1/1 且仅金色称号、无图无颜色指示。截图：[双选单称号](screenshots/collections-maimai.jpg)、[头像系列](screenshots/collections-icons.jpg)、[名牌系列筛选](screenshots/collections-series.jpg)、[三列宽窗](screenshots/collections-3col.jpg)、[中二角色](screenshots/collections-chuni.jpg)、[称号金色筛选](screenshots/collections-trophy-gold.jpg)。
- **验证**：Release 0 警告 0 错误；Core 57/57；后端 425/425；后端新增 `genre` 字段后真实账号 maimai 图标 130 条均有系列。

## 0.10.0.0 这轮改动（收藏品分类缩略图、游戏内评级配色、设置精简）

- **收藏品页重写**：一次加载全部五类（称号/头像/名牌/头像框/角色；单个分类失败按空分类处理，仅 401/400 提示未登录）。每件收藏显示分类徽章；称号按颜色分类（金/银/彩虹/铜/普通/白金/究极/特别/图片/其他），筛选下拉为「全部」+ 实际存在的分类（带数量），支持搜索；`显示 N / 共 M 件`，初始 40 行、滚动接近底部每次追加 40 行直到全部显示（不设 200 条上限）。
  - 缩略图：头像/角色 56×56，名牌按游戏宽 190（舞萌高 31、中二高 75），头像框 150×63（id==1 默认框无图）；称号仅 `color=image` 显示 260×32 横幅图（`assets2.lxns.net/{game}/trophy/{id}.png`）。**普通称号不显示任何缩略图/占位图/颜色指示**，名称直接用对应金属色笔刷着色；图片加载失败时折叠缩略图区域。
  - 真实数据验证：舞萌共 312 件（称号 4、头像 130、名牌 69、头像框 109；角色接口 502 按空处理）；中二共 178 件（称号 3、头像 16、名牌 26、角色 133；头像框接口 502 按空处理）。截图：[舞萌收藏品](screenshots/collections-maimai.jpg)、[名牌缩略图](screenshots/collections-plates.jpg)、[中二收藏品](screenshots/collections-chuni.jpg)、[角色缩略图](screenshots/collections-characters.jpg)。
- **分数颜色改为游戏内评级色**：新增 `GameColors.MaimaiRankBrush`（SSS+ 亮金渐变、SSS 金 `#FFD700`、SS+ 铂金、SS 银、S+/S 橙、AAA 粉、AA 绿、A 蓝、BBB 紫、BB 红、B/C/D 等）与 `ChuniRankBrush`（SSS+ 彩虹、SSS 金、SS+/SS 浅金、S+/S 浅蓝、AAA 橙、AA 绿、A 蓝…；阈值 1,009,000 / 1,007,500 / 1,005,000 / 1,000,000 / 990,000 / 975,000 / 950,000 / 925,000 / 900,000 / 800,000 / 700,000 / 600,000 / 500,000）。舞萌达成率（100.0000% = SSS 金色）、中二分数在主窗概览/列表/全部成绩/单曲聚焦/好友排行等分数显示处使用对应评级色；Rating 数值仍按 Rating 档位色，不混淆。截图：[舞萌概览（SSS 金色）](screenshots/overview-ranks.jpg)、[中二概览](screenshots/chuni-overview-ranks.jpg)、[中二全部成绩](screenshots/chuni-scores-ranks.jpg)。
- **设置页精简**：去掉副标题与全部说明段落；标题由「外观模式」改为「外观」，选项为「跟随系统 / 浅色 / 深色」（不再含「模式」）；移除当前选择/实际显示提示、最近游玩的长说明与内存说明、关于页技术描述；只保留控件、当前数量和简洁预览。截图：[settings.jpg](screenshots/settings.jpg)。
- **其他文案精简**：账号页移除“数据范围”长卡片与说明，副标题/说明/手动授权码提示缩短为一句；好友页移除排行说明长句与冗长空态副文案，页脚缩为「仅显示好友关系内的成绩。」；收藏品页去掉旧页脚与说明。截图：[account.jpg](screenshots/account.jpg)。
- **验证**：Release 0 警告 0 错误；Core 57/57、后端 425/425；实机 0.10.0.0（真实 OAuth 账号 NanQing233）验证舞萌/中二收藏品分类、筛选（名牌 69、头像框 109、角色 133、称号·金 1）、缩略图加载、称号金属色文字与无缩略图；滚动到底部增量渲染达到 133/133；设置页 UIA 文本仅含「设置 / 外观 / 跟随系统 / 舞萌 DX 最近游玩数量 / 最近游玩显示 10 首 / 查看最近游玩 / Flex 查分板 / v0.10」。

## 0.9.0.0 这轮改动（更名 Flex 查分板 + 真实 OAuth 联调）

- **应用更名**：MSIX 显示名、主窗标题栏与窗口标题、设置页、小组件标题/页脚/未登录占位卡统一改为 **Flex 查分板**；技术标识（包名 `MaiBoard.Prototype`、可执行文件、Widget Definition Id `MaiBoard_*`、命名空间）保持不变以兼容升级。
- **OAuth 配置**：`C:\secrets\lxns-oauth.txt`（中文标签格式）已转换为 `C:\secrets\lxns-oauth.json`（含 client_id、client_secret、redirect_uri，ACL 仅当前用户读取；原 txt 已删除，未在日志/聊天输出密钥）。后端重启后 `configured=true`。
- **真实lxns OAuth 登录已验证**：在浏览器打开lxns授权页，应用显示「Flex 查分板」，授权页列出 读取玩家数据 / 读取用户信息 / 验证用户身份 / 读取基本资料；授权后回调成功、后端 `authenticated=true`（账号 NanQing233），自动加载真实数据：舞萌 `Ｎａｎ☆Ｑｉｎｇ / 14162`、中二 `Ｎａｎ☆Ｑｉｎｇ / 15.15`；18 张小组件状态更新为真实玩家（`isSampleData=false, isLoggedOut=false`）。`POST /api/oauth/refresh` 实测成功，刷新令牌轮换正常。
- **令牌存储回退**：本机受限启动上下文无法在 `%LOCALAPPDATA%\MaiBoard` 或 `C:\secrets` 创建文件（`CreateFile UnauthorizedAccessException`）；`OAuthTokenStore` 在默认 DPAPI 令牌路径写入被拒绝时回退到后端工作目录的 `oauth-tokens.bin`（同样 DPAPI 加密，仍不落明文），正常用户环境优先使用 `%LOCALAPPDATA%\MaiBoard\oauth-tokens.bin`。真实令牌已通过回退路径保存并验证重启后仍保持登录。
- **真实 OAuth 数据检查**：全部成绩页读取到舞萌 **1,026** 条成绩（AP+ 3 / AP 7 / FC 266 / 最高 Rating 306）；收藏品页读取到 4 件称号；中二快照真实加载（Best30 30 / New20 20 / Selection 10 / Recents 50 / ScoresTotal 508）。好友接口 `/api/v0/user/friends` 在真实 OAuth 下返回 404（当前 OAuth 授权/该账号无好友数据），后端已改为返回空列表，好友页显示「共 0 位 / 暂无好友排行记录」，不再报「服务不可用」；真实好友排行功能暂不可用，待lxns开放或确认接口条件。
- **验证**：Release 0 警告 0 错误；Core 57/57；后端 425/425（含真实 OAuth 联调前新增的令牌回退与好友 404 兼容，未新增测试计数）；实机截图：[flex-real-overview.jpg](screenshots/flex-real-overview.jpg)、[flex-real-account.jpg](screenshots/flex-real-account.jpg)。

## 0.8.2.0 这轮改动（未登录隐藏 RATING 栏）

- 侧栏玩家卡在未登录（以及已登录但当前游戏未绑定）时隐藏整个 RATING 行（`PaneRatingPanel` 折叠，不再显示 RATING 标签和「——」），只保留头像与「未登录」/「未绑定」；登录且有数据时恢复显示 RATING 与数值。截图：[loggedout-no-rating.jpg](screenshots/loggedout-no-rating.jpg)。
- 验证：Release 0 警告 0 错误；Core 57/57、后端 425/425；实机 0.8.2.0 未登录 UIA 侧栏仅有「未登录」，无 RATING 标签、无「——」；小组件仍为未登录占位。

## 0.8.1.0 这轮改动（未登录状态不再显示示例值）

- **主窗未登录状态**：启动时先查登录状态；未登录时侧栏玩家卡显示「未登录」+ RATING「——」，菜单只保留「登录」「设置」，内容区直接显示账号登录页，不再显示示例玩家或示例成绩。登录后才出现完整游戏菜单与概览。
- **退出登录**：点击「退出登录」后清除 OAuth 会话，主窗立即回到「未登录」+ RATING「——」、只显示登录/设置；同时把舞萌与中二的小组件状态文件替换为未登录占位（`isLoggedOut: true`，无最佳成绩/无示例评分），已固定的小组件通过 `UpdateWidget` 刷新为「未登录 · 请在 MaiBoard 登录账号后查看」。
- **未绑定游戏**：已登录但某游戏未绑定时，该游戏侧栏显示「未绑定」+「——」，内容区显示「未绑定」提示，不展示示例数据；只发布成功加载的那一游戏。
- **小组件**：`WidgetRegistry.Build` 对 `IsLoggedOut` 状态统一返回中性占位卡；状态文件缺失时也回退到未登录占位而不是示例；`B15WidgetCard.Build` 直接入口同样处理。示例数据仅保留在工厂与测试/显式调试模式中。
- **验证**：Core **57/57**（新增 3 项未登录状态测试）；后端 425/425；卡片探针 **18 定义 / 946 次分页构建 / 20435 项检查全过**（新增未登录卡无示例值、缺失状态回退未登录检查）；Release 0 警告 0 错误；实机 0.8.1.0 验证未登录、mock OAuth 登录刷新、退出登录三态，状态文件与 `widget-host.log` 中全部小组件 `mode=logged_out`。截图：[loggedout-account.jpg](screenshots/loggedout-account.jpg)、[loggedout-after-logout.jpg](screenshots/loggedout-after-logout.jpg)、[loggedin-overview-mock.jpg](screenshots/loggedin-overview-mock.jpg)。

## 0.8.0.0 这轮改动（切到 OAuth API）

- **账号页只保留 OAuth 登录**：移除舞萌好友码/QQ、中二好友码输入与旧查询控件；玩家与凭据页现在是“登录lxns账号 / 提交授权码 / 刷新数据 / 退出登录”，显示当前账号、已授权范围和有效期。未配置时显示一次性 OAuth 应用配置指引。配置步骤见 [docs/oauth-setup.md](oauth-setup.md)。
- **后端 OAuth 2.0（授权码 + PKCE S256）**：`GET /api/oauth/status`、`POST /api/oauth/start`、`GET /oauth/callback`、`POST /api/oauth/exchange`（手动粘贴授权码，应对无回调/回调失败）、`POST /api/oauth/logout`、`POST /api/oauth/refresh`。默认 scope 为 `read_player read_user_profile openid profile`，不申请 `write_player`、`read_user_token`；后端只在内存与 DPAPI（CurrentUser）加密的 `%LOCALAPPDATA%\MaiBoard\oauth-tokens.bin` 保存令牌（可用 `LXNS_OAUTH_TOKEN_FILE` 覆盖），日志/响应/界面/状态均不含 token/secret/code。
- **令牌生命周期**：access token 约 15 分钟、refresh token 30 天且每次刷新轮换并保存新值；本地到期前 60 秒自动刷新；资源请求遇到上游 401 时单飞刷新一次并重试原请求，重试仍 401 才清登录并要求重新登录。修改 `C:\secrets\lxns-oauth.json` 后需重启后端（配置只在启动时读取一次）。
- **OAuth 数据快照**：`GET /api/oauth/maimai/snapshot`、`GET /api/oauth/chunithm/snapshot` 通过 OAuth 前端接口读取本人玩家资料、`bests`、全部 `scores`、`heatmap`、单曲 `score/history`（以及中二 `selections/new_bests`），映射到现有 `PlayerSnapshot`/`ChuniSnapshot`，复用现有主窗页面与 18 张小组件。全部成绩进入 `searchScores`，AP/FC 列表与最近游玩也从全部成绩派生；中二 AJC/AJ/FC/FullChain 全量统计。
- **OAuth 新功能**：
  - **全部成绩**（侧栏“全部成绩”，双游戏）：`GET /api/oauth/scores?game=`，顶部总成绩数 / AP+·AP / FC 数 / 最高 Rating；按曲名/曲师/难度搜索，按评分排序，最多渲染前 100 条并提示；对应 `FullScoresPage`。
  - **好友**（侧栏“好友”，双游戏）：`GET /api/oauth/friends` 列出lxns好友与当前游戏资料（尊重 private/unbound 状态）；**单曲好友排行**用 `GET /api/oauth/friends/ranking?game=&song_id=&level_index=[&song_type=]`，选择当前游戏的一首曲目/难度，只显示lxns好友关系内的成绩，不能查陌生人；对应 `FriendsPage`。
  - **收藏品**（侧栏“收藏品”，双游戏）：`GET /api/oauth/collections?game=&type=trophies|icons|plates|frames|characters`，按称号/头像/名牌/头像框/角色分类显示已拥有的收藏与数量，可搜索；称号按当前游戏金属色渐变显示；对应 `CollectionsPage`。
  - **账号资料与 OIDC 基础**：`GET /api/v0/user/profile`（账号名/邮箱/权限/绑定）用于账号页展示；`openid profile` 已请求，可识别登录身份。
  - 适配受限点：OAuth 前端接口不提供可靠版本号，`RatingTrend` 恒为空（Trend 页面在 OAuth 模式下无记录点）；舞萌 OAuth `bests` 未返回 Selection 字段（舞萌 Selection 页在 OAuth 模式下为空）；Chunithm 的 selections 正常；write_player/read_user_token 未申请，不做改资料/上传/删除成绩。
- **旧开发者路径**：后端旧 `/api/player/snapshot`、`/api/chunithm/snapshot` 仅为回归测试保留；App 不再调用，账号页无 QQ/好友码查询。没有开发者 key 时 OAuth 后端仍可正常启动；旧路由无 key 时返回“旧版开发者 API 已停用或未配置密钥，请使用lxns OAuth 登录”。旧的 `C:\secrets\lxns-developer.key` 已泄露，需轮换/可弃用；OAuth 流程不读取它。
- **验证方式**：本机没有 OAuth 应用凭证，无法做真实lxns登录；已用本地 mock OAuth/front-end API（`.tools/oauth-mock/mock_server.py`，不交付）端到端验证：PKCE/state、callback、token 加密、401 自动刷新并重试、退出登录、两个游戏 OAuth 快照、全部成绩、好友/排行、收藏品，以及 App 登录后“刷新数据”→概览/全部成绩/好友/收藏品页渲染 mock 数据；mock 配置已撤下，现主后端恢复为未配置 OAuth 状态。

## 0.7.0.0 这轮改动

- **彻底清理开发环境文案与控件**：主窗标题栏只剩 MaiBoard（去掉「离线示例 / 真实数据」徽章和「lxns开发者 API · 本地后端」提示）；所有页面副标题/页脚/空状态去掉lxns、API、后端、真实数据、本地示例、缓存、授权、接口等字样；概览去掉数据来源卡片与状态徽章；凭据页去掉徽章、本地后端地址、恢复示例按钮、数据来源与隐私卡片；设置页去掉自动刷新占位。后台 UIA 扫描全部 20 个页面（舞萌 11 + 中二 9）开发字样 0 命中。
- **小组件 Footer**：18 张卡片 Footer 只显示玩家名，不再出现「真实数据」「离线示例」「中二节奏」「示例数据」；空状态简化为「暂无 … 记录。」；探针重跑 946 次分页构建、20216 项检查全过。
- **页面文案对齐**：中二概览标题改为「概览」；Best 30/New 20 副标题与舞萌同口径；Trend/Heatmap/Song 两游戏副标题与页脚结构一致；去掉中二概览底部重复的四个快捷按钮和多余的「查看」链接，只保留与舞萌一致的最近游玩「查看全部」。
- **Rating 颜色分开映射**：`GameColors` 中舞萌与中二各自独立分档、独立调色板：
  - 舞萌 DX 2027：白 <1000；蓝 1000–1999；绿 2000–3999；黄 4000–6999；红 7000–9999；紫 10000–11999；铜 12000–12999；银 13000–13999；金 14000–14499；铂金 14500–14999；虹 15000–15999；极虹 16000+。
  - 中二节奏 2027：绿 0–3.99；橙 4–6.99；红 7–9.99；紫 10–11.99；铜 12–13.24；银 13.25–14.49；金 14.50–15.24；铂金 15.25–15.99；彩虹 16.00+。
  - 两套调色板使用不同色值（舞萌金 `#FFC53D`、中二金 `#FFD23F`；舞萌铂金 `#8FE8FF`、中二铂金 `#FFF0A8`；彩虹渐变也各用一套）。
- **称号颜色修正**：称号改为金属质感渐变（银/金/铂金/彩虹/Image/Special；补 `special`、`bronze` 别名）；概览称号胶囊改深色半透明底，银/金/彩虹在深浅主题都清晰。你的中二账号上游返回称号「価格は200円」颜色为 `silver`，现以金属银渐变显示；舞萌「おしゃま牛乳」为 Gold 金色渐变。
- **游戏切换卡颜色**：舞萌选中态改为 2027（CiRCLE）主题粉色 `#F24C9B`（白字）；中二选中态改为 2027（X-VERSE-X）主题蓝绿色 `#19C7B5`（深色字）；未选中透明。参考 2027 版本图标/主题（舞萌DX 2027 粉紫 logo、中二节奏 2027 蓝绿主题；官方站点登录墙无法直接取图，最终用主题色，不替换现有游戏图标）。
- **设置页关于**：更新为 v0.7，去掉「本地联调版」字样。

## 0.6.0.0 补充改动

- **小组件 Footer 去掉游戏名**：中二节奏所有卡片的 Footer 不再出现「中二节奏」，例如真实上传热力卡只显示「真实数据 · Ｎａｎ☆Ｑｉｎｇ · 上传活跃，不等于游玩次数」；示例卡只显示「离线示例 · 热力为示例数据」/「离线示例 · 趋势为示例数据」/「离线示例」。来源玩家名与提示保留。
- **应用图标不再裁切**：AppMark、Square150/44、Store、LockScreen、24px 图标与 Provider 图标全部改为用完整角色等比缩放并留透明边距（不再用面部裁切）；Wide/Splash 同样是完整角色 + 透明底 + 浅色描边标题。开始菜单/标题栏/任务栏显示完整白猫。
- **设置页新增「外观模式」**：`跟随系统` / `浅色模式` / `深色模式` 三选一；立即生效并写入本机 `ApplicationData.LocalSettings` 记住选择；跟随系统时监听 Windows 深浅色变化并自动切换。代码生成页面（中二列表/概览、趋势、热力、单曲、Selection 等）的配色也按当前主题解析；浅色截图见 [docs/screenshots/settings-light.jpg](screenshots/settings-light.jpg)。真机实测三种选项切换正常，浅色模式下概览、上传热力、中二概览、Best 30 页面文字/卡片对比度正常；最终选择留在「跟随系统」。

## 0.5.4.0 主窗/小组件大改

### 主窗

- **左上角玩家卡片**：显示当前游戏的头像、昵称与 Rating；**未选中时无白色/灰色底色**（透明），点击进入新的「玩家与凭据」页面时才有暖色选中底。卡片下方新增**舞萌 DX / 中二节奏切换卡**；切换后侧栏菜单、玩家卡片、概览与全部数据页都切到对应游戏。
- **新页面「玩家与凭据」**：原设置页里的全部凭据相关项移到这里——舞萌好友码/QQ 查询、中二节奏好友码查询、本地后端地址、两套数据的恢复示例按钮、数据来源与隐私说明。设置页只保留非凭据项（最近游玩数量、自动刷新占位、关于）。
- **小组件所有页面在主窗都有对应页面**：
  - 舞萌 DX：概览、Best 15、Best 35、成绩查询、AP 谱面、FC 谱面、最近游玩、**Selection 10、Rating 趋势、上传热力、单曲聚焦**（后四个为本轮新增）。
  - 中二节奏：**中二节奏概览、Best 30、New 20、最近游玩、AJ / FC、Selection 10、Rating 趋势、上传热力、单曲聚焦**（全部为本轮新增）。
- **RATING 与称号颜色**（按游戏规则，主窗精确色/渐变；小组件用 Adaptive Card 允许的近似颜色枚举）：
  - 舞萌 Rating：<1000 白；1000–1999 蓝；2000–3999 绿；4000–6999 黄；7000–9999 红；10000–11999 紫；12000–12999 铜；13000–13999 银；14000–14499 金；14500–14999 铂金；15000+ 彩虹（16000+ 极虹）。你的 14162 → **金色**。
  - 中二 Rating：<4 绿；4–6.99 橙；7–9.99 红；10–11.99 紫；12–13.24 铜；13.25–14.49 银；14.50–15.24 金；15.25–15.99 铂金；16.00+ 彩虹。你的 15.15 → **金色**。
  - 称号按lxns `trophy.color`：舞萌 Normal/Bronze/Silver/Gold/Rainbow；中二 Normal/Copper/Silver/Gold/Ultima/Platina/Rainbow/Image。你的舞萌称号「おしゃま牛乳」= Gold，中二称号「価格は200円」= silver。
  - 颜色阈值参考公开资料（SilentBlue RemyWiki / CHUNITHM 现行 Rating 分档），不是lxns API 返回值；若游戏版本调整分档需更新 `Presentation/GameColors.cs`。
- **中二节奏完整列表**：共享状态保留完整 Best30 / New20 / Selections / Recents，主窗中二列表显示全部 30/20/10/48 条；小组件仍按页取行。Best 30 平均 15.34、New 20 平均 14.85（完整列表平均，之前顶部 8 条平均为 15.55/15.28）。
- **中二页面文案修正**：Best 30 副标题为「旧版本曲目最佳成绩」，New 20 为「近期新曲最佳成绩」。

### 小组件

- **副标题去掉游戏名**：中二节奏九张卡的副标题不再写「中二节奏 · 」，只保留「Rating」「旧版本平均 Rating」「当前版本平均 Rating」「最近游玩缓存」「成就统计」「候选评分对象」「Rating 趋势」「成绩上传活跃」「最近游玩单曲」。Footer 来源标记保留。
- **缩小后不再丢信息**：Windows Widgets Board 真机实测不支持 Adaptive Card `Container.maxHeight` 滚动，鼠标滚轮也无法滚卡片；改为**卡片内自带翻页按钮**（Adaptive Card `Action.Execute`，verb `scroll:up` / `scroll:down`）：
  - 多页卡片底部固定显示 `▲ 当前页/总页数` 与 `▼ 下一页/总页数` 两个按钮；首/末页对应按钮禁用；点击后 Provider 记录每张卡的 `scrollPage`，重建并 `UpdateWidget`。
  - **small 专属紧凑布局**：所有 small 卡片 Header 只留标题+值（省略副标题）；列表/最近游玩每页 1 行；趋势/热力只留当前 1 行；Profile 只留头像/昵称/称号 + 1 组字段（32px 头像）；Song 只留单曲行 + 1 条历史；AP/FC 与 AJ/FC 只留统计；Footer 与按钮保留。真机验证小型 ChuniTrend（物理 495×241）Footer 与 `▲ 1/7`/`▼ 2/7` 可见可点，点击后更新为第 2/7 页、显示 `12-19 14.12 +0.14`。
  - medium 每页行数：列表 3、Recent 3、Trend/Heatmap 3、Song 历史与曲目明细 1、Profile 全部 2 组；large：列表 7、Recent 5、Trend/Heatmap 6、Song/明细 3、Profile 2 组。medium 已真机验证 AP/FC 与 Chuni AJ/FC 翻页按钮可见可点（日志 `OnActionInvoked ... verb=scroll:down` → `UpdateWidget ... page=1`）。
  - 不再使用 `Container.maxHeight`/隐藏行；每页只生成当前页数据行，所有数据都能通过翻页到达（如真实 Chuni Best 30：medium 10 页、large 5 页、small 30 页）。
- **颜色**：小组件 Rating header 按玩家整体 Rating 着色（舞萌 B15/B35 分量也统一用玩家整体 Rating 色；中二 B30/New20 平均也用玩家整体 Rating 色）；Profile 称号按 TrophyColor 着色；Chuni Selection/Song 的数量/分数不着 Rating 色。Adaptive Card 只支持 Default/Accent/Good/Warning/Attention/Light 等枚举，无法精确到任意 hex；主窗才是精确游戏色/渐变。

### 数据与后端

- 后端 DTO/映射新增 `trophy.color`（舞萌 + 中二），透传到 `PlayerProfile.TrophyColor` / `ChuniPlayerProfile.TrophyColor` / `WidgetProfile.TrophyColor`；示例数据颜色为 null 回退浅灰。
- 中二真实账号已联调：`Ｎａｎ☆Ｑｉｎｇ`，Rating 15.15，等级 51，OVER POWER 25090.96，CLASS 0/4，总游玩 375，称号「価格は200円」（silver），Best30 30（平均 15.34，首曲 最終鬼畜妹フランドール・S）、New20 20（平均 14.85，首曲 Burn!!!）、Selection 10、Recent 48（首曲 Burn!!!，10-29 15:21）、Trend 1 点、Heatmap 7 天/732 次、AJC 0/AJ 3/FC 30/FC 总计 33/FullChain 2/缓存成绩 508、单曲历史 1 条、warnings=0。
- 中二示例 `888888888888888`（理论值）仍作回归夹具（空 Recent/趋势/热力，`/scores` 404 回退详细池）。
- 密钥只由本地后端从 `C:\secrets\lxns-developer.key` 读取；状态文件不含好友码（中二 `FriendCode` 写状态前置 0）；客户端/日志/安装包不含密钥。

## 测试结果（已安装 0.6.0.0；0.6 变更的验证见上）

| 套件 | 结果 | 日志 |
|---|---|---|
| 核心单元测试（0.8.1.0 构建） | **57 / 0** | [core-tests.log](verification/core-tests.log) |
| 后端单元测试（0.8.1.0 构建，含 110 项 OAuth） | **425 / 0** | [backend-tests.log](verification/backend-tests.log) |
| OAuth mock 端到端（现状验证，非真实lxns账号） | 登录→刷新→全部成绩/好友排行/收藏品；401 自动刷新重试 200；token 加密；退出登录 | — |
| 示例 UI 冒烟（0.5.4.0 已跑，0.6 仅加设置项/页脚/图标，未重跑） | 63 / 0 | [ui-smoke.log](verification/ui-smoke.log) |
| 舞萌真实 UI 冒烟（0.5.4.0 已跑） | 29 / 0 | [live-smoke.log](verification/live-smoke.log) |
| 舞萌 9 张小组件同步（0.5.4.0，你的真实账号） | 40 / 0 | [widgets-all-sync.log](verification/widgets-all-sync.log) |
| 中二 9 张小组件同步（0.5.4.0，你的真实账号） | 40 / 0 | [chuni-widget-user-sync.log](verification/chuni-widget-user-sync.log) |
| 中二 9 张小组件同步（0.5.4.0，示例 888 回归） | 40 / 0 | [chuni-widget-sync.log](verification/chuni-widget-sync.log) |
| 构建（0.6.0.0） | 0 警告 / 0 错误 | [build-final.log](verification/build-final.log) |
| 卡片模板探针（0.6.0.0，Footer 去游戏名后） | 18 定义 × 3 尺寸 × 2 态基础 108 份 + 满页/分页 946 次构建、20216 项检查全过（`.tools/card-probe`，不交付） | — |

真机小组件翻页证据（最终 0.5.4.0 日志节选）：`OnActionInvoked 671e19eb-... verb=scroll:down` → `UpdateWidget ok 671e19eb-... def=MaiBoard_ChuniTrend size=small page=1`；UIA 随后读到 `12-19`、`14.12`、`+0.14`、`▲ 2/7`、`▼ 3/7`。之前 0.5.2 也验证过 medium AP/FC `page=1`。

## 运行方式

- 已安装 MSIX：`MaiBoard.Prototype 0.20.2.25`（显示名 **Flex 查分板** / 英文 **Flex Scoreboard**）；26 张小组件定义已挂载；后端为内置 `Backend\MaiBoard.Backend.exe`，由应用启动时自动在 `http://127.0.0.1:5188` 拉起（已配置并真实登录 NanQing233，主窗显示真实数据，小组件显示真实玩家）。
- 打开：`explorer.exe shell:AppsFolder\MaiBoard.Prototype_swcyrv892x0jw!App`，或开始菜单搜索 MaiBoard 本地联调版。
- 主窗启动先查登录状态：未登录显示「未登录」/ RATING「——」与登录页（不显示示例成绩）；按 [OAuth 配置说明](oauth-setup.md) 创建应用并写入 `C:\secrets\lxns-oauth.json`、重启后端后，点「登录lxns账号」在浏览器完成授权，自动同步本人舞萌/中二数据。已登录时可在「玩家与凭据」页「刷新数据」或「退出登录」。本地调试需要示例数据时，可显式设置 `MAIBOARD_SAMPLE_MODE=1` 启动（正常发布/日常启动不要设置）。
- 后端手动启动：`pwsh -NoProfile -File .\scripts\run-backend.ps1`（默认 5188，密钥文件 `C:\secrets\lxns-developer.key`，`-KeyFile` 可覆盖）。

## 构建与验证命令

```powershell
pwsh -NoProfile -File .\scripts\build.ps1 -Configuration Release
pwsh -NoProfile -File .\scripts\package-msix.ps1 -Configuration Release
pwsh -NoProfile -File .\scripts\ui-smoke.ps1
pwsh -NoProfile -File .\scripts\live-smoke.ps1
pwsh -NoProfile -File .\scripts\widget-sync-smoke.ps1 -FriendCode <舞萌好友码>
pwsh -NoProfile -File .\scripts\chuni-widget-smoke.ps1 -ChuniFriendCode <中二节奏好友码>
```

最终包：`artifacts/msix/MaiBoard.Prototype_0.20.2.25_x64.msix`，SHA-256 `B9715C71F835DC99EF858EB46EA03400C6C0F7B03B09CAF13092484C71C3DA75`，大小 62,171,555 字节；`MaiBoard.Dev.cer` 是开发证书公钥。安装/更新：

```powershell
Add-AppxPackage -Path .\artifacts\msix\MaiBoard.Prototype_0.20.2.25_x64.msix
```

需要 Windows 11、Windows App Runtime 2.7.2 与小组件平台运行时；开发自签包，非生产/商店包。

## 已知限制 / 未验证

- **滚动是卡片内翻页按钮**，不是手势/鼠标滚轮滚动（Windows Widgets Board 不支持 Adaptive Card 容器滚动）；每页显示当前页数据，按钮显示 `▲ x/y` / `▼ x/y`。
- 真机验证了 **medium 多张卡（AP/FC、Chuni AJ/FC 等）** 与 **small ChuniTrend** 的按钮可见可点；其他类型的 small、large、多实例、浅色/高对比主题尚未逐一真机验收（108 份基础模板结构探针全过）。
- QQ 成功路径仍未实测（无真实绑定 QQ 测试号）；舞萌/中二 QQ 错误映射与单测通过。
- 主窗侧栏/概览长昵称仍被省略号截断；长曲名在小组件/列表中可能截断。
- 游戏 Rating 颜色阈值来自公开资料，非lxns API 返回；不同版本分档可能变化。
- 主窗每次启动默认两份示例；设置只在内存；无自动刷新/独立刷新按钮；中二节奏暂无搜索页；无称号/收藏品进度卡；无手动选曲；未部署 VPS/未上架商店。
- 应用图标原图 139×185，放大后细节有限；Wide/Splash 透明底 + 浅色描边文字，浅色系统背景下对比度可能偏低。

## 工程结构

```text
maimai-widget/
├─ backend/MaiBoard.Backend/       舞萌 + 中二节奏本地代理、映射、trophy color、曲目目录缓存
├─ backend/MaiBoard.Backend.Tests/ 315 后端测试
├─ src/MaiBoard.Core/              模型、状态工厂（Chuni 完整列表）、WidgetProfile TrophyColor
├─ src/MaiBoard.App/               WinUI 3 主窗 + 18 定义小组件 Provider/Cards + 新增页面 + 配色助手 + 透明图标
├─ tests/MaiBoard.Core.Tests/      54 核心测试
├─ scripts/                       build / package-msix / run-backend / ui-smoke / live-smoke / widget-sync-smoke / chuni-widget-smoke
├─ docs/screenshots/              小组件实机图、主窗舞萌/中二概览、凭据页、新增页面拼图、透明应用图标
├─ docs/verification/             构建/单测/UI/同步日志与 widget-host.log
└─ artifacts/msix/                0.20.2.25 签名 MSIX、开发证书公钥、SHA256
```

详细验证与未验证项见 [docs/VERIFICATION.md](VERIFICATION.md)；决策记录见 [docs/decisions-winui3-widget.md](../docs/decisions-winui3-widget.md)。
