# Flex Scoreboard 设计规则

## 成绩卡片（Best 15/35、AP/FC、中二 Best 30/New 20/AJ/FC）

- 标题、艺术家和徽章优先保证完整；标题/艺术家最多两行。卡片 `Padding=10`、`MinHeight=112`、封面 64；序号 32 叠在曲绘左上角，必须有实色底（顶层用 RankBackground，其余用 AppSurfaceStrongBrush），禁止透明压在花曲绘上。
- 封面、文本、评分三列都 `VerticalAlignment=Center`；不要给徽章面板设额外 `MinHeight`，否则徽章少时底部空白会把文本视觉中心顶上。
- 右侧评分列 `MinWidth=120`、Auto 列按内容增长；评级 `MinWidth=32`、数值 `MinWidth=42`，说明 7px，`DX RATING` / `RATING` 与评级、数值同行。禁止用固定 `Width` 把 `SSS+` 挤成 `SS+`。
- 徽章使用 `BadgeWrapPanel` 按各自内容宽度换行；不要用 `VariableSizedWrapGrid`（会按首项等宽裁切）或 `WrapPanel`（本 WinUI SDK 的 XAML 编译器不暴露）。
- 列表使用响应式 Grid + Auto 行：每行高度取该行最高卡片，短卡片不全局预留两行文字；最小列宽约 480，窄窗口单列拉满，不设 `MaxWidth`。
- 紧凑成绩行同样使用 `BadgeWrapPanel`，并预留两行徽章高度（模板中间列 `MinHeight=90`；FullScores 代码行同值），避免等高布局裁掉后续长行。
- 原因：旧布局把中间列挤到约 172 逻辑像素，标题被截断，六个徽章硬排成三行；单列卡片又被 560 上限截空。
