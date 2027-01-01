param(
    [string]$FriendCode = '888888888888888',
    [string]$BackendUrl = 'http://127.0.0.1:5188'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$script:Passed = 0
$script:Failed = 0

function Write-Check([string]$message, [bool]$ok) {
    if ($ok) { $script:Passed++; Write-Host "PASS  $message" }
    else { $script:Failed++; Write-Host "FAIL  $message" }
}

function Get-AppProcess {
    $proc = Get-Process -Name FlexScoreboard -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
        Select-Object -First 1
    if (-not $proc) { throw 'FlexScoreboard main window was not found.' }
    return $proc
}

function Get-Elements {
    return $script:Root.FindAll(
        [System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.Condition]::TrueCondition)
}

function Get-Element([string]$name, [string]$type = '') {
    $all = Get-Elements
    for ($i = 0; $i -lt $all.Count; $i++) {
        $e = $all.Item($i)
        $ct = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
        if ($e.Current.Name -eq $name -and (-not $type -or $ct -eq $type)) { return $e }
    }
    return $null
}

function Get-ElementsMatching([string]$pattern, [string]$type = '') {
    $found = @()
    $all = Get-Elements
    for ($i = 0; $i -lt $all.Count; $i++) {
        $e = $all.Item($i)
        $ct = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
        if ($e.Current.Name -match $pattern -and (-not $type -or $ct -eq $type)) { $found += $e }
    }
    return $found
}

function Wait-Until([scriptblock]$condition, [int]$timeoutMs = 5000) {
    $deadline = (Get-Date).AddMilliseconds($timeoutMs)
    while ((Get-Date) -lt $deadline) {
        try {
            $result = & $condition
            if ($result) { return $result }
        }
        catch {
        }
        Start-Sleep -Milliseconds 200
    }
    return $null
}

function Wait-Text([string]$name, [int]$timeoutMs = 6000) {
    return Wait-Until { [bool](Get-Element $name) } $timeoutMs
}

function Assert-Text([string]$name, [string]$label = $name, [int]$timeoutMs = 6000) {
    $found = [bool](Wait-Text $name $timeoutMs)
    Write-Check "$label -> 文本「$name」可见" $found
}

function Assert-Regex([string]$pattern, [string]$label, [int]$timeoutMs = 6000) {
    $hit = Wait-Until {
        $found = Get-ElementsMatching $pattern
        if ($found.Count -gt 0) { return $found[0].Current.Name }
        return $null
    } $timeoutMs
    Write-Check "$label -> 匹配 /$pattern/" ([bool]$hit)
}

function Select-Nav([string]$name) {
    $item = Wait-Until { Get-Element $name 'ListItem' } 5000
    if (-not $item) { throw "Navigation item not found: $name" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 800
}

function Invoke-Button([string]$name) {
    $button = Wait-Until { Get-Element $name 'Button' } 5000
    if (-not $button) { throw "Button not found: $name" }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 400
}

function Set-Edit([string]$name, [string]$value) {
    $edit = Wait-Until { Get-Element $name 'Edit' } 5000
    if (-not $edit) { throw "Edit not found: $name" }
    $edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value)
    Start-Sleep -Milliseconds 300
}

try {
    # Make sure the local backend is up before touching the UI.
    $health = Invoke-RestMethod -Uri "$BackendUrl/health" -TimeoutSec 5
    Write-Check "本地后端健康检查 -> $($health.status)" ($health.status -eq 'ok')

    # Restart the main app so it begins in the sample mode.
    Get-Process -Name FlexScoreboard -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
        Stop-Process -Force
    Start-Sleep -Milliseconds 800
    $pkg = Get-AppxPackage 'FlexScoreboard'
    Start-Process explorer.exe "shell:AppsFolder\$($pkg.PackageFamilyName)!App"
    $script:Proc = Wait-Until { Get-AppProcess } 10000
    if (-not $script:Proc) { throw 'FlexScoreboard did not launch.' }
    $script:Root = [System.Windows.Automation.AutomationElement]::FromHandle($script:Proc.MainWindowHandle)
    Start-Sleep -Seconds 2

    Assert-Text '离线旅人' '启动时默认为本地示例数据'
    Assert-Text '本地示例数据' '示例模式徽章'

    Write-Host '=== 玩家与凭据页：好友码获取真实玩家 ==='
    Invoke-Button '打开玩家与凭据页面'
    Assert-Text '玩家与凭据' '点击左上角玩家卡片进入凭据页'
    Assert-Text '本地后端' '凭据页显示本地后端'
    Set-Edit '好友码' $FriendCode
    Invoke-Button '获取玩家信息'

    # First request loads the 1 MB public song catalog and may take a while.
    $arrived = Wait-Text '理论值' 45000
    Write-Check '经本地后端获取真实玩家（好友码）并自动回到概览' ([bool]$arrived)
    if (-not $arrived) {
        $texts = @(Get-Elements | ForEach-Object { $_.Current.Name } | Where-Object { $_ })
        Write-Host ('当前界面文本片段：' + (($texts | Select-Object -First 40) -join ' | '))
        throw 'Real player did not appear.'
    }

    Assert-Text '16633' '真实 DX Rating'
    Assert-Text '真实数据 · 本地后端' '概览数据徽章切换为真实数据'
    Assert-Regex '^舞萌 DX · 落雪开发者 API · 本地后端 · \d{2}:\d{2} 更新' '标题栏真实数据提示'
    Assert-Regex '^B15 4921\s+\+\s+B35 11712$' '真实 Rating 构成'
    Assert-Text '暂无最近游玩缓存。落雪接口没有返回 Recent 记录。' '真实模式无 Recent 时的空状态'
    $fifty = @(Get-ElementsMatching '^50$' 'Text')
    Write-Check '真实模式 AP / FC 计数可见（示例玩家均来自详细缓存的 AP+）' ($fifty.Count -ge 2)

    Write-Host '=== 真实数据驱动的各页 ==='
    Select-Nav 'Best 15'
    Assert-Regex '^B15 总分\s+4921$' '真实 Best 15 总分'
    Assert-Text 'Xaleid◆scopiX' '真实 Best 15 曲目'
    $realCover = Wait-Until { Get-ElementsMatching '^Xaleid◆scopiX 曲绘$' 'Image' } 5000
    Write-Check '真实曲绘使用远程 URL（UI 树名称不再是「占位曲绘」）' ([bool]$realCover)

    Select-Nav 'Best 35'
    Assert-Regex '^B35 总分\s+11712$' '真实 Best 35 总分'
    Assert-Text 'PANDORA PARADOXXX' '真实 Best 35 曲目'

    Select-Nav 'AP 谱面'
    Assert-Regex '^AP / AP\+\s+50$' '真实 AP 列表计数（示例玩家全 AP+，接口 404 时回退详细缓存）'
    Select-Nav 'FC 谱面'
    Assert-Regex '^FC 谱面\s+50$' '真实 FC 列表计数（含 AP+）'

    Select-Nav '最近游玩'
    Assert-Text '显示 0 首' '真实模式 Recent 为空时徽章为 0'
    Assert-Text '暂无最近游玩缓存' '真实模式 Recent 空状态卡片'

    Select-Nav '成绩查询'
    Assert-Text '找到 50 / 50 张谱面' '真实缓存搜索初始计数'
    Set-Edit '搜索关键词' 'Xaleid'
    Assert-Text '找到 2 / 50 张谱面' '真实缓存关键词搜索（同一曲目的两个难度）'
    Invoke-Button '重置筛选'
    Assert-Text '找到 50 / 50 张谱面' '真实缓存搜索重置'

    Invoke-Button '打开玩家与凭据页面'
    Assert-Text '已连接真实数据' '凭据页真实数据状态'
    Assert-Regex '^密钥与隐私：' '凭据页密钥与隐私说明'
    Assert-Text '恢复本地示例数据' '真实模式可切回本地示例'

    Invoke-Button '恢复本地示例数据'
    $back = Wait-Text '离线旅人' 8000
    Write-Check '恢复本地示例数据后回到示例概览' ([bool]$back)
    Assert-Text '本地示例数据' '恢复后徽章'
}
catch {
    Write-Check "真实联调脚本异常：$($_.Exception.Message)" $false
}

Write-Host ''
Write-Host "通过 $($script:Passed)，失败 $($script:Failed)"
if ($script:Failed -gt 0) { exit 1 }
