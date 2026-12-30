const $ = id => document.getElementById(id);
const host = window.fsw;

async function refresh() {
  if (!host) {
    $('notice').textContent = '请在 Flex 查分板中打开这个页面。';
    return;
  }
  const [player, settings, scores] = await Promise.all([
    host.getPlayer(),
    host.getSettings(),
    host.getScores(6),
  ]);
  const nickname = settings.nickname || 'Flex 玩家';
  const style = settings.style || 'warm';
  document.body.classList.remove('style-cyan', 'style-violet');
  if (style === 'cyan' || style === 'violet') document.body.classList.add('style-' + style);
  $('helloTitle').textContent = `Hello，${nickname}`;
  $('accountName').textContent = player.account?.name || '未登录';
  $('accountMode').textContent = player.authenticated ? '落雪账号已连接' : '当前未登录';
  $('rating').textContent = player.player?.rating ?? '—';
  $('best15').textContent = player.player?.best15Total ?? '—';
  $('best35').textContent = player.player?.best35Total ?? '—';
  $('nickname').value = nickname;
  $('style').value = style;
  $('showAp').checked = settings.showAp !== false;
  $('notice').textContent = `数据来自 Flex 查分板 · ${player.player?.scoresCount ?? 0} 首舞萌成绩`;
  $('scores').replaceChildren(...scores.slice(0, 6).map(score => {
    const row = document.createElement('div');
    row.className = 'score';
    const title = document.createElement('span');
    title.textContent = `${score.title} · ${score.difficulty} ${score.level}`;
    const value = document.createElement('b');
    value.textContent = `${score.achievements.toFixed(2)}%`;
    row.append(title, value);
    return row;
  }));
  if (!scores.length) $('scores').textContent = '暂无成绩。';
}

$('save').addEventListener('click', async () => {
  if (!host) return;
  await host.setSetting('nickname', $('nickname').value.trim() || 'Flex 玩家');
  await host.setSetting('style', $('style').value);
  await host.setSetting('showAp', $('showAp').checked);
  await refresh();
  $('notice').textContent = '设置已保存，重新打开宿主后仍然保留。';
});
$('openGithub').addEventListener('click', () => host?.openUrl('https://github.com/NanQing233/flex-scoreboard-windows'));
$('notify').addEventListener('click', () => host?.notify('Hello 插件已收到一次通知调用'));
refresh().catch(error => { $('notice').textContent = error.message; });
