param(
    [Parameter(Mandatory = $true)][string]$FriendCode,
    [string]$BackendUrl = 'http://127.0.0.1:5188'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class WidgetSyncWin32 {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindow(string cls, string title);
}
'@

$script:Passed = 0
$script:Failed = 0
$script:Defs = @('FlexScoreboard_B15','FlexScoreboard_Profile','FlexScoreboard_B35','FlexScoreboard_Recent','FlexScoreboard_ApFc','FlexScoreboard_Selection','FlexScoreboard_Trend','FlexScoreboard_Heatmap','FlexScoreboard_Song')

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
    $tray = [System.Windows.Automation.AutomationElement]::FromHandle([WidgetSyncWin32]::FindWindow('Shell_TrayWnd', $null))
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

function Read-WidgetState([bool]$expectSample, [int]$timeoutMs = 12000) {
    $statePath = Join-Path (Get-LocalState) 'widget-state.json'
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
    Add-Check 'Best 15' @('BEST 15', [regex]::Escape([string]$state.best15Total), [regex]::Escape([string]$state.best15[0].title))
    Add-Check '玩家名片' @('PLAYER', [regex]::Escape([string]$state.rating), [regex]::Escape([string]$state.profile.courseRankName), [regex]::Escape([string]$state.profile.classRankName), [regex]::Escape([string]$state.profile.trophy))
    Add-Check 'Best 35' @('BEST 35', [regex]::Escape([string]$state.best35Total), [regex]::Escape([string]$state.best35[0].title))
    Add-Check '最近游玩' @('RECENT', [regex]::Escape("$($state.recentsTotal) 首"), [regex]::Escape([string]$state.recents[0].chart.title))
    Add-Check 'AP / FC' @('AP / FC', 'AP / AP\+ 谱面', 'AP\+', 'FC 总计', [regex]::Escape([string]$state.apCount), [regex]::Escape([string]$state.fcCount))
    Add-Check 'Selection 10' @('SELECTION 10', [regex]::Escape("$($state.dxSelections.Count)+$($state.standardSelections.Count)"), [regex]::Escape([string]$state.dxSelections[0].title))
    if ($state.ratingTrend.Count -gt 0) {
        Add-Check 'Rating 趋势' @('RATING TREND', [regex]::Escape([string]$state.rating), [regex]::Escape("$($state.ratingTrend.Count) 个记录点"))
    } else {
        Add-Check 'Rating 趋势' @('RATING TREND', '暂无 Rating 趋势数据')
    }
    $heatTotal = 0
    foreach ($day in $state.uploadHeatmap) { $heatTotal += [int]$day.count }
    if ($state.uploadHeatmap.Count -gt 0) {
        Add-Check '上传热力' @('UPLOAD HEATMAP', '活跃天数', '最长连续', '单日最多', '最近活跃日期', [regex]::Escape([string]$heatTotal))
    } else {
        Add-Check '上传热力' @('UPLOAD HEATMAP', '暂无上传热力数据')
    }
    $featuredTitle = [string]$state.featuredSongProgress.chart.title
    Add-Check '单曲聚焦' @('SONG FOCUS', '最近游玩单曲', [regex]::Escape($featuredTitle))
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

    $sourceOk = [bool]($names | Where-Object { $_ -like $(if ($state.isSampleData) { '离线示例*' } else { '真实数据*' }) })
    Write-Check "$phase：九张小组件均显示当前状态的来源标记" $sourceOk
    foreach ($check in $checks) {
        $ok = -not $missing.ContainsKey($check.Label)
        Write-Check "$phase：$($check.Label) 卡片内容已同步" $ok
    }
}

function Assert-DefinitionLogs([string]$mode) {
    $logPath = Join-Path (Get-LocalState) 'logs\widget-host.log'
    $tail = Get-Content -LiteralPath $logPath -ErrorAction SilentlyContinue
    $missing = @()
    foreach ($def in $script:Defs) {
        $hit = $tail | Where-Object { $_ -match "MainApp UpdateWidget ok .* def=$def .* mode=$mode" }
        if (-not $hit) { $missing += $def }
    }
    Write-Check "主窗 $mode 刷新时，九张小组件全部收到 UpdateWidget" ($missing.Count -eq 0)
    if ($missing.Count -gt 0) { Write-Host "  未收到：$($missing -join ', ')" }
}

try {
    $health = Invoke-RestMethod -Uri "$BackendUrl/health" -TimeoutSec 5
    Write-Check "本地后端在线 -> $($health.status)" ($health.status -eq 'ok')
    $request = @{ mode = 'friendCode'; value = $FriendCode } | ConvertTo-Json
    $snapshot = Invoke-RestMethod -Uri "$BackendUrl/api/player/snapshot" -Method Post -ContentType 'application/json' -Body $request -TimeoutSec 60
    Write-Check '后端返回真实玩家快照（含 Selection / 趋势 / 热力 / 单曲历史）' ([bool]$snapshot.player.name)

    Get-Process -Name FlexScoreboard -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
        Stop-Process -Force
    Start-Sleep -Milliseconds 800
    $pkg = Get-AppxPackage 'FlexScoreboard'
    Start-Process explorer.exe "shell:AppsFolder\$($pkg.PackageFamilyName)!App"
    $main = Get-MainRoot
    Start-Sleep -Seconds 3

    $sampleState = Read-WidgetState $true 10000
    Write-Check '主窗启动示例数据后，共享状态已发布' ([bool]$sampleState)
    if ($sampleState) { Test-Widgets '示例启动' $sampleState }
    Assert-DefinitionLogs 'sample'

    Invoke-MainButton $main '打开玩家与凭据页面'
    Set-MainEdit $main '好友码' $FriendCode
    Invoke-MainButton $main '获取玩家信息'
    $realOverview = Wait-Until {
        $names = Get-AllNames $main
        if ($names -contains [string]$snapshot.player.rating) { return $true }
        return $false
    } 45000
    Write-Check '主窗成功刷新为真实玩家数据' ([bool]$realOverview)

    $realState = Read-WidgetState $false 12000
    Write-Check '真实快照已发布到共享小组件状态' ([bool]$realState)
    if ($realState) {
        $stateOk = ([int]$realState.rating -eq [int]$snapshot.player.rating) -and
            ($realState.playerName -eq [string]$snapshot.player.name) -and
            ($realState.dxSelections.Count -eq $snapshot.dxSelections.Count) -and
            ($realState.standardSelections.Count -eq $snapshot.standardSelections.Count) -and
            ($realState.ratingTrend.Count -eq $snapshot.ratingTrend.Count) -and
            ($realState.uploadHeatmap.Count -eq $snapshot.uploadHeatmap.Count) -and
            ($realState.recentsTotal -eq $snapshot.recents.Count)
        Write-Check '共享状态与后端真实快照一致（评分/Selection/趋势/热力/Recent）' $stateOk
        Test-Widgets '真实数据' $realState
    }
    Assert-DefinitionLogs 'real'

    Invoke-MainButton $main '打开玩家与凭据页面'
    Invoke-MainButton $main '恢复本地示例数据'
    $sampleOverview = Wait-Until {
        $names = Get-AllNames $main
        if ($names -contains '离线旅人') { return $true }
        return $false
    } 10000
    Write-Check '主窗恢复示例数据' ([bool]$sampleOverview)

    $sampleState2 = Read-WidgetState $true 12000
    if ($sampleState2) { Test-Widgets '恢复示例' $sampleState2 }
    Assert-DefinitionLogs 'sample'
}
catch {
    Write-Check "多小组件同步测试异常：$($_.Exception.Message)" $false
}

Write-Host ''
Write-Host "通过 $($script:Passed)，失败 $($script:Failed)"
if ($script:Failed -gt 0) { exit 1 }
