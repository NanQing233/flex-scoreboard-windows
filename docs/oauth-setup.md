# lxns OAuth 应用配置（一次性）

Flex Scoreboard 现在使用 **OAuth 2.0（授权码 + PKCE）** 读取登录者自己的舞萌 DX / 中二节奏数据。你需要在lxns开发者面板创建一个 OAuth 应用，并把应用的 `client_id` / `client_secret` 放到本机后端读取的配置文件里。**不要**把这两个值写进代码、README、日志或提交到任何仓库。

## 1. 创建 OAuth 应用

1. 用你的lxns账号登录开发者面板：<https://maimai.lxns.net/developer>
2. 新建 OAuth 应用：
   - 应用名称：`Flex Scoreboard`（显示在授权页）
   - 应用描述 / 图标：可留空或自行填写
   - 回调地址：`http://127.0.0.1:5188/oauth/callback`
   - 应用权限：勾选 `read_player`、`read_user_profile`
     - 如需显示lxns账号身份，可再勾选 `openid`、`profile`（`email` 不是必需）
     - **不要**勾选 `write_player`、`read_user_token`
3. 保存后获得 `client_id` 和 `client_secret`。

> 如果面板只允许 HTTPS 回调，或回调地址填不进去：本项目后端也支持手动粘贴授权码（登录后在应用里点“提交授权码”）。可把应用配置为“无回调地址”，启动登录后把lxns页面显示的授权码粘贴回应用即可；仍建议优先使用本地 `http://127.0.0.1:5188/oauth/callback`。

## 2. 写入本机配置

创建 `C:\secrets\lxns-oauth.json`（UTF-8）：

```json
{
  "client_id": "你的 client_id",
  "client_secret": "你的 client_secret",
  "redirect_uri": "http://127.0.0.1:5188/oauth/callback"
}
```

- `redirect_uri` 必须与开发者面板里登记的完全一致（包括端口和末尾路径）。
- 文件只给当前 Windows 用户可读（`C:\secrets` 目录 ACL 已收紧；可用 `icacls C:\secrets\lxns-oauth.json /inheritance:r /grant:r "%USERNAME%:R"` 检查）。
- 也可以用环境变量 `LXNS_OAUTH_CLIENT_ID`、`LXNS_OAUTH_CLIENT_SECRET`、`LXNS_OAUTH_REDIRECT_URI`，或 `LXNS_OAUTH_CONFIG_FILE` 指定其它配置文件路径。

## 3. 重启后端并登录

```powershell
# 停止旧后端，再启动（示例）
pwsh -NoProfile -File .\maimai-widget\scripts\run-backend.ps1
```

1. 打开 Flex Scoreboard，点左上角玩家卡片进入「玩家与凭据」。
2. 点击「登录lxns账号」，浏览器会打开lxns授权页；登录并同意授权。
3. 授权完成后浏览器跳回 `http://127.0.0.1:5188/oauth/callback`，本机会显示“授权成功，请返回 Flex Scoreboard”，应用会自动同步你的舞萌 DX 与中二节奏数据。
4. 如果浏览器没有自动返回，把授权页面显示的授权码粘贴到应用内的输入框，点「提交授权码」。

## 4. 令牌与隐私

- 后端只在内存与本机用户目录的 DPAPI 加密文件中保存 OAuth 令牌；应用界面、小组件状态、日志和安装包都不包含 access_token / refresh_token / client_secret。
- access_token 约 15 分钟过期，refresh_token 30 天且每次刷新会轮换；旧 refresh_token 立即失效，请不要复制/共享令牌文件。
- 在应用里点「退出登录」会清除本地令牌；你也可以在lxns账号设置中撤销 Flex Scoreboard 的授权。
- 只读取当前登录账号本人的数据；朋友/好友排行榜只显示lxns好友关系内且对方允许展示的资料，不再支持输入 QQ 或好友码查询陌生人。
