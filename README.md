<h1 align="center">Flex 查分板 for Windows</h1>

<p align="center">
  <img src="src/MaiBoard.App/Assets/AppMark.png" width="112" alt="Flex 查分板" />
</p>

<p align="center">在 Windows 11 上查看舞萌 DX 与中二节奏的成绩，把常看的榜单和单曲进度放进系统小组件<del>广告</del>板。</p>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9N8TTTL920VP?hl=zh-cn&gl=CN&ocid=pdpshare">
    <img src="https://get.microsoft.com/images/zh-cn%20dark.svg" width="200" alt="从 Microsoft Store 获取 Flex 查分板" />
  </a>
</p>

<p align="center">
  <a href="#界面预览">界面预览</a> ·
  <a href="#功能">功能</a> ·
  <a href="#安装">安装</a> ·
  <a href="#技术细节">技术细节</a>
</p>

## 界面预览

<p align="center">
  <a href="docs/screenshots/readme/overview.png"><img src="docs/screenshots/readme/overview.png" width="680" alt="舞萌 DX 概览，包含玩家名片、成绩统计、Rating 构成与双榜" /></a>
</p>

<p align="center">舞萌 DX · 概览</p>

<details>
<summary>中二节奏概览与卡片目录</summary>

<p align="center">
  <a href="docs/screenshots/readme/chuni.png"><img src="docs/screenshots/readme/chuni.png" width="680" alt="中二节奏概览，包含 OVER POWER、等级、Best 30 和 New 20" /></a>
</p>
<p align="center">
  <a href="docs/screenshots/readme/layout.png"><img src="docs/screenshots/readme/layout.png" width="640" alt="概览卡片目录与实时预览" /></a>
</p>

</details>

## 功能

### 双游戏分数查看

舞萌 DX 和中二节奏各自保存概览布局。玩家名片、成绩统计、榜单和趋势都能单独调整大小与位置。常看的成绩可以并排放，较长的曲目列表可以独占一行。

| 内容 | 舞萌 DX | 中二节奏 |
| --- | --- | --- |
| 版本榜单 | Best 15 · Best 35 | New 20 · Best 30 |
| 候选谱面 | Selection 10，区分新旧版本 | Selection 10 |
| 成绩卡 | 达成率、DX 分数、单曲 DX Rating | 得分、单曲 Rating、评级 |
| 成就 | AP+、AP、FC+、FC | AJC、AJ、FC，另标 Full Chain |

<p align="center">
  <a href="docs/screenshots/readme/best15.png"><img src="docs/screenshots/readme/best15.png" width="46%" alt="舞萌 DX Best 15" /></a>
  <a href="docs/screenshots/readme/best30.png"><img src="docs/screenshots/readme/best30.png" width="46%" alt="中二节奏 Best 30" /></a>
</p>

<details>
<summary>舞萌 DX 的 AP 谱面与中二节奏的 New 20</summary>

<p align="center">
  <a href="docs/screenshots/readme/ap.png"><img src="docs/screenshots/readme/ap.png" width="46%" alt="舞萌 DX 的 AP+ 和 AP 谱面" /></a>
  <a href="docs/screenshots/readme/new20.png"><img src="docs/screenshots/readme/new20.png" width="46%" alt="中二节奏的 New 20 榜单" /></a>
</p>

</details>

### 从全部成绩到单曲历史

「全部成绩」支持组合搜索曲名、曲师、难度和等级。排序维度包括单曲 Rating、定数、难度，以及舞萌的达成率和中二的得分。不同难度和谱面类型各有独立的成绩卡，曲绘旁保留评级和达成标记。

「单曲聚焦」把同一张谱面的历次成绩排在一起，标出每次相对上一次的变化。

<p align="center">
  <a href="docs/screenshots/readme/scores.png"><img src="docs/screenshots/readme/scores.png" width="46%" alt="全部成绩的搜索、排序和曲绘列表" /></a>
  <a href="docs/screenshots/readme/track.png"><img src="docs/screenshots/readme/track.png" width="46%" alt="单曲聚焦的曲绘、达成率与历史记录" /></a>
</p>

### 趋势与上传活跃度

Rating 趋势记录总值和各榜单的变化。上传热力按日期汇总落雪收到的成绩记录，展示活跃天数、最长连续活跃天数和每天的上传量。

<p align="center">
  <a href="docs/screenshots/readme/heatmap.png"><img src="docs/screenshots/readme/heatmap.png" width="620" alt="上传热力的活跃天数与每日记录" /></a>
</p>

### Windows 小组件

舞萌和中二分别提供 **13 种小组件**。玩家名片和概览展示账号近况，版本榜单和候选列表展示谱面成绩，单曲聚焦、Rating 趋势与上传热力跟踪近期变化等。

<p align="center">
  <a href="docs/screenshots/readme/widgets.png"><img src="docs/screenshots/readme/widgets.png" width="610" alt="Windows 小组件板上的舞萌 Best 35、中二 Best 30 和 New 20" /></a>
</p>

## 安装

从 [Releases](https://github.com/NanQing233/flex-scoreboard-windows/releases) 下载安装包。应用面向 Windows 11 x64，可根据 Releases 中提供的文件选择一种方式。应用已发布至 Microsoft Store，也可直接从 Microsoft Store 下载。

**通过 MSIX 安装**

1. 下载 `.msix` 安装包和配套的 `.cer` 签名证书。请确认两者来自同一次发布。
2. 右键 `.cer` 文件，选择「安装证书」→ 存储位置选择「本地计算机」→ 证书存储选择「受信任人」，完成导入。此步骤通常需要管理员权限。
3. 双击 `.msix` 文件，按提示安装。

也可以在管理员 PowerShell 中导入证书：

```powershell
Import-Certificate -FilePath .\NanQing.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople
```

若系统提示证书不受信任，请先核对证书发布者和指纹，再继续安装。

**通过 MSI 安装**

Releases 同时提供 `.msi` 文件，直接双击运行，按安装向导完成即可，无需导入签名证书。

## 技术细节

**桌面端**　主窗口使用 C#、.NET 10 和 WinUI 3 构建。两款游戏共用窗口导航、成绩搜索和单曲详情，各自维护榜单、成就类型与概览卡片。舞萌的达成率和中二的整数得分保留各自的精度与显示格式。

**数据同步**　主程序启动本机 ASP.NET Core 服务，由它与落雪查分器 API 通信。服务按游戏整理玩家资料、谱面成绩和历史记录。曲绘根据游戏和曲目 ID 匹配，同一曲目的多张谱面可以复用封面。主窗口支持手动刷新和定时同步，默认间隔为 30 分钟。

**授权与存储**　浏览器完成 OAuth 授权，本地服务使用 Windows DPAPI 在当前用户范围内加密令牌。小组件只读取展示所需的成绩快照，授权令牌单独保管。

**小组件刷新**　舞萌与中二分别写入 `widget-state.json` 和 `chuni-widget-state.json`。每次发布先写临时文件，再替换旧快照，避免小组件读到半份数据。Windows 通过 COM 激活小组件提供程序，由它根据卡片尺寸和当前页生成 Adaptive Card。主窗口和小组件板共用最近一次同步的结果。

| 源码 | 职责 |
| --- | --- |
| [MaiBoard.App](src/MaiBoard.App) | WinUI 3 页面、托盘、主题与本地服务生命周期 |
| [MaiBoard.Core](src/MaiBoard.Core) | 两款游戏的谱面模型、成绩查询和快照转换 |
| [MaiBoard.Backend](backend/MaiBoard.Backend) | 落雪 API、OAuth 会话与本地数据接口 |
| [Widgets](src/MaiBoard.App/Widgets) | 小组件注册、卡片渲染、翻页和刷新通知 |

## 从源码构建

需要 Windows 11 x64、.NET 10 SDK、包含 MakeAppx 和 SignTool 的 Windows SDK，以及 PowerShell 7。在仓库根目录运行：

```powershell
pwsh -File .\scripts\build.ps1 -Configuration Release
pwsh -File .\scripts\package-msix.ps1 -Configuration Release
```

第一步构建 WinUI 应用、发布内置本地服务，并运行核心和后端测试；第二步将输出打包到 `artifacts\msix\`。

**MSIX 必须签名。** 打包脚本会从当前用户的个人证书库中查找发布者与清单一致的代码签名证书，因此清单中的 `CN=NanQing` 不能随意更改。本地调试可以使用同名的自签证书；分发给其他用户时，应使用目标电脑信任的证书。可通过 `-CertificateThumbprint` 指定证书。落雪授权配置见 [OAuth 配置说明](docs/oauth-setup.md)。

## 许可证

[Apache License 2.0](https://github.com/NanQing233/flex-scoreboard-windows/blob/main/LICENSE)

