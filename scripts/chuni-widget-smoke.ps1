param(
    [string]$ChuniFriendCode = '888888888888888',
    [string]$BackendUrl = 'http://127.0.0.1:5188'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class ChuniWidgetWin32 {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindow(string cls, string title);
}
'@

$script:Passed = 0
$script:Failed = 0
$script:Defs = @('FlexScoreboard_ChuniProfile','FlexScoreboard_ChuniB30','FlexScoreboard_ChuniNew20','FlexScoreboard_ChuniRecent','FlexScoreboard_ChuniAjFc','FlexScoreboard_ChuniSelection','FlexScoreboard_ChuniTrend','FlexScoreboard_ChuniHeatmap','FlexScoreboard_ChuniSong')

function Write-Check([string]$message, [bool]$ok) {
    if ($ok) { $script:Passed++; Write-Host "PASS  $message" }
    else { $script:Failed++; Write-Host "FAIL  $message" }
}

function Get-AllNames([System.Windows.Automation.AutomationElement]$root) {
    $names = [System.Collections.Generic.List[string]]::new()
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    for ($i = 0; $i -lt $all.Count; $i++) {
        $name = $all.Item($i).Current.Name
        if ($name) { $names.Add($name) }
    }
    return $names
}

function Get-BoardNames([System.Windows.Automation.AutomationElement]$board) {
    $set = [System.Collections.Generic.HashSet[string]]::new()
    $all = $board.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $sp = $null
    for ($i = 0; $i -lt $all.Count; $i++) {
        $obj = $null
        if ($all.Item($i).TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern, [ref]$obj)) {
            $candidate = [System.Windows.Automation.ScrollPattern]$obj
            if ($candidate.Current.VerticallyScrollable) { $sp = $candidate; break }
        }
    }
    if (-not $sp) {
        foreach ($name in (Get-AllNames $board)) { [void]$set.Add($name) }
        return @($set)
    }
    $sp.SetScrollPercent(-1, 0)
    Start-Sleep -Milliseconds 450
    foreach ($name in (Get-AllNames $board)) { [void]$set.Add($name) }
    for ($step = 0; $step -lt 20; $step++) {
        $before = $sp.Current.VerticalScrollPercent
        $sp.Scroll([System.Windows.Automation.ScrollAmount]::NoAmount, [System.Windows.Automation.ScrollAmount]::LargeIncrement)
        Start-Sleep -Milliseconds 450
        foreach ($name in (Get-AllNames $board)) { [void]$set.Add($name) }
        if ([math]::Abs($sp.Current.VerticalScrollPercent - $before) -lt 0.2) { break }
    }
    $sp.SetScrollPercent(-1, 100)
    Start-Sleep -Milliseconds 450
    foreach ($name in (Get-AllNames $board)) { [void]$set.Add($name) }
    return @($set)
}

function Wait-Until([scriptblock]$condition, [int]$timeoutMs = 6000) {
    $deadline = (Get-Date).AddMilliseconds($timeoutMs)
    while ((Get-Date) -lt $deadline) {
        try { $result = & $condition; if ($result) { return $result } } catch { }
        Start-Sleep -Milliseconds 250
    }
    return $null
}

function Get-MainWindow {
    return Get-Process -Name FlexScoreboard -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
        Select-Object -First 1
}

function Get-MainRoot {
    $proc = Wait-Until { Get-MainWindow } 10000
    if (-not $proc) { throw 'FlexScoreboard main window was not found.' }
    return [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
}

function Find-Element([System.Windows.Automation.AutomationElement]$root, [string]$name, [string]$type) {
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    for ($i = 0; $i -lt $all.Count; $i++) {
        $e = $all.Item($i)
        $ct = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
        if ($e.Current.Name -eq $name -and (-not $type -or $ct -eq $type)) { return $e }
    }
    return $null
}

function Invoke-MainButton([System.Windows.Automation.AutomationElement]$root, [string]$name) {
    $button = Wait-Until { Find-Element $root $name 'Button' } 5000
    if (-not $button) { throw "Button not found: $name" }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 400
}

function Select-MainNav([System.Windows.Automation.AutomationElement]$root, [string]$name) {
    $item = Wait-Until { Find-Element $root $name 'ListItem' } 5000
    if (-not $item) { throw "Navigation item not found: $name" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 700
}

function Set-MainEdit([System.Windows.Automation.AutomationElement]$root, [string]$name, [string]$value) {
    $edit = Wait-Until { Find-Element $root $name 'Edit' } 5000
    if (-not $edit) { throw "Edit not found: $name" }
    $edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value)
    Start-Sleep -Milliseconds 300
}

function Show-WidgetBoard {
    $tray = [System.Windows.Automation.AutomationElement]::FromHandle([ChuniWidgetWin32]::FindWindow('Shell_TrayWnd', $null))
    $button = $null
    $all = $tray.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    for ($i = 0; $i -lt $all.Count; $i++) {
        $e = $all.Item($i)
        if ($e.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button -and $e.Current.Name -like '小组件*') { $button = $e; break }
    }
    if (-not $button) { throw 'Taskbar widgets button not found.' }
    $toggle = $button.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    if ($toggle.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::Off) {
        $toggle.Toggle()
        Start-Sleep -Seconds 2
    }
    $boardProcess = Wait-Until { Get-Process -Name WidgetBoard -ErrorAction SilentlyContinue | Select-Object -First 1 } 5000
    if (-not $boardProcess -or $boardProcess.MainWindowHandle -eq [IntPtr]::Zero) { throw 'WidgetBoard window not found.' }
    return [System.Windows.Automation.AutomationElement]::FromHandle($boardProcess.MainWindowHandle)
}

function Get-LocalState {
    $pkg = Get-AppxPackage 'FlexScoreboard'
    return Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalState"
}

function Read-ChuniState([bool]$expectSample, [int]$timeoutMs = 15000) {
    $statePath = Join-Path (Get-LocalState) 'chuni-widget-state.json'
    $deadline = (Get-Date).AddMilliseconds($timeoutMs)
    while ((Get-Date) -lt $deadline) {
        try {
            $state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
            if ([bool]$state.isSampleData -eq $expectSample -and $state.playerName) { return $state }
        } catch { }
        Start-Sleep -Milliseconds 300
    }
    return $null
}

function Get-Checks($state) {
    $checks = [System.Collections.Generic.List[object]]::new()
    function Add-Check([string]$label, [string[]]$patterns) {
        $checks.Add([pscustomobject]@{ Label = $label; Patterns = $patterns })
    }
    $rating = ([double]$state.rating).ToString('0.00')
    $profile = $state.profile
    Add-Check '中二玩家名片' @('CHUNITHM', [regex]::Escape($rating), [regex]::Escape([string]$state.playerName), [regex]::Escape([string]$profile.trophy), 'CLASS 勋章')
    $avg30 = if ($state.best30.Count -gt 0) { (@($state.best30) | ForEach-Object { [double]$_.rating } | Measure-Object -Average).Average.ToString('0.00') } else { $rating }
    Add-Check '中二 Best 30' @('BEST 30', [regex]::Escape($avg30), [regex]::Escape([string]$state.best30[0].title))
    $avg20 = if ($state.new20.Count -gt 0) { (@($state.new20) | ForEach-Object { [double]$_.rating } | Measure-Object -Average).Average.ToString('0.00') } else { $rating }
    Add-Check '中二 New 20' @('NEW 20', [regex]::Escape($avg20), [regex]::Escape([string]$state.new20[0].title))
    if ($state.recentsTotal -gt 0) {
        Add-Check '中二最近游玩' @('RECENT', [regex]::Escape("$($state.recentsTotal) 首"), [regex]::Escape([string]$state.recents[0].chart.title))
    } else {
        Add-Check '中二最近游玩' @('RECENT', '暂无最近游玩缓存')
    }
    Add-Check '中二 AJ / FC' @('AJ / FC', [regex]::Escape([string]$state.fcTotalCount), 'AJC', 'CHAIN')
    if ($state.selectionTotal -gt 0 -and $state.selections.Count -gt 0) {
        Add-Check '中二 Selection 10' @('SELECTION 10', [regex]::Escape([string]$state.selectionTotal), [regex]::Escape([string]$state.selections[0].title))
    } else {
        Add-Check '中二 Selection 10' @('SELECTION 10', '暂无 Selection 10 缓存')
    }
    if ($state.ratingTrend.Count -gt 0) {
        Add-Check '中二 Rating 趋势' @('RATING TREND', [regex]::Escape($rating))
    } else {
        Add-Check '中二 Rating 趋势' @('RATING TREND', '暂无 Rating 趋势数据')
    }
    $heatTotal = 0
    foreach ($day in $state.uploadHeatmap) { $heatTotal += [int]$day.count }
    if ($state.uploadHeatmap.Count -gt 0) {
        Add-Check '中二上传热力' @('UPLOAD HEATMAP', [regex]::Escape([string]$heatTotal))
    } else {
        Add-Check '中二上传热力' @('UPLOAD HEATMAP', '暂无上传热力数据')
    }
    if ($state.featuredSongProgress) {
        $featuredTitle = [string]$state.featuredSongProgress.chart.title
        Add-Check '中二单曲聚焦' @('SONG FOCUS', [regex]::Escape($featuredTitle))
    } else {
        Add-Check '中二单曲聚焦' @('SONG FOCUS', '暂无最近游玩或最佳成绩可展示')
    }
    return $checks
}

function Test-Widgets([string]$phase, $state, [int]$timeoutMs = 14000) {
    $checks = Get-Checks $state
    $missing = @{}
    $deadline = (Get-Date).AddMilliseconds($timeoutMs)
    $names = @()
    while ((Get-Date) -lt $deadline) {
        try {
            $board = Show-WidgetBoard
            $names = Get-BoardNames $board
            $missing.Clear()
            foreach ($check in $checks) {
                $ok = $true
                foreach ($pattern in $check.Patterns) {
                    if (-not ($names | Where-Object { $_ -match $pattern })) { $ok = $false; break }
                }
                if (-not $ok) { $missing[$check.Label] = $true }
            }
            if ($missing.Count -eq 0) { break }
        }
        catch { }
        Start-Sleep -Milliseconds 500
    }

    $sourceMarker = if ($state.isSampleData) { '离线示例*' } else { "真实数据 · $($state.playerName)*" }
    $sourceOk = [bool]($names | Where-Object { $_ -like $sourceMarker })
    Write-Check "$phase：九张中二节奏小组件显示当前来源标记" $sourceOk
    foreach ($check in $checks) {
        Write-Check "$phase：$($check.Label) 卡片内容已同步" (-not $missing.ContainsKey($check.Label))
    }
}

function Assert-ChuniLogs([string]$mode) {
    $logPath = Join-Path (Get-LocalState) 'logs\widget-host.log'
    $tail = Get-Content -LiteralPath $logPath -ErrorAction SilentlyContinue
    $missing = @()
    foreach ($def in $script:Defs) {
        $hit = $tail | Where-Object { $_ -match "MainApp UpdateWidget ok .* def=$def .* mode=$mode" }
        if (-not $hit) { $missing += $def }
    }
    Write-Check "中二节奏 $mode 刷新时，九张卡片全部收到 UpdateWidget" ($missing.Count -eq 0)
    if ($missing.Count -gt 0) { Write-Host "  未收到：$($missing -join ', ')" }
}

try {
    $health = Invoke-RestMethod -Uri "$BackendUrl/health" -TimeoutSec 5
    Write-Check "本地后端在线 -> $($health.status)" ($health.status -eq 'ok')
    $request = @{ mode = 'friendCode'; value = $ChuniFriendCode } | ConvertTo-Json
    $snapshot = Invoke-RestMethod -Uri "$BackendUrl/api/chunithm/snapshot" -Method Post -ContentType 'application/json' -Body $request -TimeoutSec 60
    Write-Check "后端返回中二节奏快照（$($snapshot.player.name) / Rating $($snapshot.player.rating)）" ([bool]$snapshot.player.name)

    Get-Process -Name FlexScoreboard -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
        Stop-Process -Force
    Start-Sleep -Milliseconds 800
    $pkg = Get-AppxPackage 'FlexScoreboard'
    Start-Process explorer.exe "shell:AppsFolder\$($pkg.PackageFamilyName)!App"
    $main = Get-MainRoot
    Start-Sleep -Seconds 3

    $sampleState = Read-ChuniState $true 10000
    Write-Check '主窗启动后，中二节奏共享状态已发布（示例）' ([bool]$sampleState)
    if ($sampleState) { Test-Widgets '中二示例启动' $sampleState }
    Assert-ChuniLogs 'sample'

    Invoke-MainButton $main '打开玩家与凭据页面'
    Set-MainEdit $main '中二节奏好友码' $ChuniFriendCode
    Invoke-MainButton $main '获取中二节奏数据'
    $loaded = Wait-Until {
        $names = Get-AllNames $main
        if ($names | Where-Object { $_ -like '已连接中二节奏数据*' }) { return $true }
        return $false
    } 45000
    Write-Check '主窗设置页成功加载中二节奏数据' ([bool]$loaded)

    $realState = Read-ChuniState $false 15000
    Write-Check '中二节奏真实快照已发布到共享状态' ([bool]$realState)
    if ($realState) {
        $stateOk = ([math]::Abs([double]$realState.rating - [double]$snapshot.player.rating) -lt 0.001) -and
            ($realState.playerName -eq [string]$snapshot.player.name) -and
            ([int]$realState.best30Total -eq $snapshot.best30.Count) -and
            ([int]$realState.new20Total -eq $snapshot.new20.Count) -and
            ([int]$realState.selectionTotal -eq $snapshot.selections.Count) -and
            ([int]$realState.recentsTotal -eq $snapshot.recents.Count) -and
            ([int]$realState.ratingTrend.Count -eq $snapshot.ratingTrend.Count) -and
            ([int]$realState.uploadHeatmap.Count -eq $snapshot.uploadHeatmap.Count)
        Write-Check '中二节奏共享状态与后端快照一致（Rating/Best30/New20/Selection/Recent/趋势/热力）' $stateOk
        Test-Widgets '中二真实数据' $realState
    }
    Assert-ChuniLogs 'real'

    Invoke-MainButton $main '恢复中二节奏示例数据'
    $sampleState2 = Read-ChuniState $true 15000
    Write-Check '中二节奏已恢复示例共享状态' ([bool]$sampleState2)
    if ($sampleState2) { Test-Widgets '中二恢复示例' $sampleState2 }
    Assert-ChuniLogs 'sample'
}
catch {
    Write-Check "中二节奏小组件同步测试异常：$($_.Exception.Message)" $false
}

Write-Host ''
Write-Host "通过 $($script:Passed)，失败 $($script:Failed)"
if ($script:Failed -gt 0) { exit 1 }
