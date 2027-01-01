# FlexScoreboard 舞萌 DX + 中二节奏版 · 验证记录

验证日期：2026-12-20 凌晨  
最终验证对象：已安装 MSIX Release **`0.20.2.25`**（**Flex 查分板 / Flex Scoreboard**；WinUI 3 主窗 + 内嵌 self-contained ASP.NET Core 后端 + 26 张 Windows 11 系统小组件；OAuth 版）

## 0.20.2.25 增量验证（成绩块颜色）

- 概览成绩统计 UIA：AP+ / AP 为 3 / 7，FC+ / FC 为 89 / 167，成绩总数 1,026。Rating 构成数字为 280.87、284.26，不再使用段位色。
- 截图 `overview-stat-colors.jpg` 像素：AP+ (249,218,117)、AP (229,194,0)；FC+ (155,227,182)、FC (82,206,135)。构成数字采样为近白 (242,244,247)。
- Best 15 / Best 35、中二 New 20 / Best 30 使用同一套分色文本；本次点侧栏 Best 15 时窗口被带到前面，页面内容仍停在概览，没有继续点。
- 小组件没有自定义渐变，AP 族用 Warning、FC 族用 Good；未逐张打开小组件板核对。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。包 `FlexScoreboard_0.20.2.25_x64.msix`，SHA-256 `B9715C71F835DC99EF858EB46EA03400C6C0F7B03B09CAF13092484C71C3DA75`，62,171,555 字节。

## 0.20.2.24 增量验证（斜向渐变）

- AP+ / FC+ 渐变 StartPoint=(0,0)、EndPoint=(1,1)，其它渐变仍使用原水平方向。
- 截图象限像素：AP+ 左上 (227,225,204)、右下 (220,202,119)；FC+ 左上 (198,226,214)、右下 (125,201,159)，符合左上→右下过渡。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.23 增量验证（AP+ / FC+ 渐变）

- `MetricCard` 混合色改用横向 TextBlock 组合，AP+ 使用 `ApPlusGradientBrush`（近白→暖金），FC+ 使用 `FcPlusGradientBrush`（近白绿→淡绿→绿）。
- 全部成绩、AP、FC 页面均接入；普通 AP/FC 与斜杠保持原色。
- 截图像素验证：AP+ 左半平均 (222,217,164)、右半 (221,201,118)，呈明显向金色过渡；FC+ 左半 (194,225,210)、右半 (121,199,157)，呈明显向绿色过渡。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.22 增量验证（FC+ / FC 顺序）

- 全部成绩页 FC 块改为 FC+ 在前、FC 在后；UIA 文本“89 / 167”、标签“FC+ / FC”，页脚同步。
- 颜色保持 FC+ 淡绿、FC 绿色；截图 `fullscores-fccolors.jpg` 已更新。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.21 增量验证（页面说明与 FC 分色）

- 全部成绩/AP/FC/Selection/收藏品标题说明 UIA 不再出现；中二共享页面同步。
- 全部成绩舞萌 FC 块 UIA 文本“167 / 89”、标签“FC / FC+”；截图左 FC 绿色、右 FC+ 淡绿色、斜杠默认色。
- AP 页 AP=7 深黄、AP+=3 近白；FC 页 FC=167 绿色、FC+=89 淡绿。
- 中二全部成绩仅 FC 块，UIA 值 30；中二 FC 页面（Best30+New20 范围）值 2，口径范围不同但均排除 AJC/AJ。
- 修复 ParseFc 中二 Kind：只有精确 FC 映射 FcType.Fc，AJC/AJ 保持 None。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.19 增量验证（成就统计口径与文案审计）

- 全部成绩：UIA 标签“最高单曲 Rating”“全连数”；数值 1,026 / AP+3 AP7 / 全连266 / 最高单曲306。
- 舞萌 FC：Badge“FC / FC+ 256”，Metric1 FC=167、Metric2 FC+=89，第三块隐藏；列表徽章仅 FC/FS+，无 AP。
- 舞萌 AP：Badge“AP / AP+ 10”，Metric1 AP=7、Metric2 AP+=3，第三块隐藏；列表徽章仅 AP/AP+。
- 中二 AJ：仅 AJ / AJC 两块（当前数据空态）；中二 FC：Badge2、FC=2、Full Chain=0，排除 AJC/AJ。
- 文案审计：单曲聚焦改“聚焦曲目”、中二 All Scores 改“已收录成绩”且数量取列表行数、New 20 描述纠正、CLASS 统一、趋势全称、当前版本统一、排序文案统一、搜索提示改“AP/AP+ 也计入 FC 及以上”。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.18 增量验证（概览默认布局与编辑）

- 概览 spec 删除 collections；旧保存布局通过 known 集合过滤自动忽略。收藏品导航页保留。
- 自定义按钮 Visual=编辑、AutomationProperties.Name=编辑卡片；UIA 实测 Button "编辑卡片"。
- 舞萌 UIA 当前可见卡片 7 项：玩家名片、成绩统计、Rating 构成、Best 15、Best 35、Selection 10、全部成绩；中二为玩家名片、成绩统计、Rating 构成、Best 30、New 20、Selection 10、全部成绩。
- 编辑预览目录双方均无“移除卡片 收藏品”；剩余 12 张（7 默认显示 + 5 默认隐藏）。
- 默认尺寸：名片/最佳列表 Large；统计/构成/Selection/全部成绩 Medium；其余默认隐藏。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.16 增量验证（AP+ 近白金色）

- AP+ 改 `ApPlusWhiteGoldBrush #FFF6D5`，AP 保持 `YellowDeepBrush #E6C200`，斜杠 `PageUi.Primary #F7F9FC`；中二 AJC/AJ 同步。
- 放大截图确认“3 / 7”为近白 / 默认白 / 黄色；PIL 分区 AP+ 81 像素匹配近白金、0 匹配深黄；AP 40 像素匹配深黄；斜杠 49 像素匹配正文色。
- 渐变试用时 WinUI Run 只呈现起始近白色，故最终改为可预测纯色。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.14 增量验证（AP+ 亮金色）

- 按用户澄清反转亮度：AP+ `GoldBrightBrush #FFD54A`、AP `YellowDeepBrush #E6C200`、斜杠 `PageUi.Primary #F7F9FC`；中二 AJC/AJ 同步。
- 舞萌截图 `ap-colors.jpg`：PIL 分区 AP+ 52 像素匹配亮金、0 匹配深黄；AP 区域深黄 40 像素、亮金 10 像素（JPEG/抗锯齿混色）；斜杠 48 像素匹配正文色。
- 中二截图 `ap-colors-chuni.jpg` 同步新色；UIA 完整文本保持“3 / 7”。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.13 增量验证（AP+/AP 明显分色）

- 上一版 `#FFC94A` / `#FFD166` 色差过小；改为 AP+ `GoldStrongBrush #E6B800`、AP `YellowBrush #FFE066`、斜杠 `PageUi.Primary #F7F9FC`。
- 舞萌截图 `ap-colors.jpg`：PIL 分区统计左数字 49 像素匹配深金、0 像素匹配亮黄；右数字 48 像素匹配亮黄、0 像素匹配深金；斜杠 50 像素匹配正文色。
- 中二截图 `ap-colors-chuni.jpg` 同步新色；UIA 完整文本保持“3 / 7”。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.12 增量验证（AP+/AP 数值分色）

- `PageUi.MetricCard` 增加 `IEnumerable<Inline>` 重载；FullScoresPage 的 AP 指标卡改用三段 Run：AP+ `GoldDeepBrush #FFC94A`、` / ` `PageUi.Primary #F7F9FC`、AP `GoldBrush #FFD166`。
- 截图 `ap-colors.jpg`：舞萌顶部“3 / 7”；PIL 分区域统计左数字匹配 GoldDeep、斜杠匹配 Primary、右数字匹配 Gold，确认不是整段单色。
- UIA 仍读完整文本“3 / 7”；中二页“0 / 3”AJC/AJ 同样分色（截图 `ap-colors-chuni.jpg`）。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.11 增量验证（移除重复横滚）

- 上游证据：Microsoft WinUI 仓库 `Samples/TableViewSampleApp/Controls/CodeBlock.xaml.cs` 注释——不能纵向滚动的 `ScrollViewer` 会把纵向滚轮转为横向滚动。链接：https://raw.githubusercontent.com/microsoft/microsoft-ui-xaml/b9cfd10edb15d2f520f30b511ce2817a7f115fc6/Samples/TableViewSampleApp/Controls/CodeBlock.xaml.cs
- 代码核对：`OverviewBoard.cs` 中已无实际 `ChangeView` 调用（仅注释）；预览条只保留原生 ScrollViewer，配置为横向 Enabled / 纵向 Disabled，预览卡 IsHitTestVisible=false。
- UIA 实测 HorizontalScrollPercent 30% / 70% 保持稳定；13 个预览按钮仍可 Invoke。
- 真实滚轮验证受 CUA 前台限制（FOREGROUND_REQUIRED）未执行；本次修复依据上游行为说明与移除重复驱动。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.9 增量验证（预览滚动抽搐）

- 预览卡片 Viewbox 设 IsHitTestVisible=false，内部 ScrollViewer 不再接收滚轮；外层预览条独占横向滚动。
- UIA 实测 HorizontalScrollPercent 30% / 70% 保持稳定；13 个“移除卡片”预览按钮仍存在且可 Invoke。
- 真实滚轮未做指针级验证。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.8 增量验证（预览条回弹）

- 用户提供 10.13 秒录屏；抽帧 contact sheet 显示预览条先向右滚动，停滚后弹回最左。
- 根因：预览条 `ChangeView` 使用默认动画，连续滚轮反复取消/重启动画；改为 `disableAnimation:true`。
- UIA 设置 HorizontalScrollPercent 30% / 70% 后等待均保持 30 / 70；卡片内滚动仍由原生 ScrollViewer 处理。
- 真实滚轮未做指针级验证。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.7 增量验证（列表滚动回弹）

- 根节点不再对卡片调用 ChangeView；仅命中可滚动卡片时标记 Handled，滚动由卡片原生 ScrollViewer 完成。
- UIA 重置所有滚动条后，内卡 VerticalScrollPercent 0→30，外层页面保持 0；预览条横向逻辑不变。
- 真实滚轮/惯性受 CUA/WinUI 合成输入限制，未做指针级验证。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.6 增量验证（卡片滚轮锁定）

- 根节点滚轮路由：预览条优先横向；否则用 VisualTreeHelper 命中卡片内 ScrollViewer，仅滚动该卡片。
- 卡片可滚动时始终标记 Handled（含顶/底边界），外层页面锁住；不可滚动区域放行页面滚动。
- UIA 实测概览内卡 VerticalScrollPercent 0→30，外层页面保持 0；预览条横向 30% 仍正常。
- 真实滚轮受 CUA/WinUI 合成输入限制，未做指针级验证。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.5 增量验证（预览滚动根节点接管）

- 滚轮监听从 ScrollViewer 提升到 XamlRoot.Content，AddHandler(handledEventsToo=true)；仅在指针位于预览 Host 内、编辑/添加面板打开且可横向滚动时处理。
- 预览 Host 使用透明背景保证命中，ScrollViewer 显式 HorizontalScrollMode=Enabled / VerticalScrollMode=Disabled，横向滚动条 Visible。
- UIA SetScrollPercent(30,-1) 实测 HorizontalScrollPercent=30；CUA 合成滚轮在 WinUI 上不可用且窗口被遮挡，未做真实指针滚轮验证。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.1 增量验证（预览滚动与按钮排布）

- 概览预览条：UIA 确认横向 ScrollViewer（rect 1112,622,1870,245，HorizontalViewSize 40.6），SetScrollPercent(30,-1) 可到 30%；已接 PointerWheelChanged 将纵向滚轮转为横向。当前 CUA 不支持 WinUI 合成滚轮，未做真实指针滚轮验证。
- 收藏品卡：删除重复说明、Spacing 8→6；UIA 仍显示“在收藏品页查看”，截图确认内容收紧。
- 单曲聚焦预览：AddFocusButton rect=(2636,561,151,61)，BackToFocusButton=(2799,565,183,54)，同一行；SubtitleText 在预览态 Collapsed，UIA 无“临时查看”说明。
- 按钮文案：预览“关注单曲”，Invoke 后 disabled“已关注”；固定页“取消关注”。测试选择已清除。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.2.0 增量验证（卡片目录与无上限）

- 成绩条数：设置页可选 50/100/200/500/1000/1500/无上限；选择无上限后全部成绩状态“显示 1,026 / 共 1,026 条”，1500 条同样显示全部 1,026；验证后恢复默认 100。
- 舞萌概览添加卡片目录：UIA 实测 13 项——玩家名片、成绩统计、Rating 构成、Best 15、Best 35、Selection 10、全部成绩、AP 谱面、FC 谱面、Rating 趋势、上传热力、单曲聚焦、收藏品。
- 中二概览添加卡片目录：UIA 实测 13 项——中二玩家名片、成绩统计、Rating 构成、Best 30、New 20、Selection 10、全部成绩、AJ 谱面、FC 谱面、Rating 趋势、上传热力、单曲聚焦、收藏品。
- 小组件：源码注册表 26 项；安装包 `Get-AppxPackageManifest` 按 local-name 统计 Definition=26，新增 Overview/AllScores/AP或AJ/FC/Collections 共 10 项，原 16 项保留。
- 收藏品小组件为类型说明卡；其余新小组件读取真实成绩、趋势、热力或成就状态。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.1.1 增量验证（成绩页显示条数）

- 设置页 UIA 出现“成绩页显示条数”ComboBox，选项 50 / 100 / 200 / 500 / 1000，默认 100。
- 选择 50 后进入全部成绩：状态“显示 50 / 共 1,026 条”；恢复 100 后为“显示 100 / 共 1,026 条”。
- 状态栏与页脚均不再出现“仅显示前”“最多展示”“可用搜索缩小范围”；页脚仅保留当前排序与 AP/FC 统计说明。
- 设置写入 ShellPreferences.LocalSettings；全部成绩页每次进入读取。两游戏共用同一 FullScoresPage。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.20.0.5 增量验证（手动选择单曲聚焦）

- 默认状态：舞萌/中二单曲聚焦均显示“暂无单曲聚焦”“可在其它页面选中曲目添加到这里。”；不会自动展示 B15/B30 第一名。
- 舞萌 Best 15：UIA Invoke 第一张卡片按钮 → 副标题“临时查看 · 可添加到单曲聚焦”，出现 AddFocusButton/BackToFocusButton；历史上拉 2 条，最新 100.6817%、DX Rating +306，上一条 100.2644%、增量 +41。
- 添加/返回：Invoke AddFocusButton 后变为 disabled“已添加到单曲聚焦”；Invoke BackToFocusButton 后显示固定页、取消固定按钮。第二张卡片（きゅびずむ）添加后返回，固定页正确显示きゅびずむ，证明可覆盖旧选择。
- 取消固定：Invoke ClearFocusButton 后恢复空状态文案。
- 全部成绩/Selection 10：两页首行 Button 均可 Invoke 打开临时预览并加载对应曲目历史。
- 中二：初始独立为空；Best 30 首行（最終鬼畜妹フランドール・S）预览、添加、返回、取消固定全流程通过。
- 持久化：测试期间固定 M@GICAL 后重启应用，单曲聚焦仍显示 M@GICAL；最终已清除两游戏测试选择，保留默认空状态。
- 后端：新增 `/api/oauth/maimai/history`、`/api/oauth/chunithm/history`，参数校验、映射、song_type 省略、上游错误传播共 11 个测试。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 436/436。

## 0.19.5.2 增量验证（卡片排布与留白）

- CollectionBoard 改为代码响应式 Grid + Auto 行；每行高度取该行最高卡片。常见卡片不再全局预留 132 逻辑像素的中间列高度。
- 舞萌 Best 15 首行：封面中心 y=994、文本可见内容中心 y=989、评分中心 y=991，差 ≤5 物理像素；#01→#03 行距 211。
- 中二 Best 30 首行：封面中心 y=982.5、文本中心 y=977.5、评分中心 y=981.5，差 ≤5；#01→#03 行距 194。
- 序号对比度取证：#01 徽章背景 RGB=(249,202,94)，#04=(225,229,241)，均为实色；透明 RankBackground 外层有 AppSurfaceStrongBrush + 描边。
- 标题/徽章仍完整：M@GICAL 标题一行，SSS+ / +306 / DX RATING 不重叠；Lv.13+ / 定数 13.6 完整。长艺术家名仍可两行。
- 响应式：1500×960 窄窗口 #01/#02 同 x、不同 y（单列）；2800×1281 宽窗口 #01/#02/#03 同 y（三列）。排序切换后 #01 从 M@GICAL 变为きゅびびびびずむ，B15 总分仍 4213。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 425/425。

## 0.19.4.3 增量验证（评级行与全站徽章排查）

- Best 15 首行：`SSS+` TextBlock rect=(1786,1140,54,25)，`+306`=(1852,1139,69,27)，`DX RATING`=(1933,1142,80,21)，三者不重叠且最右 2013 未越过卡片；达成率=(1850,1092,163,42)。
- 中二 Best 30：`SS`=(1811,1140,54,25)、`15.68`=(1877,1139,69,27)、`RATING`=(1958,1142,55,21)；`Ultima`/`Lv.14+`/`定数 14.5` 分别宽 59/52/75，完整。
- 全部成绩代码行：`MASTER`/`Lv.13+`/`定数 13.6`/`FC`/`SYNC` 均在同一徽章行，文本宽 71/52/76/21/46，无裁切。
- 排查范围：App.xaml 两个 DataTemplate、SelectionPage 两个徽章容器、FullScoresPage 一个、SongFocusPage 四个、GameColors.ChuniUi.BuildScoreRow 一个，共 8 个代码容器 + 2 个模板；均已使用 BadgeWrapPanel。Selection/FullScores/SongFocus/GameColors 右列均为 Auto + MinWidth，无固定 Width。
- 等高布局保护：ScoreListRowTemplate Border MinHeight 120 / 中间列 90；FullScores 代码行中间列 90，保证后续两行徽章不被首行高度裁掉。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 425/425。

## 0.19.4.2 增量验证（徽章与艺术家完整显示）

- 根因：`VariableSizedWrapGrid` 未设置 `ItemWidth/ItemHeight` 时按首项等宽，`Lv.13+` / `定数 13.6` 文本分别被压到约 17 / 17 逻辑像素；艺术家仍是单行省略。
- 新 `BadgeWrapPanel` 逐项测量：当前 300% 环境实测 `Lv.13+` 文本宽 103 物理像素（约 34 逻辑）、`定数 13.6` 151（约 50）、中二 `Ultima` 117、`Lv.14+` 104、`定数 14.5` 152，均完整。
- 标题/艺术家改两行，卡片 MinHeight 160、中间列 MinHeight 132；长标题 `M@GICAL☆CURE! LOVE ♥ SHOT!` 在两列布局中高度 145 物理像素（约 48 逻辑），确认两行完整显示。
- 长艺术家名 `シカ部 [鹿乃子のこ … 和泉風花]` 的截图像素行分析出现两段文字行（截图 y 偏移 0–7 与 18–25），确认换行而非单行截断。
- 宽逻辑窗口两列：#01/#02 同 y、#03 下一行；徽章完整换行。窄逻辑窗口单列：标题列约 666 逻辑像素，徽章一行完整。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 425/425。

## 0.19.4.1 增量验证（成绩卡片空间利用）

- 控制变量：同一默认窗口、同一 Best 15 首行。旧布局标题 TextBlock 宽 258 物理像素，六个徽章分布在 y=1198/1239/1278 三行，卡片行距约 271；新布局标题宽 370，六个徽章同在 y=1010 一行，卡片行距 222。
- 序号改为曲绘左上角叠层：#01 rect=(1299,942,33,25)，曲绘 rect=(1302,941,117,116)，不再占独立 Grid 列。
- 右列固定 126 逻辑像素：达成率、评级、数值、`DX RATING` 说明仍在同一行，最右 x=2014，未越过卡片右缘。
- 窄窗口 1500×960（1000×640 逻辑像素）：Best 15 为单列，#01/#02 同 x=973、不同 y；标题列宽 992 物理像素，六个徽章一行。验证后已恢复 1980×1290。
- 宽窗口 2800×1281：Best 15 三列，#01/#02/#03 同 y=942、x=1299/2091/2883，标题列宽 383。
- 中二 Best 30 同模板实测，标题/评分列/徽章正常；截图 `best15.jpg`、`best15-narrow.jpg`、`chuni-best30.jpg`。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 425/425。

## 0.19.3.0 增量验证（Selection 布局/滚动 + Rating 构成）

- 排序栏位置（UIA）：舞萌 Selection 页「成绩排序方式」rect y=630–698，与页面标题/游戏徽章同区；下方「新版本 Selection 10」小节标题 y=720，排序栏不再单独占一行。
- 滚动：Selection 行在 Render 时同步完整生成，无懒加载；已把 ItemsRepeater 换成非虚拟化自适应 Grid（1/2/3 列 + 滞回）。UIA SetScrollPercent(50) 后 0.7s / 4s / 8s 均为 50.0%，未回弹。因为不存在增量加载，未加底部加载动画。
- 舞萌 Selection：UIA 显示「新版本 Selection 10」「现版本谱面候选曲目，不参与 DX Rating 计算。」「10 / 10」；旧版分区同样标注不参与。中二 Selection：页头只有页面标题/副标题/游戏徽章/排序栏，随后直接 #01 行，无重复小标题/说明/数量 Chip。
- Rating 构成：舞萌概览 UIA 显示「Rating 构成」「DX Rating = Best 15 + Best 35」「Best 15 280.87 / 15 首」「Best 35 284.26 / 35 首」，无 Selection 10 格。中二仍为 Best 30 / New 20 / Selection 10 三格。
- 资料：DXRating 计算器与算法说明均明确总 Rating = B15 + B35；lxns API 文档把 standard_total/dx_total 与 standard_selections/dx_selections 分开返回。中二 Selection 10 参与 CHUNITHM Rating（应用既有 ChuniUi.RatingStats 逻辑）。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 425/425。

## 0.19.2.0 增量验证（成绩查询页统一排序）

- UIA 实测排序栏出现在：舞萌 Best 15 / Best 35 / AP 谱面 / FC 谱面 / Selection 10；中二 New 20 / Best 30 / AJ 谱面 / FC 谱面 / Selection 10。展开后四项为「单曲 Rating 从高到低」「得分 / 达成率从高到低」「定数从高到低」「难度从高到低」，无字母排序。
- 舞萌 Best 15：默认 #01 = `M@GICAL☆CURE! LOVE ♥ SHOT!`；定数降序 #01 = `きゅびびびびずむ`；难度降序 #01 = `はいよろこんで`；达成率降序 #01 = `Destined Marionette`；恢复 Rating 后 #01 回到 `M@GICAL☆CURE! LOVE ♥ SHOT!`。徽章始终 `B15 总分 4213`。
- 中二 New 20：默认 #01 = `Burn!!!`；定数降序 #01 = `最終鬼畜妹フランドール・S (Chroma Remix)`。Selection 10：默认 #01 = `AttraqtiA`；定数降序 #01 = `Climax`。舞萌 Selection：默认 #01 = `ホラフキパペット`；定数降序 #01 = `Fraq`。
- 中二 Selection 行仍无 `DX RATING` 文本；全部成绩页原有四项排序未改。
- SearchPage（遗留页）排序 ComboBox 删除「曲名 A → Z」，改为同样四项；核心服务新增 ConstantDescending / DifficultyDescending，测试各加一条。
- 自动化：Release 0 警告 0 错误；Core 59/59；后端 425/425。

## 0.19.1.0 增量验证（页面自适应与空间利用率）

用后台 UIA 几何 + 截图像素分析核对（改窗口尺寸用 `SetWindowPos` 且带 `SWP_NOACTIVATE`，不抢焦点，测完恢复原尺寸）：

- 默认窗口 1320×860 逻辑像素：热力 Canvas rect=(1305,869,1490,733)（0.18.0 为 441 高），刻度 0…700（步长 100、7 段）；概览「成绩统计」y=666 →「Rating 构成」y=921，行距 255px = 170 逻辑像素 → 行高 158；Best 15 两列（#01 x=1308 / x=2086）；全部成绩单列；导航栏展开（玩家卡片 x=918）。
- 窗口高 1600：热力 Canvas 高 1043（占满到页面底部）。
- 窗口宽 2800：Best 15 三列（x=1308 / 2100 / 2892），全部成绩两列（x=2262 / 3449）。
- 窗口宽 1400（933 逻辑像素）→ 被最小尺寸夹到 1500（1000 逻辑像素），导航栏折叠（出现「打开导航」按钮，导航项收起）；再设 1200×600 → 夹到 1500×960。窗口尺寸记忆：测试中改成 1500×960 后重启，应用按保存值打开；随后已恢复 1980×1290（1320×860 逻辑像素）。
- 像素取证（`.tools/shots/v0191-heatmap-s.jpg`，PIL）：热力图区域 14,959 个差异像素，折线自左上（671，贴近 700 顶线）向右下延伸，面积、圆点、刻度、日期标签均在。
- 悬浮 / 滚轮缩放 / 拖动平移 / 双击还原需要真实指针事件，未在运行时实测。
- 0.19.0 的两处问题已在 0.19.1 修正：概览最小行高 132 会让玩家名片内容溢出（改为不低于 158）；导航折叠阈值 1000 等于最小宽度、永远不触发（改为 1180）。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.18.0.0 增量验证（上传热力折线图）

- 0.17.4 / 0.17.5 柱状图不可见的原因：柱子 Border 用了 `HorizontalAlignment=Center` + `MaxWidth` 但没有显式宽度，宽度算成 0，只剩刻度线。0.18.0.0 改为 Canvas 折线图（坐标显式计算）。
- 结构（UIA）：Canvas 自动化名称「上传热力折线图」，rect=(1305,869,1490,441)；横轴日期标签 `08-05` `08-25` `09-06` `09-26` `11-06` `01-03` `12-19`（按宽度抽稀）；提示文本「滚轮缩放 · 按住左键拖动平移 · 双击还原」。
- 像素取证（当前路由不能读图，改用 PIL 分析窗口截图 `.tools/shots/v0180-heatmap-line-s.jpg`）：在 Canvas 区域内除背景外有 33,667 个差异像素，颜色含面积填充 `(49,45,70)` 与刻度线色；ASCII 轮廓显示折线自左高点（671）陡降到低位平台、末段回升到 189，底部有日期标签，左侧有刻度值——折线、面积、圆点、刻度、标签均已画出。
- 悬浮 / 滚轮缩放 / 拖动平移 / 双击还原都需要真实指针事件；后台 window-message 指针不触发 `PointerEntered`，**未在运行时实测**，仅按代码路径实现。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.17.5.0 增量验证（上传热力条形图 + 悬浮高亮）

- 结构（UIA）：上传热力页出现 15 个柱列 Group，自动化名称为 `2025-07-29 671 次` … `2026-12-19 189 次`（旧→新），每列 90×360 物理像素（PlotHeight 240 逻辑像素 ×150%）；刻度值 `671` / `335` / `0`；横轴默认只显示首、尾、峰值日期（`07-29`、`12-19`）；数值气泡默认折叠（UIA 中不可见）。截图 `heatmap.jpg`。
- 悬浮：代码路径为每列 `PointerEntered` → 其它柱 `Opacity=0.28`、本柱数值气泡 `Visible`、本柱日期标签 `Visible`；`PointerExited` → 全部恢复。悬浮需要真实指针事件：后台 CUA 的 window-message 指针移动（不移动系统鼠标、不抢焦点）未触发 `PointerEntered`，因此**悬浮高亮未在运行时实测**，仅按代码路径实现；图表本身已实机核对。
- 0.17.4.0 为首版条形图（柱宽未封顶），0.17.5.0 增加 `MaxWidth=64` 并居中，日期很少时不会变成整条。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.17.3.0 增量验证（上传热力数值颜色、开机自启开关贴边）

- 上传热力：`HeatmapPage.xaml.cs` 删除四处 `Foreground = GameColors.*Brush`（Accent / Cyan / Gold / Purple），四个指标数值改用 XAML 里的 `AppTextPrimaryBrush`。UIA 实测数值文本正常：`1,420` / `15 天` / `2 天` / `671 次`；每日条目数值 `189 次` 等仍为主文字色。
- 设置页：`StartupToggle` 去掉 `OnContent/OffContent`，加 `HorizontalAlignment=Right`、`MinWidth=0`、`Margin=0,0,-5,0`。UIA 几何（150% 缩放）：开关 Button 右边缘 2787，「外观」「关闭窗口行为」ComboBox 右边缘 2786，已贴边（仅加 MinWidth=0 时为 2779，差 7px，故补 -5 逻辑像素外边距）。
- 0.17.1.0 / 0.17.2.0 为中间版本（0.17.1.0 首次构建后因同版本号无法覆盖安装而改号）；最终 0.17.3.0。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.17.0.0 增量验证（两游戏页面按舞萌统一）

以 UIA 元素名与文本核对（当前路由无法读图，未做肉眼截图比对）：

- 导航：中二侧栏 11 项 = 概览 / New 20 / Best 30 / 全部成绩 / AJ 谱面 / FC 谱面 / Selection 10 / Rating 趋势 / 上传热力 / 单曲聚焦 / 收藏品，与舞萌一一对应。
- 中二 New 20（CollectionBoard）：徽章 `N20 总分  x.xx`，3 列指标（现版本 Rating 总分 / N 张谱面平均得分 / 其中 AJC / AJ 谱面），行 `#01` 起，曲绘 + 标题 + 曲师 + 难度名 + 等级 + 定数 + FC 族徽章 + 得分 + 评级 + Rating + "RATING"，无类型徽章、无 "DX RATING"。
- 中二 AJ 谱面：徽章 `AJ / AJC  n`、指标（AJC / AJ 谱面、其中 AJC、其中 AJ）；本账号曲库无 AJC/AJ，显示空态「暂无 AJ 谱面 / 暂无 AJC / AJ 记录。」。中二 FC 谱面：徽章 `FC 谱面  2`、指标（2 FC 及以上谱面、2 其中 FC、0 其中 Full Chain）、行 `#01`/`#02` 带 FC 徽章。
- 中二 Selection 10：行 `#01`…`#04`，有难度名/等级/定数徽章与 `OP 75.8` 副行，无 "DX RATING"。
- 舞萌 Best 15：模板新增定数徽章（`定数 13.6`）与 FS 徽章（`SYNC`）正常显示，RATING 胶囊与 `DX RATING` 不变。
- 舞萌概览：`DX Rating 14162`（玩家 RATING，与侧栏 `14162` 同源）；「Rating 构成」卡位于「成绩统计」之后，三格 Best 15 280.87 / 15 首、Best 35 284.26 / 35 首、Selection 10 272.10 / 20 首。
- 错误日志 `prototype-errors.log` 最后写入仍为 12-21，0.17.0.0 运行期间无新异常。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.16.13.0 增量验证（中二好友码 + 两游戏差异复查）

- 数据：`ChuniWidgetStateFactory.FromSnapshot` 会把 `FriendCode` 置 0（小组件不落好友码），因此主窗改读新增的 `App.ChuniFriendCode`（OAuth/开发者快照写入，登出/未绑定/重置清零）。UIA 实测中二名片出现 `Text "好友码"`、`Text "102 2488 2552 6876"`、`Button "隐藏好友码"`；点眼睛后号码变为 `•••• •••• •••• ••••`、按钮名变 `显示好友码`，再点恢复（已恢复为显示状态）。
- 位置与尺寸（UIA 物理像素，150% 缩放）：好友码行 y=875–910，位于身份区（头像/名字/称号/同步/统计 chip，结束于 y≈833）正下方、`OVER POWER`（y=956）之上，即名片下方第一行，与舞萌一致；详情区 ScrollViewer rect=(1302,860,713,251)、`VerticallyScrollable=False`、`VerticalViewSize=100%`（内容完整放下，无卡内滚动条）；统计 chip 为 `等级 Lv.51` / `角色等级 Lv.11` / `总游玩 375`（y=797）。舞萌名片仍为 `好友码` + `隐藏好友码`，未受影响。
- 本轮验证以 UIA 元素名与几何为准（当前路由无法读图，未做肉眼截图比对）。
- 差异复查：见 README「0.16.13.0 … 复查结论」表（身份区字号、名片下方内容、卡片构成、列表页框架、指标卡、行序号、Selection 行、导航、徽章/页脚、侧栏 RATING、中二内部两套行、空状态/页脚、死代码）。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.16.12.0 增量验证（切换卡主题文字/中二亮色、Mica、拖拽）

- 主题：UIA 在设置中把「外观」从跟随系统切到浅色，再切回跟随系统（后台 UIA，不抢焦点）。浅色截图 `theme-light-maimai.jpg`：选中舞萌为亮粉底黑字、未选中中二为深灰字；`theme-light-chuni.jpg`：选中中二为亮水绿渐变（#54FADD→#0FE3C4）黑字、未选中舞萌深灰字；浅色窗口背景可见 Mica。深色截图 `chuni-overview-board.jpg`：选中中二亮水绿底白字（#2CF5D5→#00D2BC），未选中舞萌浅灰；`overview-board.jpg`：舞萌亮粉底白字。恢复跟随系统后回到深色。
- Mica：根因 `ApplyTheme` 显式 Light/Dark 设置不透明 Root 背景；改为始终透明并在每次 ApplyTheme 重建 MicaBackdrop。浅色/深色截图背景均有 Mica 浅/深着色。
- 拖拽：代码审查确认旧 `Opacity=0.72` 且无 Z 提升；新 BeginDragVisual 设 `Opacity=1`、`Canvas.ZIndex=1000`、临时不透明卡片底色+强调色描边，Reset 恢复并清除；后台 CUA 指针尝试未能驱动真实拖拽（未移动），未做真实拖动截图，以代码路径为准；应用保持运行。
- Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.16.11.0 增量验证（RATING 纯文字、个人信息卡片留白收紧）

- 0.16.9 试改进：RATING 去背景；RowHeight=144 导致中二成绩统计/Rating 构成及列表底部文字裁切（已弃用）。
- 0.16.10–0.16.11：RowHeight 回 158；舞萌头像 116、原段位/阶级图 70、星标 62；中二头像 108、CLASS 勋章 80、OVER POWER 23、四列统计；舞萌名 23 号 MaxWidth 208，中二名 20 号 MaxWidth 174。实机截图 `overview-board.jpg`、`chuni-overview-board.jpg`：两侧 RATING 均无背景/边框，名字完整；个人信息卡片底边到内容约 15–25px（原先约 60–70px）；中二成绩统计四列、Rating 构成三列底部标签与个人名片统计全部完整显示。UIA：`Text "DX Rating 14162"`（不再有 Border 药丸），`Image "阶级 A5"`。
- Release 0 警告 0 错误；Core 57/57；后端 425/425。更新后应用保持运行，未关闭。

## 0.16.8.0 增量验证（去掉曲名 A-Z 排序）

- `FullScoresPage.xaml` 删除「曲名 A → Z」ComboBoxItem，`FullScoresPage.xaml.cs` 删除 `title` 排序分支与标签。UIA 展开 `成绩排序方式` 实测仅：单曲 Rating 从高到低、达成率 / 分数从高到低、定数从高到低、难度从高到低；无 A → Z。截图 `scores-sort.jpg`。
- 更新安装后重新打开应用并**保持运行**（不再自动关闭）；当前停留在全部成绩页，后端 health ok。
- Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.16.7.0 增量验证（启动淡出、紧凑默认卡片、阶级文案、全部成绩排序）

- 启动淡出：MainWindow.OnStartupCompleted 先构建页面再对 StartupSplash 做 340ms CubicEase(EaseOut) Opacity 1→0 Storyboard，Completed 后才 Collapsed；淡出时 IsHitTestVisible=false。Release 构建通过。
- 默认卡片：RowHeight=158；舞萌概览截图显示名片头像 104、名字 24、段位/阶级原图标 60 高、星标 54；名片底部余量由约 150px 缩小到约 40–50px，成绩统计/Rating 构成等中卡底部余量约 30px。中二概览 Rating 构成标签完整显示（不再被裁切），个人名片统计完整显示。截图 `overview-board.jpg`、`chuni-overview-board.jpg`。
- 文案：舞萌名片 UIA 实测标签「阶级」、图像名 `阶级 A5`；无「友人对战段位」残留。
- 全部成绩排序：UIA 测得 `成绩排序方式` ComboBox；默认「单曲 Rating 从高到低」，切到「曲名 A → Z」后 footer 更新为「当前排序：曲名 A → Z；…」，列表重排（截图 `scores-sort.jpg`）；支持达成率/分数、定数、难度、曲名排序；搜索和排序叠加。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.16.4.0 增量验证（实际游戏段位/CLASS 图标）

- 纠正：0.16.2–0.16.3 的 RankBadgeUi 是 XAML 自绘；本版完全替换为游戏原始图片资源。
- 素材：从 GitHub `Lxns-Network/maimai-prober-frontend`（main 分支 zip）提取 `public/assets/maimai/course_rank/0..23.webp`、`public/assets/maimai/class_rank/0..25.webp`、`public/assets/chunithm/class_emblem/base/1..6.webp`、`medal/1..6.webp`；用 Pillow 转 PNG 共 62 张（2,608,095 字节）放入 `src/FlexScoreboard.App/Assets/Rank/`。核对素材缩略图：course_rank/8 = 八段、class_rank/5 = A5、chunithm medal/4 = IV 勋章。
- 实机 0.16.4：舞萌概览 UIA `Image "段位 八段"`、`Image "友人对战段位 A5"`，画面显示游戏原始橙金八段绶带与粉红 A5 奖章；中二概览显示游戏原 IV 勋章（base=0 省略底条），CLASS 段位标题仍保留；截图 `overview-board.jpg`、`chuni-overview-board.jpg`。
- 包体积因 62 张 PNG 从 59.50MB 增至 62.12MB；Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.16.3.0 增量验证（不存在接口的页面/卡片清理）

- 接口审计：`backend.log` 统计上游请求 `maimai_bests/heatmap/history/player/scores`、`chuni_bests/heatmap/history/player/scores` 均成功；唯一失败类别为 `friends`（404）、`ranking`（404）与 `collections`（500，分别来自 maimai characters / chunithm frames）。对照 OAuth 文档（无 friends API）、maimai 文档（collection_type 仅 trophy/icon/plate/frame）、chunithm 文档（仅 trophy/character/plate/icon）确认这些组合不存在。
- 删除好友页：`FriendsPage.xaml`、`FriendsPage.xaml.cs` 已删除；MainWindow 两个导航数组不再含 `("friends","好友")`，Navigate 两个 switch 删除 `friends` 分支；UIA 实测侧栏只剩 概览/Best 15/Best 35/全部成绩/AP 谱面/FC 谱面/Selection 10/Rating 趋势/上传热力/单曲聚焦/收藏品/设置（中二同理无好友）。
- 收藏品：MaimaiTypes 移除 characters；ChuniTypes 维持 trophies/icons/plates/characters（icons 显示地图头像）。UIA 实测舞萌类型下拉=名牌/头像/头像框/称号（无角色）；中二=名牌/地图头像/称号/角色（无头像框）。舞萌头像框选择后显示 40/共 107 件（过滤随机 2 件后），分类下拉含 全部系列/各系列/デフォルト，无「随机」；中二收藏品共 178 件。截图 `collections-maimai.jpg`、`collections-chuni.jpg`。
- 后端 `GetCollectionsAsync` 改为按游戏校验允许类型：maimai 仅 trophies/icons/plates/frames；chunithm 仅 trophies/icons/plates/characters；新增测试断言 maimai characters 与 chunithm frames 返回 400 invalid_request 且不增加上游请求数。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.16.2.0 增量验证（多页面整理、徽章、主题色、同步间隔、好友诊断）

- 用户与凭据：UIA 实测标题「用户与凭据」、说明「登录后同步玩家数据。」；无「已授权：」与「仅同步本人账号数据。」文本；存在「同步间隔」NumberBox，ValuePattern 30→5→30 成功并持久化 LocalSettings `SyncIntervalMinutes`；主窗 `DispatcherTimer` 每 30s 检查并按间隔自动 `LoadOAuthDataAsync`。截图 `account.jpg`。
- 概览：舞萌/中二标题下无描述；舞萌名片显示 `DX Rating 14162` 徽章、段位绶带「八段」、友人对战奖章「A5」、星标「×194」、好友码；不再显示 AP/FC/搭档觉醒三格；卡片标题为「成绩统计」，含 AP/AP+ 10、FC 谱面 266、成绩总数 1,026（截图 `overview-board.jpg`）。中二名片显示 `CHUNITHM Rating 15.15` 徽章、OVER POWER 25,091.0/进度 22%/B30 15.34/N20 14.85、CLASS 段位奖章、等级 Lv.51/角色等级 Lv.11/总游玩 375；独立 CHUNITHM Rating 卡片已移除，成绩总数只在成绩统计卡显示（`chuni-overview-board.jpg`）。后端快照实测 classRank=5 映射 A5、classRank 25→LEGEND。
- 成绩页面：UIA 文本为「现版本谱面最佳成绩 · 按贡献的 DX RATING 从高到低」；BestScoreCardTemplate 右侧同一行显示 `SSS+`、`DX 306` 徽章与 `DX RATING`；截图 `best15.jpg`。
- 上传热力：无 SubtitleText、无 FooterHost 提示（UIA 首屏不再出现「按日期统计的上传活跃度」或底部提示）；截图 `heatmap.jpg`。
- 收藏品：后端实测舞萌 plates/frames 各有 genre=随机 2 条；应用 ParseItems 过滤随机（随机/random/ランダム），分类选项来自过滤后的条目；中二类型列表不含 frames，icons 标签为「地图头像」。称号普通改为 #B6C0CE/#BBC5D2，银色改为 5 段高对比金属渐变；截图 `collections-maimai.jpg`、`collections-chuni.jpg`。
- 设置：UIA 不再出现「登录 Windows 后只启动本应用…」提示；仅保留开机自启开关/关闭行为；截图 `settings.jpg`。
- 主题色：Windows 当前强调色为紫色，启动后导航选中条、侧栏头像底、徽章、Best15 总分徽章、成绩行 DX 徽章均为紫色（`best15.jpg`）；ThemeService 监听 UISettings.ColorValuesChanged，非 System 主题也刷新 Accent。
- 好友诊断：`GET http://127.0.0.1:5188/api/oauth/friends` 上游 404；lxns OAuth 文档只列 user profile/token，无 friends 路由；不是账号无好友。后端改为 501 `oauth_friends_unavailable`，UIA 实测好友页显示「好友接口不可用」「好友排行接口不可用」及原因（`friends-unavailable.jpg`）。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425（测试更新 class_rank 映射与好友 404→501）。

## 0.15.15.0 增量验证（自定义工具区布局）

- 页面标题右侧改为两行工具区：上行 `可拖动调整位置` 右对齐，下行 `添加` 与 `自定义/完成` 横向并排；`OverviewBoard` 内部旧工具栏移除，添加按钮调用 `Board.ToggleAddPicker()`。
- UIA 实测几何（物理像素）：`可拖动调整位置` rect=(2664,543,150x29)；`添加` rect=(2601,581,101x58)；`完成` rect=(2714,581,101x58)。提示 y 上于按钮，添加 x 位于完成左侧且同高。点击添加展开预览条（`选择要显示的卡片`、`移除卡片 玩家名片` 等 UIA 可见）；中二概览切换后同样出现提示/添加/完成。截图 `overview-customize-mode.jpg`、`chuni-customize-mode.jpg`。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.15.14.0 增量验证（卡片拖动跟手/落点 + 调整大小动画）

- 拖动：`OnCardPointerMoved` 将卡片 `CompositeTransform.TranslateX/Y` 设为指针位移（透明度 0.72 跟随）；`FindWrapperAt` 增加半格+2px 容差并在拖到卡片下方空白时返回末尾卡片；释放点重新命中。CUA 系统输入实测：DX Rating 从中心拖到玩家名片上，顺序变为 rating 在前并重排；再从玩家名片内容区拖回，恢复默认顺序。0.15.12/0.15.13 测试均成功。
- 尺寸动画：`LayoutCards(animate:true)` 记录旧矩形，重排后为每个发生位置/尺寸变化的卡片启动 280ms `CubicEase(EaseOut)` `Storyboard`，动画 `TranslateX/TranslateY/ScaleX/ScaleY`。临时诊断采样（已删除）记录：80ms `sy=0.901`、120ms `0.959`、160ms `0.991`、200ms `1.000`；相邻卡片 `tx` 99.4 → 41.1 → 8.6 → 0.0；证明动画真实运行，不是松手瞬跳。
- 临时诊断 `anim-debug.log` 已删除，最终源码无 `anim-debug` 写入。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.15.11.0 增量验证（实时吸附缩放 + 成绩卡片 % / DX 互换）

- 实时缩放：`OverviewBoard.LayoutCards()` 使用独立占用矩阵重新分配现有 wrapper 的 Grid 行列/跨度，不重建控件；`UpdateResize` 通过 `GetCursorPos` 屏幕坐标差 ÷ `XamlRoot.RasterizationScale` 计算 DIP 位移，按 `Math.Round(dx/cellWidth)`、`Math.Round(dy/RowHeight)` 吸附到小(1×1)/中(2×1)/大(2×2)，档位变化立即调用 `LayoutCards()`，松手仅保存偏好。
- CUA 实测：使用 CUA `drag`（系统输入）把 DX Rating 从「中」向下拖到「大」，松手后卡片成为 2×2，布局即时重排；再用 CUA `mouseMove/toggleMouse`（系统输入）按住右下角手柄从「大」向上拖 190 物理像素，**在鼠标仍按住时**截图（CUA 中途截图）已显示 DX Rating 实时变为「中」(2×1)、橙色边框高亮，AP / FC 与 Best 15 等相邻卡片已实时重排；松手后保持。中途截图证实不是松手才跳变。
- 成绩卡片：`OverviewPage.xaml.cs` 的 `BuildMaimaiRow` 右列主值为按 `MaimaiRankBrush` 着色的 `100.6817%`（13 号加粗），次值为 `DX 306`（10 号次要色）；左列副标题移除重复的达成率。截图 `overview-score-swap.jpg`、`overview-board.jpg`；UIA 文本顺序实测为 `100.6817%` 后接 `DX 306`。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.15.10.0 增量验证（称号对齐、添加预览、手型拖动、边缘拖拽分档缩放）

- 称号对齐：`OverviewPage.xaml.cs`/`ChuniOverviewPage.xaml.cs` 中 `trophy.HorizontalAlignment=Left`；默认截图 `overview-board.jpg` 确认称号与玩家名左对齐且无背景胶囊。
- 自定义模式精简：`OverviewBoard` 移除每卡编辑条、上移/下移/大小/显隐按钮和「自定义模式·可拖动」文字；仅顶部工具栏 `可拖动调整位置` + `添加` 按钮。UIA 列表中自定义模式下不再有 `上移/调整大小/隐藏` 按钮（`调整大小` 仅作为拖拽手柄 Group 名称），只剩 `可拖动调整位置`、`添加卡片` 以及预览按钮。
- 添加预览：点 `添加` 展开真实缩小卡片预览条（全部 6 张舞萌卡片），已添加卡片带橙色边框/`✓ 已添加`，UIA 按钮名 `移除卡片 {title}`；移除 `AP / FC 统计` 后按钮变为 `添加卡片 AP / FC 统计`、卡片从网格消失并自动回填（`overview-preview-removed.jpg`）；点回后恢复（`overview-add-previews.jpg`）。
- 手型光标：自定义模式下卡片内容层不再命中测试，悬停 DX Rating 卡片实测 `GetCursorInfo` 句柄 65567（`IDC_HAND`），侧栏为 65561（箭头）；拖拽中 `PointerMoved` 同样设置手型光标。
- 卡片拖动重排：使用系统鼠标事件从 DX Rating 卡片拖到玩家名片上释放，保存顺序变为 rating 在前（截图实测两卡互换位置/档位），再反向拖动恢复默认顺序。过程中指针捕获与释放点命中检测正常。
- 边缘分档缩放：拖 DX Rating 右下角手柄向下约 180 物理像素→吸附为大（2×2，`v0155-resized-large` 截图可见卡片变为 2×2）；拖右边缘从「小」向右→吸附回「中」；无级缩放未启用，只在松手时按格宽/行高吸附到小/中/大档位。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.15.3.0 增量验证（小组件式概览面板 + 自定义模式 + 好友码隐藏）

- 新增 `Controls/OverviewBoard`：响应式 4 列/2 列网格、行高 186，卡片三种尺寸（小 1×1、中 2×1、大 2×2）；列表卡片内部 ScrollViewer。舞萌 6 张卡（玩家名片、DX Rating、AP/FC、Best15、Best35、Selection10），中二 7 张卡（玩家名片、CHUNITHM Rating、AJ/FC、Rating 构成、Best30、New20、Selection10）。旧 `OverviewCardPreferences` 已删除，新 `OverviewLayoutPreferences` 以 JSON 保存顺序/显示/尺寸。
- 实机 0.15.3.0 默认布局截图 `overview-board.jpg`，中二 `chuni-overview-board.jpg`；卡片列表可独立滚动：UIA 找到 Best15 卡片内部 ScrollPattern（X=1302,Y=1350,713×364）并 `SetScrollPercent(-1,100)` 成功，显示 09–15 行，没有翻页按钮，页面其余卡片不动（`overview-scroll.jpg`）。
- 自定义模式：点右上角按钮后按钮文案变「完成」，所有卡片显示编辑工具条（`自定义模式 · 可拖动` + `上移/下移/调整大小/隐藏/显示` 控件，UIA 可读）；隐藏 `AP / FC 统计` 后其控件变为 `显示 AP / FC 统计`，点完成卡片消失、网格自动重新排布（`overview-board-hidden.jpg`）；重新进入自定义→显示→完成恢复。`调整大小 DX Rating` 中→大→小→中循环成功；`上移 DX Rating` / `下移 DX Rating` 成功换位并恢复。中二概览进入自定义显示对应编辑控件（UIA 列出玩家名片/CHUNITHM Rating/AJ-FC/Rating 构成等控件）。
- 持久化：隐藏 `Selection 10` 并完成→关闭应用→重新启动→概览中 Selection 卡片不再出现；重新进入自定义显示后恢复。LocalSettings 键 `OverviewLayout_maimai` / `OverviewLayout_chunithm`。
- 好友码：眼睛图标按钮 UIA 名称 `隐藏好友码` / `显示好友码`；点击隐藏后文本变为 `•••• •••• •••• ••••`，再点恢复显示；状态保存 `FriendCodeHidden`。称号继续透明背景。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.14.2.0 增量验证（称号去背景 + 概览卡片自定义）

- `OverviewPage.xaml` / `ChuniOverviewPage.xaml`：删除称号外层 `Border Background="#CC1A1F2B" CornerRadius="7" Padding="8,4"`，改为透明背景 TextBlock（保留奖杯色笔刷）；实机截图 `overview-customize.jpg`、`chuni-overview-clean.jpg` 确认称号直接显示在卡片底色上，无胶囊背景。
- 两个概览页标题右上角新增 `自定义` 按钮（UIA 名称 `自定义概览卡片`）；`ContentDialog` 内为 CheckBox 列表：舞萌 5 项（玩家资料、好友码、段位、AP/FC/搭档觉醒、DX Rating 概览），中二 6 项（玩家资料、等级与角色等级、总游玩与成绩总数、CHUNITHM Rating、Rating 构成、AJ/FC 摘要）；点「完成」写入 `OverviewCardPreferences`（LocalSettings key `OverviewCards_Maimai` / `OverviewCards_Chunithm`），点取消不保存；按可见性隐藏卡片，左侧无可见分组时列宽收为 0，全部隐藏显示空态文案。
- 实机验证：打开舞萌概览→自定义对话框→取消好友码与段位→完成后「好友码」「段位」从 UIA 消失、布局重新收拢（`overview-customize-applied.jpg`）；关闭应用重新启动后仍保持隐藏；再次打开对话框重新勾选两项并完成，恢复默认。中二概览打开对话框显示 6 项 CheckBox，取消不修改；标题按钮与称号无背景实机确认。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.14.1.0 增量验证（启动加载画面）

- 原因：MainWindow 构造先按未登录构建导航并 Navigate("account")，InitializeAsync 再分阶段设置 IsAuthenticated、加载数据、触发 OnAuthStateChanged，导致未登录/账号页/概览多次闪现。
- 修复：`App.IsInitializing` 初始 true；`MainWindow` 构造时若初始化中则只显示 `StartupSplash`（#202020 全窗遮罩 + 居中 AppMark 118px），隐藏 Nav 且不创建页面；`OnDataChanged/OnAuthStateChanged` 在 `_startupPending` 期间直接 return；`InitializeAsync` 加 `finally` 设置 `IsInitializing=false` 并调用 `MainWindow.OnStartupCompleted()`，一次性隐藏遮罩、构建导航、SelectInitialNavigation。
- 原生 `SplashScreen.scale-200.png` 改为 1240×600 纯色 (#202020) + 居中白猫，与扩展遮罩一致。
- 实机 0.14.1.0 连续截帧（launch-2..13）：2–5 帧为深色加载画面仅居中白猫；第 6 帧起直接是已登录概览与真实数据（Ｎａｎ☆Ｑｉｎｇ / 14162）；无 AccountPage/未登录状态闪现。截图 `startup-splash.jpg`、`startup-sequence.jpg`。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.14.0.0 增量验证（内置服务生命周期、托盘、关闭行为、开机自启）

- **服务内置/启动**：`build.ps1` 先 `dotnet publish -r win-x64 --self-contained true -p:PublishSingleFile=true` 输出 `src/FlexScoreboard.App/Backend/FlexScoreboard.Backend.exe`，csproj 以 Content 打进 MSIX。`LocalBackendHost` 启动时检查健康；发现旧 PID 先终止，再以 `FLEXSCOREBOARD_BACKEND_URL`、`LXNS_OAUTH_TOKEN_FILE=<LocalState>\oauth-tokens.bin`、`DOTNET_BUNDLE_EXTRACT_BASE_DIR=<LocalState>\backend-runtime` 启动内置 exe；健康响应新增 `pid`。将进程挂到 `CreateJobObject` + `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`；`AppWindow.Closing`/托盘退出同步 `Kill` 后端。
- **登录态延续**：旧 `.tools/backend-run/oauth-tokens.bin` 复制到 `%LOCALAPPDATA%\Packages\FlexScoreboard_swcyrv892x0jw\LocalState\oauth-tokens.bin`；`LocalBackendHost.MigrateLegacyToken` 还支持 `%LOCALAPPDATA%\FlexScoreboard\oauth-tokens.bin` 与 `FLEXSCOREBOARD_LEGACY_TOKEN_FILE`。实测关闭全部后端后从开始菜单冷启动 0.14.0.0：应用自动拉起 `FlexScoreboard.Backend.exe`（PID 45620），`/health=ok`，`/api/oauth/status authenticated=True`，界面显示真实 `Ｎａｎ☆Ｑｉｎｇ / 14162`。
- **关闭行为**：默认 `关闭应用`：点窗口 Close 后 `FlexScoreboard.exe` 与 `FlexScoreboard.Backend.exe` 均消失，`/health` 不可达。切到 `隐藏到托盘` 后点 Close：窗口 `IsWindowVisible=False`，两进程仍在、后端 `/health` 200；设置页截图 `settings-shell.jpg`。
- **托盘**：原生 `TrayIcon` 创建隐藏窗口 `FlexScoreboardTrayWindow-<pid>`，Shell_NotifyIcon 图标出现在溢出窗口（UIA 名称 `Flex 查分板`）。右键菜单实拍 `tray-menu.png` 为 `个人主页 / 设置 / 退出`。实机：菜单选 `设置` 后窗口显示并到设置页；选 `个人主页` 后窗口显示并到概览；选 `退出` 后两进程均退出、后端不可达。
- **开机自启**：manifest 增加 `uap5:StartupTask TaskId=FlexScoreboardStartup`（仅 `FlexScoreboard.exe`，Enabled=false）；SettingsPage 的 `开机自启` ToggleSwitch 经 `StartupTask.GetAsync/RequestEnableAsync/Disable`；实测 TogglePattern Off→On 后系统 StartupTask 注册表键 `...\AppModel\SystemAppData\FlexScoreboard_swcyrv892x0jw\FlexScoreboardStartup` 出现，On→Off 归位；`HKCU\...\Run` 无 FlexScoreboard/服务项。
- **防遗留**：仅 `Stop-Process -Force` 结束 `FlexScoreboard.exe`（模拟崩溃），等待 3 秒后 `FlexScoreboard.Backend.exe` 也被 Job Object 回收，`/health` 不可达；无孤立的服务进程。
- **自动化**：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.13.2.0 增量验证（回退小组件图标误改 + unplated 任务栏图标）

- 回退：0.13.1 误改的 `Game_MaimaiDX.png` / `Game_Chunithm.png` 已恢复为官方国服图标（华立官网 apple-touch-icon 重新下载，64×64 圆形底）；`icons-game-rollback.jpg` 核对恢复后的蓝白猫环/黄蓝企鹅。
- 根因：应用图标 PNG 透明，但缺少 Windows 11 任务栏/开始菜单所需的 target-size unplated 变体，系统回退到 plated 图标并绘制强调色方形底板。已从透明 `Square44x44Logo.scale-200.png` 生成 `Square44x44Logo.targetsize-{16,24,32,48,256}_altform-unplated.png` 与 `..._altform-lightunplated.png` 共 10 个透明文件；全部 alpha 四角=0。
- 打包核对：安装包 `Assets` 含 10 个 targetsize 变体；`makepri dump` 的 `resources.pri` 含 10 项对应资源；预览 `icons-unplated.jpg`。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.13.1.0 增量验证（透明背景图标）

- 核对：应用图标（AppMark/Square150/Square44/StoreLogo/LockScreen/B15_Icon）原本四角 alpha=0、透明底；小组件游戏图标 `Game_MaimaiDX.png`（蓝白圆环底）与 `Game_Chunithm.png`（黄蓝圆底）为纯色/彩色底。重新生成透明版本：舞萌白猫头像（无圆环底），中二企鹅（去除黄蓝圆底/背景）；删除未使用且带深色圆角方块底的 `Icon_FlexScoreboard_*.png`。
- 像素核对：`Game_MaimaiDX.png` 64×64 alpha0=63.0% alpha255=37.0%，四角 alpha 全 0；`Game_Chunithm.png` 64×64 alpha0=55.4% alpha255=44.6%，四角 alpha 全 0；AppMark/Square150/Square44/StoreLogo/B15_Icon 四角 alpha 全 0。预览 `icons-transparent.jpg`。
- 实机 0.13.1.0：主窗标题栏白猫透明显示；WidgetBoard 各卡片标题前猫/企鹅图标无圆形纯色底。截图 `widgets-transparent-icons.jpg`。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.13.0.0 增量验证（舞萌去阶级、移除最近游玩、名称回退）

- **舞萌阶级**：`OverviewPage.xaml` 删除 `阶级` 卡片与 `ClassRankText/ClassRankSubtext`，只留 `段位`；`OverviewPage.xaml.cs` 删除 ClassRank 赋值；`WidgetCards.BuildProfile` 第一组改为 `段位 / 搭档觉醒`；`WidgetRegistry`/manifest 描述去掉阶级。中二 `CLASS 勋章` 保留。真实 UIA：舞萌概览含 `段位`、`段位 · Rank 8`，无 `阶级`；中二概览含 `CLASS 勋章`。截图 `overview-clean.jpg`、`chuni-overview-clean.jpg`、`widgets-clean.jpg`。
- **最近游玩 API 核实**：使用真实 OAuth token 请求 `/api/v0/user/maimai/player/recents`、`/api/v0/user/chunithm/player/recents`（以及 recent/play_history/history 变体）全部 404；`/player/scores` 是各谱面最高分。按用户要求移除功能：删除 `RecentPage.xaml/.cs`、两游戏侧栏入口、`RenderRecent`、两游戏概览最近游玩卡片与 `OnOpenRecentClick`、设置页最近游玩卡片与滑块/NumberBox 代码、`FlexScoreboard_Recent`/`FlexScoreboard_ChuniRecent` 注册与 manifest 定义（16 个定义）；`ChuniListPage`/`FriendsPage` 去掉 recents 分支；`WidgetCards`/`ChuniWidgetCards` 的 `BuildRecent` 不再注册。
- **OAuth 快照**：`OAuthMaimaiSnapshotBuilder`/`OAuthChuniSnapshotBuilder` 不再由最高分推导 `Recents`（始终空列表），警告文案改为 `全部成绩暂未同步，AP 与 FC 可能不完整` / `全部成绩暂未同步，AJ/FC 统计仅包含已同步成绩`；`ChooseFeaturedChart` 改选 Best 15[0]/Best 30[0]（回退 Best35/New20），单曲聚焦标签改「最高分曲目」。真实刷新后 `widget-state.json`：`mai recents=0 recentsTotal=0`、`chuni recents=0 recentsTotal=0`；featured 为 Best15[0] / Best30[0]。
- **真实 WidgetBoard**：安装后无「最近游玩」小组件；舞萌玩家名片只显示 `段位 / 搭档觉醒`，无阶级；中二名片仍有 `CLASS 勋章`；单曲聚焦显示 `最高分曲目`。截图 `widgets-clean.jpg`。
- **名称回退**：`AppBrand.Name` = `Flex 查分板` / `Flex Scoreboard`；双语 resw 与 manifest ms-resource 更新；`Get-StartApps` 显示 `Flex 查分板`；标题栏/设置页 UIA 显示 `Flex 查分板`、`v0.13`；resources.pri 含 `Flex 查分板` / `Flex Scoreboard`。截图 `settings.jpg`。
- **自动化**：Release 0 警告 0 错误；Core 57/57；后端 425/425；卡片探针 `definitions=16 baseVariants=96 fullVariants=24 pageBuilds=817 checks=21077 ALL CARD JSON OK`。

## 0.12.2.0 增量验证（小组件极简翻页键）

- 用户选择方案一：多页卡片底部只显示 `‹`、`1/3`、`›`；单页卡片不显示翻页键。Windows Widgets 基于 Adaptive Cards，无滚轮事件/可滚动容器，无法做滚轮滚动。
- `B15WidgetCard.WrapCard`：`pages > 1` 时生成 3 个 `Action.Execute`：`‹`（`scroll:up`，首页禁用）、`{page+1}/{pages}`（`page:indicator`，始终禁用，只做页码显示）、`›`（`scroll:down`，末页禁用）；`pages == 1` 时完全不生成 `actions`。Provider 只识别 `scroll:up` / `scroll:down`，中间项不会触发翻页。
- 卡片探针：`definitions=18 baseVariants=108 fullVariants=27 pageBuilds=946 checks=24143 ALL CARD JSON OK`；更新断言为多页恰好 3 个控件、单页无 actions、箭头 verb/禁用状态与页码正确。
- **真实 WidgetBoard 宿主验证**：安装 0.12.2.0 后截取 WidgetBoard 窗口（`.tools/shots/v0122-widget-board-verified-s.jpg` → `screenshots/widgets-compact-pager.jpg`）；多页卡片显示紧凑 `‹ 1/3 ›`（箭头按钮宽约 45px，页码宽约 72px），单页「玩家名片」卡片无翻页键。UIAutomation 找到 Best 35 的 `›` 按钮并 Invoke：页码按钮由 `1/3` 变为 `2/3`；再 Invoke `‹` 回到 `1/3`，真实翻页可用。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.12.0.0 增量验证（去除“纯” + 双语更名）

- 文案：`ChuniOverviewPage.xaml` 的 `FC（纯）` → `FC`；`ChuniListPage.xaml.cs` 的 `FC（纯 Full Combo）` → `FC`；全 app 源码 `纯` 检索无残留；实机中二概览 UIA 文本含 `AJC`、`AJ`、`FC`、`Full Chain`、`FC 合计（AJC + AJ + FC）33 · 成绩总数 508`；AJ/FC 页含 `AJC · All Justice Critical`、`AJ · All Justice`、`FC`、`Full Chain`、`FC 合计（AJC + AJ + FC）：33 首`。截图 `chuni-overview-ajfc.jpg`。
- 品牌：新增 `Services/AppBrand.cs`（CurrentUICulture 为 en → `Flex Rhythm Dashboard`，否则 `Flex 音游查分板`）；`Strings/zh-CN/Resources.resw` + `Strings/en-US/Resources.resw` 写入 AppDisplayName/AppDescription；manifest Properties 与 VisualElements DisplayName 用 `ms-resource:AppDisplayName`；`makepri dump` 核对 resources.pri 同时包含 `Flex 音游查分板` 与 `Flex Rhythm Dashboard`。`Get-StartApps` 显示 `Flex 音游查分板`；实机标题栏/设置页 UIA 显示 `Flex 音游查分板`；小组件/页脚/错误文案同步新名。截图 `settings.jpg`。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。lxns侧 OAuth 应用名仍为「Flex 查分板」，需用户在开发者面板自行改名才能让授权页一致。

## 0.11.6.0 增量验证（筛选栏同排 + 跑马灯测量修正）

- `CollectionsPage.xaml` 筛选卡：类型 132px + 分类 220px + 搜索框 MaxWidth=280，三者同一 Grid 行；状态文字单独一行。实机截图 `collections-filters.jpg` 确认同一行且搜索框变短。
- `MarqueeTextBlock.cs` 重写测量：名称放在横向 StackPanel 中无约束布局，以 `_text.ActualWidth` 为真实自然宽度，viewport 使用 `SizeChanged` 的 `e.NewSize.Width` / `Loaded` 的 `ActualWidth`；仅 `natural - viewport > 1.5` 才动画，距离=差值，末帧右缘对齐槽位右缘。上一版（0.11.5）用 detached probe 仍出现约 150px 末尾空档；0.11.6 实机逐帧扫描：起始帧文字右缘约 x=715，末尾保持帧右缘 x=724，槽位右缘约 726；12 帧拼图 `collections-marquee-frames.jpg` 显示完整从「プロジェクト…」滚到「…初音ミク【2】」并回滚。
- 短名称不滚动：0.11.6 中二名牌页，`ノーマル`、`チュウニペンギン`、`Arcaea【1】`、`Arcaea【3】` 在两张相隔约 0.5s/多秒的截图对应名称区域像素差均为 `None`；长名称 `プロジェクトセカイ カラフルステージ！ feat. 初音ミク【2】` 像素差 bbox `(1,22,281,35)` 确认真实移动。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.11.4.0 增量验证（中二 SSS+ 对齐舞萌）

- `GameColors.ChuniRankBrush` 的 SSS+ 改为 `#FFF3A6 → #FFE95C → #FF9E4A → #FF8FD0 → #9ADFFF`，与 `MaimaiRankBrush` 的 SSS+ 完全一致；其它中二档位不变。
- 实机 0.11.4.0：中二「全部成绩」搜索 `恋ひ恋ふ縁`，1,009,375 / 1,009,353 / 1,009,879 / 1,009,880 的 SSS+ 分数显示相同金→橙→粉→青渐变；截图 `chuni-sssp-ranks.jpg`。Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.11.3.0 增量验证（按游戏内评级分组的配色）

- 用户明确分组：SSS+ 保持；SSS 金-黄渐变；SS+~S 黄色；AAA/AA/A 淡红偏粉；BBB/BB/B 偏淡蓝；C 淡蓝；D 灰；中二同理。
- `GameColors.MaimaiRankBrush` / `ChuniRankBrush` 改为：SSS+ 原渐变；SSS `#FFD700→#FFE45C→#FFF176`；SS+/SS/S+/S `#FFE066`；AAA/AA/A `#FFA0B8`；BBB/BB/B `#9AD4FF`；C `#B3E5FF`；D `#9AA3B2`。
- 真实账号截图核对：舞萌 Best 15 上半/下半（SSS+ 金粉渐变、SSS 金→黄、SS+/S+ 黄色）；中二 Best 30（1,007,511 SSS 金→黄；1,007,256/1,001,818 SS+ 与 992,690/991,690 S+ 黄色）。截图 `best15-ranks.jpg`、`best15-ranks-lower.jpg`、`chuni-best30-ranks.jpg`。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.11.2.0 增量验证（全分数段评级配色）

- 问题：Best 15 真实截图中 SS+（99.8280/99.8202/99.5743%）与 SS 仍为近白色，S+ 为橙色，SSS+ 与 SSS 同为金色，未做到每个评级对应各自颜色。
- 修改：`GameColors.MaimaiRankBrush` 全 14 档改为互不相同：SSS+ 金→橙→粉→青渐变、SSS `#FFD700`、SS+ `#E8D060`、SS `#D0D0D0`、S+ `#B8C4E0`、S `#A0A0A0`、AAA `#88AAFF`、AA `#6688EE`、A `#55AA66`、BBB `#B0B6C0`、BB `#9EA4AE`、B `#8C929C`、C `#7C828C`、D `#6E7480`；CHUNITHM 全档已有独立色（SSS+ 彩虹、SSS 金、SS+/SS 浅金、S+/S 浅蓝、AAA 橙、AA 绿、A 蓝、BBB 紫、BB 红、B 浅蓝、C 绿、D 灰）。
- 实机 0.11.2.0（真实账号 NanQing233）Best 15 截图：`100.6817% / 100.7474%`（SSS+）显示金→粉渐变；`100.0015% / 100.1691% / 100.1570%`（SSS）金色；`99.8280% / 99.8202% / 99.5743%`（SS+）浅金；`98.1056% / 98.3392%`（S+）银蓝；`99.93%` 平均达成率（SS+ 色）浅金。截图 `best15-ranks.jpg`、`best15-ranks-lower.jpg`。
- 自动化：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.11.0.0 增量验证（收藏品双选单 + 多列 + 跑马灯）

- **后端**：`LxnsOAuthCollectionProp`/`OAuthCollectionItem` 新增 `Genre`（`genre`）并透传；真实 OAuth：maimai icons 130/130、plates 69/69、frames 109/109 有 genre（如 `しゅわしゅわちほー2`、`イベントちほー`、`10周年記念ちほー2`、`実績`）；中二 icons/plates/characters 上游只返回 id/name，且 catalog 端点对 OAuth 返回 404（已实测），故中二这些类型系列显示 `其他`，不伪造。后端测试 425/425。
- **双选单**：`收藏品类型`（称号/头像/名牌/头像框/角色）+ `称号稀有度`/`收藏品系列`（随类型切换）；真实 UIA：默认称号时第二选单为 `称号稀有度`；切到头像后为 `收藏品系列`，选项如 `全部系列`、`しゅわしゅわちほー2` 等；类型=名牌 + 系列=`イベントちほー (43)` → `显示 40 / 共 43 件`，全部为 `名牌 · イベントちほー`；中二类型=称号 + 稀有度=`金 (1)` → `显示 1 / 共 1 件`，`称号 · 金`；中二类型=角色 → `角色 · 其他`，40/133。
- **多列**：`ItemsGrid` 响应式列；1280 窗口实测 2 列（称号 4 件 2×2、头像 2 列缩略图、名牌 2 列、中二角色 2 列）；用 Win32 拉宽到 2900×1500 实测 3 列（`显示 80 / 共 133 件`，视口自动补页），再恢复窗口。截图 `collections-maimai.jpg`、`collections-icons.jpg`、`collections-series.jpg`、`collections-3col.jpg`、`collections-chuni.jpg`、`collections-trophy-gold.jpg`。
- **跑马灯**：新增 `Controls/MarqueeTextBlock.cs`；真实筛选名牌「東方ダンマクカグラ ファンタジア・ロストちほー その2」到 1 件，在 2 列卡片里截断；间隔 4 秒两张截图的卡片名称区域像素不同（PIL diff bbox `(288,208,657,368)`），裁剪图可见文字从「…グラ ファンタジア」移动到「マクカグラ ファンタジア」，确认真实滚动；UIA 仍返回完整名称。未溢出不启动动画，`Unloaded` 停止。
- **自动化**：Release 0 警告 0 错误；Core 57/57；后端 425/425。

## 0.10.0.0 增量验证（收藏品分类缩略图 / 游戏内评级配色 / 设置精简）

- **收藏品页**：一次加载五类；真实账号舞萌 312 件（称号 4、头像 130、名牌 69、头像框 109；角色 502 当空）、中二 178 件（称号 3、头像 16、名牌 26、角色 133；头像框 502 当空）。分类筛选 `CategoryCombo`（全部/称号·金/银/彩虹/铜/普通/白金/究极/特别/图片/其他/头像/名牌/头像框/角色，带数量）；真实操作：筛选「名牌 (69)」→ 显示 40/69 并有真实名牌缩略图；「头像框 (109)」→ 40/109 缩略图；「角色 (133)」→ 40/133，滚动到底逐次加载到 **133/133**；中二「称号 · 金 (1)」→ 显示 1/1 且仅一条金色称号、无缩略图/颜色指示。称号无图时名称直接金属色；`color=image` 才显示 trophy 横幅；其余类型按 `assets2.lxns.net/{game}/{icon|plate|frame|character}/{id}.png` 加载，失败折叠。截图：`collections-maimai.jpg`、`collections-plates.jpg`、`collections-chuni.jpg`、`collections-characters.jpg`、`collections-trophy-gold.jpg`（可选）。
- **评级配色**：`GameColors.MaimaiRankBrush`（100.0000% → SSS `#FFD700`；SSS+ 亮金渐变；SS+ 铂金；SS 银；S+/S 橙；AAA 粉；AA 绿；A 蓝；BBB 紫；BB 红；B/C/D…）与 `GameColors.ChuniRankBrush`（1,009,000+ SSS+ 彩虹、1,007,500+ SSS 金、1,005,000+ SS+ 浅金、1,000,000+ SS 浅金、990,000+ S+ 浅蓝、975,000+ S 浅蓝、950,000+ AAA 橙…）。`Palette.AchievementBrush` / `ScoreCardView.AchievementForeground` 改为返回 `Brush` 并委托舞萌评级色；更新 `PageUi.ChuniScoreRow`、`ChuniOverviewPage`、`SongFocusPage`（两处）、`FullScoresPage`、`FriendsPage` 的中二/舞萌主分数颜色；Rating 数值仍用 Rating 档位色。真实截图：`overview-ranks.jpg`（舞萌 100.6817% / 100.0269% / 100.5951% 金色系）、`chuni-overview-ranks.jpg`（1,009,090 金色、978,745/998,029/988,711 对应 S/S+ 浅蓝）、`chuni-scores-ranks.jpg`（1,007,511 SSS 金、1,001,818 SS 浅金、1,007,256 SS+ 浅金、992,690 S+ 浅蓝）。
- **设置页**：XAML/CS 精简，无副标题/说明段/当前选择提示/内存说明/关于技术描述；标题「外观」，选项「跟随系统/浅色/深色」；UIA 实测文本仅 `设置 / 外观 / 跟随系统 / 舞萌 DX 最近游玩数量 / 最近游玩显示 10 首 / 查看最近游玩 / Flex 查分板 / v0.10`。截图 `settings.jpg`。
- **其他文案**：AccountPage 删除数据范围卡片，说明缩短；FriendsPage 删除排行长说明，页脚/空态副文案精简。截图 `account.jpg`。
- **自动化**：Release 0 警告 0 错误；Core 57/57；后端 425/425。卡片探针未重跑（widgets 卡片代码未改）；小组件分数仍以 Adaptive Card 命名色显示，未跟随主窗的十六进制评级色。

## 0.9.0.0 增量验证（更名 Flex 查分板 + 真实 OAuth 联调）

- **更名**：`Package.appxmanifest` 的 Properties/Application DisplayName、主窗标题栏与 `Window.Title`、设置页、`WidgetRegistry`/manifest 小组件 DisplayName、B15/其他卡片页脚与未登录占位卡统一为 **Flex 查分板**；包名、可执行文件名、`FlexScoreboard_*` Definition Id、命名空间保持技术兼容。Release 构建 0 警告 0 错误。
- **配置**：`C:\secrets\lxns-oauth.txt`（`应用 ID`/`应用密钥`/授权链接文本）→ `C:\secrets\lxns-oauth.json`（JSON，`icacls` 仅当前用户读取；原 txt 删除；未输出 secret）。后端 `configured=true`，默认 scope `read_player read_user_profile openid profile`。真实授权页确认应用名为「Flex 查分板」，权限为读取玩家数据/读取用户信息/验证用户身份/读取基本资料，无写入/无个人 API 密钥/无邮箱。
- **真实 OAuth 端到端**：通过 App「登录lxns账号」打开真实授权页并点击「授权应用」；首次回调 token 交换与 `/user/profile` 200 成功但本机受限启动上下文写 `%LOCALAPPDATA%\FlexScoreboard` / `C:\secrets` 均 `UnauthorizedAccessException(CreateFile)` → 登录态保存失败。给 `OAuthTokenStore` 加默认路径失败时回退到后端工作目录 `oauth-tokens.bin`（仍 DPAPI 加密，工作目录 `.tools/backend-run`，仅本地开发会话；正常用户环境优先 LocalAppData），重建后端并重新走真实授权：回调成功、`authenticated=true`、用户 `NanQing233`；`POST /api/oauth/refresh` 实测成功（refresh 轮换），后端重启后仍从加密文件恢复登录。
- **真实数据**：主窗显示真实玩家 `Ｎａｎ☆Ｑｉｎｇ / 14162`（舞萌）与 `Ｎａｎ☆Ｑｉｎｇ / 15.15`（中二），18 张小组件 `isSampleData=false, isLoggedOut=false`。全部成绩页真实读取 1,026 条（AP+ 3 / AP 7 / FC 266 / 最高 Rating 306）；收藏品页真实 4 件称号；中二快照 Best30 30 / New20 20 / Selection 10 / Recents 50 / ScoresTotal 508。截图 [flex-real-overview.jpg](screenshots/flex-real-overview.jpg)、[flex-real-account.jpg](screenshots/flex-real-account.jpg)。
- **真实接口限制**：`/api/v0/user/friends` 真实 OAuth 返回 404；`GetFriendsAsync` 改为把 NotFound 映射为空列表（不再 502），好友页显示「共 0 位 / 暂无好友排行记录」；真实好友列表/排行目前不可用，需lxns确认 OAuth 是否开放好友接口。其余 OAuth 端点（player/bests/scores/heatmap/history/collections）真实成功。
- **自动化**：Release 0 警告 0 错误；Core 57/57；后端 425/425。旧 UI/同步脚本仍未更新。

## 0.8.2.0 增量验证（未登录隐藏 RATING 栏）

- `MainWindow.xaml` 给 RATING 行命名 `PaneRatingPanel`；`UpdateProfileChrome` 在未登录/当前游戏未绑定时把整行 `Visibility.Collapsed`，已登录且有数据时恢复 `Visible`。
- 构建：Release 0 警告 0 错误；Core 57/57、后端 425/425。
- 实机 0.8.2.0（后台 UIA/截图）：未登录启动后侧栏仅「当前玩家头像」「未登录」「切换到舞萌 DX」「切换到中二节奏」，没有 RATING 标签也没有「——」；内容仍为账号登录页；小组件状态仍为未登录占位。截图 [loggedout-no-rating.jpg](screenshots/loggedout-no-rating.jpg)。

## 0.8.1.0 增量验证（未登录状态不再显示示例值）

- **改动**：主窗启动先查 OAuth 状态；未登录时侧栏「未登录」+ RATING「——」、菜单仅「登录/设置」、内容区为账号登录页；退出登录调用 `App.HandleLoggedOutAsync` → 主窗回未登录态并把两份小组件状态写为 `IsLoggedOut=true` 的占位（`未登录`、无成绩/无评分），`UpdateWidget` 刷新所有固定小组件；状态文件缺失回退未登录占位而非示例；`B15WidgetCard` 与 `WidgetRegistry` 对 `IsLoggedOut` 返回中性「未登录」卡；已登录但某游戏未绑定显示「未绑定」+「——」与提示页。示例数据仅在显式 `FLEXSCOREBOARD_SAMPLE_MODE=1` 调试或测试工厂中存在，正常启动不加载、不发布示例。
- **自动化**：Release 0 警告 0 错误；Core **57/57**（新增 `LoggedOutStateTests` 3 项：两游戏占位无示例值、JSON 往返保留 `isLoggedOut` 且旧状态缺省 false）；后端 425/425；卡片探针 **18 定义 / 946 次分页构建 / 20435 项检查全过**（新增 18 定义 × 3 尺寸未登录卡含「未登录」且无示例玩家/示例行/示例评分；`B15WidgetCard.Build` 直接入口与缺失状态文件回退均为未登录；变异：让 `CreateLoggedOut` 返回 sample 或恢复缺失回退 sample 时新增断言失败，还原通过）。
- **实机 0.8.1.0（后台 UIA/截图）**：
  1. 未配置 OAuth 启动：侧栏「未登录 / RATING ——」，菜单仅「登录」「设置」，内容为连接账号页；`widget-state.json`/`chuni-widget-state.json` 为 `playerName=未登录, rating=0, isSampleData=false, isLoggedOut=true, best15/best30 空`；`widget-host.log` 全部 18 张 `MainApp UpdateWidget ok ... mode=logged_out`。截图 [loggedout-account.jpg](screenshots/loggedout-account.jpg)。
  2. 临时 mock OAuth 后端 + 模拟 callback 登录，App 重开账号页显示已登录；点「刷新数据」后侧栏变 `OAuth测试舞萌 / 14500`，菜单恢复完整；小组件状态 `isLoggedOut=false`、playerName `OAuth测试舞萌`。截图 [loggedin-overview-mock.jpg](screenshots/loggedin-overview-mock.jpg)。
  3. 点「退出登录」后侧栏回「未登录 / ——」，菜单仅「登录/设置」，状态文件两游戏 `未登录 / isLoggedOut=true / best15=0 / best30=0`；截图 [loggedout-after-logout.jpg](screenshots/loggedout-after-logout.jpg)。
  4. 恢复正常后端（未配置 OAuth）并重开账号页：仍为未登录态与未配置提示。mock 进程/临时 OAuth 后端已停止，最终 5188 为正常未配置后端。
- **未重跑**：旧 UI 冒烟/同步脚本未更新（仍按旧界面/示例流程）；真实 OAuth 登录仍未联调（无 `C:\secrets\lxns-oauth.json`）。

## 0.8.0.0 增量验证（2026-12-20 03:37 后，OAuth）

- **架构切换**：App 账号页移除 QQ/好友码查询，改为 OAuth 登录（登录lxns账号/提交授权码/刷新数据/退出登录）；后端新增 OAuth 2.0 授权码 + PKCE S256、DPAPI 加密令牌存储、自动刷新（本地到期前 + 上游 401 单飞刷新重试）、OAuth 快照与全部成绩/好友排行/收藏品接口；旧开发者端点仅回归保留，App 不调用。
- **自动化**：Release 构建 0 警告 0 错误；Core 54 / 0；后端 **425 / 0**（原 315 + OAuth 新增 110）；App Debug/Release 构建通过；新增 4 个 401-refresh 测试（刷新一次重试成功并保存轮换 token、invalid_grant 清登录、重试仍 401 清登录且只 refresh 一次、8 路并发单飞只 refresh 一次），变异禁用刷新重试 → 4 项失败，还原全绿。未重跑旧 UI 冒烟/小组件同步脚本（依赖旧界面控件与真实开发者账号；OAuth 版需要真实账号，脚本待更新）。
- **Mock 端到端（非真实lxns登录；`.tools/oauth-mock/mock_server.py` 不交付）**：临时后端 5199/5198 验证 PKCE/state/callback、token 文件加密（不含 mock token 明文）、退出登录；过期 access 后自动刷新并重试（mock refresh `-1`→`-2`，snapshot 200，authenticated 保持）；maimai snapshot（rating 14500、best15 2、best35 1、recents 8、apScores 5、fcScores 8、searchScores 8、heatmap 3、featured history 2）、chuni snapshot（best30 2、new20 2、recents 6、AJC 2、FC 5、heatmap 3）；scores/friends/ranking/collections 全部 200。
- **App + Mock 真机验证（0.8.0.0，后台 UIA/截图，未抢焦点）**：将主后端 5188 临时指向 mock OAuth；通过 HTTP 模拟 start+callback 登录后，App「玩家与凭据」显示 `已登录账号 / OAuth测试玩家 / read_player read_user_profile`；点「刷新数据」后主窗与小组件状态变为 `OAuth测试舞萌 14500` / `OAuth测试中二 15.30`；打开新页面：全部成绩（8 条、AP+ 2/AP 3、FC 8、最高 Rating 320）、好友（2 位；单曲好友排行 #1 甲 100.8000%）、收藏品（2 件：测试称号/虹称号）；切中二：全部成绩 6 条（AJC 2/AJ 1/FC 5）、好友排行 #1 甲 AJC、收藏品 银称号 1 件。点「退出登录」后页面回到登录界面、后端 authenticated=false。截图：[oauth-maimai-pages.jpg](screenshots/oauth-maimai-pages.jpg)、[oauth-chuni-scores.jpg](screenshots/oauth-chuni-scores.jpg)、[oauth-chuni-friends.jpg](screenshots/oauth-chuni-friends.jpg)、[oauth-chuni-collections.jpg](screenshots/oauth-chuni-collections.jpg)、[oauth-account-loggedin.jpg](screenshots/oauth-account-loggedin.jpg)、[oauth-account-loggedout.jpg](screenshots/oauth-account-loggedout.jpg)、[oauth-account-unconfigured.jpg](screenshots/oauth-account-unconfigured.jpg)。
- **恢复最终状态**：停止 mock 与临时 OAuth 后端，5188 主后端恢复为正常配置（`C:\secrets\lxns-oauth.json` 不存在 → configured=false），App 重新启动为示例模式；未把 mock 数据留在最终状态。当前本机**没有真实 OAuth 应用配置**，真实lxns登录未联调；配置步骤见 [oauth-setup.md](oauth-setup.md)。
- **限制/差异**：OAuth 前端接口未接 RatingTrend（接口需要 version，无法可靠取得）→ 趋势为空；OAuth maimai bests 无 selections → 舞萌 Selection 为空；Chuni selections 正常；不申请 write_player/read_user_token，无改资料/上传删除成绩。真实lxns OAuth 应用的授权页、回调、令牌刷新、friends/collections 实际响应仍未实测，仅以文档 + 前端源码 + mock 验证；字段形状若与真实后端有差异需联调修正。
- **安全**：旧开发者密钥在本轮之前已泄露，OAuth 流程不读取它；仍需用户轮换/弃用。OAuth client_secret 存 `C:\secrets\lxns-oauth.json`（用户创建，ACL 收紧），token 存 DPAPI 加密文件；无 token/secret 写入日志/界面/状态/安装包。

## 0.7.0.0 增量验证（2026-12-20 01:44 后）

- **开发环境文案/控件清理**：MainWindow 标题栏去掉 ModeBadge/DataSourceNotice；Overview/ChuniOverview 去掉状态徽章、数据来源卡片/页脚；AccountPage 去掉徽章、后端地址、恢复示例按钮、隐私/数据来源卡片；Settings 去掉自动刷新占位；所有页面副标题/页脚/空状态清理lxns/API/后端/真实数据/本地示例/缓存/授权/接口等字样；CollectionBoard 默认空状态改「暂无记录。」；PageUi 主题色等内部名称保留但不显示。后台 UIA 逐页扫描舞萌 11 + 中二 9 页（真实账号状态）：禁用词 0 命中；凭据页/设置页截图核对干净。
- **页面文案对齐/去重复**：ChuniOverview 标题改「概览」；去掉中二概览底部四个快捷按钮（Rating 趋势/上传热力/单曲聚焦/Selection 10）及 Best30/New20/Selection「查看 ›」、AJ/FC「查看明细」，只保留最近游玩「查看全部」；Best30/New20/Trend/Heatmap/Song 与舞萌同口径（详见 README 0.7 节）。
- **Rating 分开映射**：`GameColors.cs` 重写为两套独立调色板/渐变（舞萌 MaimaiRainbow/MaimaiKiwami；中二 ChuniRainbow），阈值仍各自独立；舞萌 14162 → 金色；中二 15.15 → 金色（按当前 NEW/VERSE/X-VERSE 分档 14.50–15.24 金）；中二 15.34（B30 平均）→ 铂金 `#FFF0A8`，与舞萌铂金 `#8FE8FF` 区分。参考：舞萌 DX 2027 分档（RemyWiki/攻略 wiki：14000 金、14500 铂金、15000 虹；舞萌 2027 仍为 CiRCLE 基础，未启用 CiRCLE PLUS 16000 极虹细分但已预留）；中二现行分档（chunithm.org：12.00–13.24 铜、13.25–14.49 银、14.50–15.24 金、15.25–15.99 铂金、16.00+ 彩虹）。
- **称号颜色**：金属渐变（银/金/铂金/彩虹/Image/Special）；补 `special`、`bronze` 映射；概览称号胶囊深色半透明底 `#CC1A1F2B`。上游 API 原值（安全探测）：用户账号 `trophy={"id":5094,"name":"価格は200円","color":"silver"}`；示例 888 为 `theory` rainbow。真机截图「価格は200円」为金属银渐变、清晰可见。若用户在游戏内看到的实际称号色不是银色，则是上游 `trophy.color` 数据差异，需要另找数据源核对。
- **游戏切换卡颜色**：舞萌选中粉色 `#F24C9B` 白字；中二选中蓝绿 `#19C7B5` 深色字；截图 [screenshots/ui-clean-0.7.jpg](screenshots/ui-clean-0.7.jpg)（上：舞萌粉选中 / 下：中二蓝绿选中）。2027 参考：舞萌DX 2027 logo 粉紫（RemyWiki 图已下载核对）、中二节奏 2027 蓝绿主题；官方站点登录墙无法直接下载 2027 图标，未替换现有小组件图标。
- **小组件 Footer/空状态**：18 张 Footer 只显示玩家名（示例也显示示例玩家名，无「离线示例/真实数据/中二节奏/示例数据」）；空状态简化；`未缓存`→`—`；探针更新 footer 期望后重跑：`definitions=18 baseVariants=108 fullVariants=27 pageBuilds=946 checks=20216`，`ALL CARD JSON OK`。
- **0.7 自动化**：Release 构建 0 警告 0 错误，Core 54 / 后端 315 通过；探针全过；后台 UIA 扫描全部 20 个页面无禁用词；真机截图见 `ui-clean-0.7.jpg`（舞萌概览/中二概览/凭据页/设置页）。0.7 未重跑 ui-smoke/live-smoke/widget-sync 脚本（避免重启/抢焦点；这些脚本在 0.5.4 全绿，且部分断言依赖已删除的 dev 控件，需后续按 0.7 UI 更新）。
- **安全事件（必须告知用户）**：本次为核对称号颜色读取上游时，PowerShell `DefaultRequestHeaders.Add` 异常把开发者密钥值打印到本机工具输出；已改用 `TryAddWithoutValidation`，不再重复；**该密钥已暴露，需用户尽快在lxns后台轮换，并更新 `C:\secrets\lxns-developer.key`**。此前 0.4.2 轮换后的密钥同样需再次轮换；仓库/安装包/日志未写入密钥。

## 0.6.0.0 增量验证（2026-12-20 01:25 后）

- **Footer 去游戏名**：中二九张卡片 Footer 不再出现「中二节奏」，改为 `真实数据 · Ｎａｎ☆Ｑｉｎｇ` / `离线示例`；Heatmap 为 `真实数据 · name · 上传活跃，不等于游玩次数` / `离线示例 · 热力为示例数据`；Trend 为 `真实数据 · name` / `离线示例 · 趋势为示例数据`。卡片探针在 0.6.0.0 源码上重跑：`definitions=18 baseVariants=108 fullVariants=27 pageBuilds=946 checks=20216`，`ALL CARD JSON OK`。
- **应用图标完整透明、不再裁切**：全部方形/小图标改用原图完整角色等比缩放 + 透明边距（不再面部裁切）：Square150 300×300 内容 bbox (48,15)-(251,285)、Square44 88×88 (14,4)-(73,83)、AppMark/B15_Icon 64×64 (10,3)-(54,61)、Store 50×50 (8,2)-(42,47)、LockScreen 48×48 (8,2)-(40,45)、24×24 (4,1)-(20,22)，四角 alpha 全为 0；Wide/Splash 为完整角色 + 透明底 + 浅色描边标题。真机标题栏/设置页截图可见完整白猫（[screenshots/settings-light.jpg](screenshots/settings-light.jpg)、[screenshots/app-icon.png](screenshots/app-icon.png)）。
- **外观模式设置**：设置页新增「外观模式」ComboBox（跟随系统/浅色模式/深色模式）；`ThemeService` 保存到 `ApplicationData.LocalSettings["AppThemePreference"]`，`MainWindow.ApplyTheme` 设置 Root.RequestedTheme、背景和标题栏按钮颜色；跟随系统时监听 `UISettings.ColorValuesChanged` 自动切换并刷新当前页。`PageUi.ThemeBrush` 改为按当前有效主题返回浅/深色，修复代码生成页面在强制浅色下的配色。
  - 真机后台 UIA 实测：默认 `跟随系统` → 实际显示深色；切到 `浅色模式` → 提示「当前选择：浅色模式 · 实际显示：浅色」，截图 [screenshots/settings-light.jpg](screenshots/settings-light.jpg)；切到 `深色模式` → 提示「实际显示：深色」；再切回 `跟随系统` → 「实际显示：深色」。浅色下已截图核对概览、上传热力、中二概览、Best 30 页面（`.tools/shots/light-theme-contact-s.jpg`，未入交付）；文字/卡片对比度正常。
  - 最终选择留在「跟随系统」；最终状态两份账号均为真实数据（舞萌 14162、中二 15.15），通过后台 UIA 重新加载。
- **0.6.0.0 自动化**：Release 构建 0 警告 0 错误，Core 54 / 后端 315 通过（[build-final.log](verification/build-final.log)）；卡片探针 946/20216 全过。0.6 未重跑 UI 冒烟与小组件同步脚本（避免重启/抢焦点；这些脚本最后在 0.5.4.0 全绿；0.6 仅改 Footer 文本、图标资源与新增外观设置，Footer 相关脚本匹配已同步改为按来源玩家名/离线示例匹配）。
- **注意**：设置页「关于」卡片版本角标仍显示旧文案 `v0.4 · 本地联调`（未影响功能/包版本 0.6.0.0）；下次可一并更新。

## 结论

- **0.5.4.0 已安装并真机验证**：双游戏主窗（左上玩家卡片→玩家与凭据页、下方舞萌/中二切换卡）、18 张小组件对应页面、Rating/称号游戏配色、透明底应用图标、小组件副标题去游戏名、卡片内翻页按钮。
- **自动化全绿**：核心 54、后端 315、示例 UI 63、舞萌真实 UI 29、舞萌小组件同步 40、中二真实账号同步 40、中二示例回归 40，全部 0 失败；构建 0 警告 0 错误；卡片探针 108 份基础模板 + 946 次分页构建/20216 项检查全过。
- **真机翻页已验证**：medium 卡片（AP/FC、Chuni AJ/FC 等）与 **small ChuniTrend（物理 495×241）** 的翻页按钮可见、可点；点击 `▼ 2/7` 后日志 `OnActionInvoked ... verb=scroll:down` → `UpdateWidget ... page=1`，UIA 读到下一页数据 `12-19 14.12 +0.14` 与 `▲ 2/7` `▼ 3/7`。
- **未验证**：其他类型的 small、large、多实例、浅色/高对比主题；QQ 成功路径；公网部署/商店。

## 1. 最终交付物

| 项目 | 值 |
|---|---|
| 最终 MSIX | `artifacts/msix/FlexScoreboard_0.20.2.24_x64.msix` |
| 显示名 / 版本 | Flex 查分板（英文 Flex Scoreboard） / `0.20.2.24` |
| 大小 | 62,169,298 字节 |
| SHA-256 | `88EACE1C170A0E818FECC16AA010738A079D2D22D919EF0C3BDAF6992A796B85` |
| 签名 | `CN=FlexScoreboard Dev`，指纹 `B926FFEDFD7BD3071784BD56AAF171C0B02FB22D`，开发自签证书 |
| 已安装身份 | `FlexScoreboard_0.20.2.24_x64__swcyrv892x0jw`，`Status=Ok` |
| 已挂载小组件 | 18 张（舞萌 9 + 中二 9）；ChuniTrend 当前 small，其余 medium |
| 后端 | `http://127.0.0.1:5188`，仅回环 |

## 2. 自动化测试

| 套件 | 结果 | 日志 |
|---|---|---|
| 核心单元测试（54） | **54 通过 / 0 失败** | [verification/core-tests.log](verification/core-tests.log) |
| 后端单元测试（315） | **315 通过 / 0 失败** | [verification/backend-tests.log](verification/backend-tests.log) |
| 示例 UI 冒烟（0.5.4.0） | **63 通过 / 0 失败** | [verification/ui-smoke.log](verification/ui-smoke.log) |
| 舞萌真实 UI 冒烟（0.5.4.0） | **29 通过 / 0 失败** | [verification/live-smoke.log](verification/live-smoke.log) |
| 舞萌 9 张小组件同步（0.5.4.0，真实账号） | **40 通过 / 0 失败** | [verification/widgets-all-sync.log](verification/widgets-all-sync.log) |
| 中二 9 张小组件同步（0.5.4.0，真实账号） | **40 通过 / 0 失败** | [verification/chuni-widget-user-sync.log](verification/chuni-widget-user-sync.log) |
| 中二 9 张小组件同步（0.5.4.0，示例 888 回归） | **40 通过 / 0 失败** | [verification/chuni-widget-sync.log](verification/chuni-widget-sync.log) |
| 构建 | 0 警告 / 0 错误，54 + 315 全绿 | [verification/build-final.log](verification/build-final.log) |
| 小组件宿主日志 | 创建/激活/分页/主窗同步 | [verification/widget-host.log](verification/widget-host.log) |

测试口径变化：
- UI 冒烟新增：点击玩家卡片进入「玩家与凭据」、凭据控件可见、中二非数字输入拦截、游戏切换卡切到中二概览再切回舞萌。
- 小组件同步脚本因 18 张卡片触发 UIA 虚拟化，改为 UIA `ScrollPattern` 全量收集卡片文本；日志断言改为全文件扫描。
- 中二小组件检查因副标题去掉游戏名与 small 紧凑布局，改为检查标题/数值/首行/来源标记等尺寸稳健文本；舞萌 Selection 检查不再要求首屏同时出现旧版本首曲（分页后旧版本在后续页），仍校验计数与 DX 首曲。
- 卡片探针更新为递归提取、分页/按钮/页码/clamp/small 紧凑断言（`.tools/card-probe` 不交付）。

## 3. 本轮需求对照与证据

### 3.1 小组件副标题去游戏名

- 中二 9 张副标题去掉「中二节奏 · / 中二节奏 」：Rating / 旧版本平均 Rating / 当前版本平均 Rating / 最近游玩缓存 / 成就统计 / 候选评分对象 / Rating 趋势 / 成绩上传活跃 / 最近游玩单曲。
- 真机截图 [screenshots/widgets-chunithm-final.jpg](screenshots/widgets-chunithm-final.jpg)：BEST 30 下只显示「旧版本平均 Rating」，NEW 20 下「当前版本平均 Rating」；Footer 仍保留「真实数据 · Ｎａｎ☆Ｑｉｎｇ · 中二节奏」来源。
- small 卡片 Header 省略副标题（见 3.2），medium/large 保留去游戏名后的副标题。

### 3.2 缩小后信息可滚动（卡片内翻页）

- 真机实测：Windows Widgets Board 对 Adaptive Card `Container.maxHeight` 不显示滚动条、鼠标滚轮也不滚动；因此改为 `Action.Execute` 翻页按钮。
- Provider：`_scrollPages`/`ScrollPages` 按 widgetId 记录页；`OnActionInvoked` 解析 `scroll:up` / `scroll:down`，重建模板并 `UpdateWidget(..., page=N)`；`OnWidgetContextChanged` 重置页 0；`RefreshAll` 保留当前页。
- 按钮：多页卡片根 `actions` 两个按钮，标题 `▲ x/y` / `▼ x/y`；首末页对应按钮 `isEnabled:false`；单页无 actions。Footer 始终显示。
- medium 实测：0.5.2 点击 AP/FC 的 `▼ 下翻` → `OnActionInvoked 2f475581-... verb=scroll:down`、`UpdateWidget ok ... def=FlexScoreboard_ApFc size=medium page=1`；0.5.3/0.5.4 点击 Chuni AJ/FC `▼ 2/7` → `def=FlexScoreboard_ChuniAjFc size=medium page=1`。
- **small 实测（最终 0.5.4.0）**：ChuniTrend 卡片物理 495×241；截图 [screenshots/widgets-chunithm-final.jpg](screenshots/widgets-chunithm-final.jpg) 底部中间可见 Header `RATING TREND 15.15`、当前行 `12-19 15.14 起点`、Footer、按钮 `▲ 1/7` `▼ 2/7`。UIA 按钮 rect 在卡片内（约 2832,1800），点击后日志 `OnActionInvoked 671e19eb-... verb=scroll:down` → `UpdateWidget ok 671e19eb-... def=FlexScoreboard_ChuniTrend size=small page=1`；UIA 卡片文本变为 `12-19`、`14.12`、`+0.14`、`▲ 2/7`、`▼ 3/7`。
- small 紧凑规则：所有 small Header 只留标题+值；列表/Recent 每页 1 行；Trend/Heatmap 只留当前 1 行；Profile 32px 头像+昵称/称号+1 组字段；Song 单曲行+1 条历史；AP/FC 与 AJ/FC 只留统计；Footer+按钮保留。medium/large 保持完整布局。
- 分页行数：列表 small 1 / medium 3 / large 7；Recent 1/3/5；Trend/Heatmap 1/3/6；Song 历史与曲目明细 1/1/3；Profile small 1 组、medium/large 2 组。
- 探针：`definitions=18 baseVariants=108 fullVariants=27 pageBuilds=946 checks=20216`，`ALL CARD JSON OK`。

### 3.3 所有小组件页面在主窗有对应页面

- 主窗动态菜单：舞萌 11 项（概览、Best 15、Best 35、成绩查询、AP 谱面、FC 谱面、最近游玩、Selection 10、Rating 趋势、上传热力、单曲聚焦）+ 设置；中二 9 项（概览、Best 30、New 20、最近游玩、AJ / FC、Selection 10、Rating 趋势、上传热力、单曲聚焦）+ 设置。
- 新增页面：`SelectionPage`（双游戏）、`TrendPage`（双）、`HeatmapPage`（双）、`SongFocusPage`（双）、`ChuniOverviewPage`、`ChuniListPage`（Best30/New20/Recent/AJFC，参数 tag）。
- 页面真机打开与截图：中二 [screenshots/chunithm-pages-contact.jpg](screenshots/chunithm-pages-contact.jpg)（Best30、New20、最近游玩、AJ/FC、Selection10、Rating趋势、上传热力、单曲聚焦）；舞萌 [screenshots/maimai-pages-contact.jpg](screenshots/maimai-pages-contact.jpg)（真实概览、Selection10、Rating趋势、上传热力、单曲聚焦）。
- 真实数据：中二完整列表 30/20/10/48 条；舞萌真实账号所有页面正常。
- 修正：Chuni Best30 页面副标题从「当前版本曲目最佳成绩」改为「旧版本曲目最佳成绩」。

### 3.4 凭据设置集中到玩家卡片进入的新页面

- 新页面 `AccountPage.xaml(.cs)`：标题「玩家与凭据」；含舞萌好友码/QQ 查询、中二好友码查询、本地后端地址、恢复舞萌/中二示例、数据来源与隐私说明。
- 左上角玩家卡片（Button 名「打开玩家与凭据页面」）点击进入；选中时暖色底 `#33FF8A4C`，**未选中时 Transparent**（初始截图 [screenshots/app-overview-maimai.jpg](screenshots/app-overview-maimai.jpg) 无白色底色）；页面选中截图 [screenshots/app-account.jpg](screenshots/app-account.jpg)。
- `SettingsPage` 只保留最近游玩数量、自动刷新占位、关于；不再含凭据控件。
- UI 冒烟 63 项通过（含凭据页控件、非法输入拦截）；live-smoke 29 项通过（凭据页加载→自动回概览→凭据页恢复示例→回概览）。

### 3.5 玩家卡片下方游戏切换卡

- `PaneHeader` 玩家卡片下方 `GameSwitchSurface` 两个按钮「舞萌 DX」「中二节奏」（AutomationProperties.Name「切换到舞萌 DX」「切换到中二节奏」）。
- 切换后重建 NavigationView 菜单、切换标题栏来源、玩家卡片头像/昵称/Rating 颜色、概览页面（舞萌 `OverviewPage` ↔ 中二 `ChuniOverviewPage`），当前页回到对应概览。
- UI 冒烟：切到中二后 `中二节奏概览`、`离线旅人（中二）`、`14.25`、`OVER POWER` 可见；切回舞萌 `离线旅人`、`14732` 可见；均通过。

### 3.6 Rating 与称号颜色

- 新增 `Presentation/GameColors.cs`（约 33KB，含 `PageUi`/`ChuniUi` 共享 UI 助手）。
- 主窗应用位置：侧栏 `PaneRating`、舞萌概览 `RatingText`/`TrophyText`、中二概览 `RatingText`/`TrophyText`、中二列表页 Rating 色、新页面 Rating/热力/趋势色。
- 真机真实账号：舞萌 Rating 14162 → Gold 金色（[screenshots/app-overview-maimai.jpg](screenshots/app-overview-maimai.jpg)），称号「おしゃま牛乳」→ Gold；中二 Rating 15.15 → Gold 金色，称号「価格は200円」→ silver 银灰（[screenshots/app-overview-chunithm.jpg](screenshots/app-overview-chunithm.jpg)）。后端实测 `maimai trophyColor=Gold`、`chuni trophyColor=silver`。
- 小组件使用 Adaptive Card 枚举近似色：舞萌整体 Rating 色用于 B15/B35/Profile/Trend/Song；中二整体 Rating 色用于 Profile/B30/New20/Trend；Profile 称号按 TrophyColor 着色；Selection/Song 数量/分数不着 Rating 色。

### 3.7 应用图标透明底

- 用户原图 139×185 RGBA，四角 alpha=0；已重新生成全部图标资源，去掉之前加的奶油渐变底/圆角底：
  - `AppMark.png` 64×64、`Square150x150Logo.scale-200.png` 300×300、`Square44x44Logo.scale-200.png` 88×88、`Square44x44Logo.targetsize-24_altform-unplated.png` 24×24、`StoreLogo.png` 50×50、`LockScreenLogo.scale-200.png` 48×48、`ProviderAssets/B15_Icon.png` 64×64：透明底，角色/头像直接显示（小图用面部裁切）。
  - `Wide310x150Logo.scale-200.png` 620×300、`SplashScreen.scale-200.png` 1240×600：透明底 + 角色 + 浅色描边文字 `FlexScoreboard` / `舞萌 DX · 中二节奏`（不再有暖色背景）。
- 实测生成后四角 alpha：Square150/Wide/Splash/24 为 0；面部裁切图角落仅有原贴纸边缘残余 alpha（≤9/255），无底色块。
- 预览：[screenshots/app-icon.png](screenshots/app-icon.png)。

## 4. 真实账号数据（最终状态）

- 舞萌：Ｎａｎ☆Ｑｉｎｇ，Rating 14162，称号 おしゃま牛乳（Gold），B15 4213 / B35 9949，AP 10 / FC 265，Recent 50，Selection 10+10，Trend 1 点，Heatmap 15 天/1420 次，Featured Overdose 历史 1 条。
- 中二：Ｎａｎ☆Ｑｉｎｇ，Rating 15.15，Level 51，OVER POWER 25090.96，CLASS 0/4，总游玩 375，称号 価格は200円（silver），Best30 30（完整平均 15.34，首曲 最終鬼畜妹フランドール・S）、New20 20（完整平均 14.85，首曲 Burn!!!）、Selection 10、Recent 48（首曲 Burn!!! 10-29 15:21）、Trend 1 点（2026-12-19）、Heatmap 7 天/732 次、AJC 0/AJ 3/FC 30/FC 总计 33/FullChain 2/缓存成绩 508、Featured Burn!!! 1,004,986 历史 1 条、warnings=0。
- 中二示例 888（理论值）：Rating 17.41、Best30 30/New20 20、AJC 50、warnings=3，作为空/降级回归夹具。
- 状态文件 `chuni-widget-state.json` 中 `profile.friendCode=0`，不含用户好友码；`widget-state.json` 为舞萌展示数据。

## 5. 安全与清理

- 密钥仅由后端从 `C:\secrets\lxns-developer.key` 读取；客户端/日志/状态/截图/安装包不含密钥；后端日志不记好友码/QQ/请求路径/上游正文。
- 旧密钥泄漏已轮换；当前文件为轮换后新密钥。
- 最终 `artifacts/msix` 仅保留 `FlexScoreboard_0.5.4.0_x64.msix`、`FlexScoreboard.Dev.cer`、`SHA256SUMS.txt`；无旧版本/`stage`；`src/tests/backend` 的 `bin/obj` 已清理。
- `.tools/` 为本地工具目录（dotnet、backend-run、user-assets、shots、card-probe 等），不纳入交付；`backend-run` 运行最新后端（含 TrophyColor 映射）。

## 6. 未验证项与已知限制

1. **滚动形态**：为卡片内 `▲/▼` 翻页按钮，不是手势/滚轮连续滚动；Windows Widgets Board 不支持 Adaptive Card 容器滚动。
2. **small/large 覆盖**：small 仅真机验证 ChuniTrend；其他 17 张的 small 与全部 large、多实例、浅色/高对比主题未逐一真机验收；108 份基础模板结构探针全过不等于视觉验收。
3. **QQ 成功路径**：无真实绑定 QQ 测试号；仅错误映射与单测。
4. **显示**：主窗侧栏/概览长昵称仍省略号截断（截图可见 `Ｎａｎ☆Ｑｉ...`）；长曲名在卡片/列表内截断。
5. **颜色阈值**：来自公开资料，不是lxns API 返回；版本调整需更新 GameColors；小组件仅能用 Adaptive Card 枚举近似，无法精确 hex。
6. **未实现**：中二节奏搜索页；称号/收藏品进度卡；单曲手动选曲；设置持久化；自动刷新/独立刷新按钮；主窗每次启动默认两份示例。
7. **部署**：未部署 VPS、未做 HTTPS/许可/正式签名/商店；本地后端无鉴权限流，只可回环使用。
8. **应用图标**：原图 139×185 小图放大，细节有限；Wide/Splash 透明底浅色描边文字在浅色系统背景对比度可能偏低。

## 7. 下一步

1. 逐一验证其他类型 small 与 large 的按钮/排版；按需微调 pageSize。
2. 绑定测试 QQ 号补成功路径；修复长昵称截断。
3. 补中二搜索、收藏品/称号进度卡、手动选曲、设置持久化与自动刷新。
4. 公网后端、HTTPS、lxns许可、正式签名与商店（后置）。
