param(
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$script:Passed = 0
$script:Failed = 0
$script:Checks = [System.Collections.Generic.List[string]]::new()

function Write-Check([string]$message, [bool]$ok) {
    if ($ok) {
        $script:Passed++
        $script:Checks.Add("PASS  $message")
        Write-Host "PASS  $message"
    }
    else {
        $script:Failed++
        $script:Checks.Add("FAIL  $message")
        Write-Host "FAIL  $message"
    }
}

function Get-AppProcess {
    $proc = Get-Process -Name FlexScoreboard -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
        Select-Object -First 1
    if (-not $proc) { throw 'FlexScoreboard main window was not found.' }
    return $proc
}

$script:Proc = Get-Process -Name FlexScoreboard -ErrorAction SilentlyContinue |
    Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
    Select-Object -First 1
$script:Root = if ($script:Proc) {
    [System.Windows.Automation.AutomationElement]::FromHandle($script:Proc.MainWindowHandle)
} else { $null }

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
    # Do not name this variable $matches: PowerShell's -match operator overwrites
    # the automatic $Matches hashtable, turning the result list into a hash table.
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
        Start-Sleep -Milliseconds 180
    }
    return $null
}

function Wait-Text([string]$name, [int]$timeoutMs = 5000) {
    return Wait-Until { [bool](Get-Element $name) } $timeoutMs
}

function Wait-Regex([string]$pattern, [int]$timeoutMs = 5000) {
    return Wait-Until {
        $hit = Get-ElementsMatching $pattern
        if ($hit.Count -gt 0) { return $hit[0].Current.Name }
        return $null
    } $timeoutMs
}

function Assert-Text([string]$name, [string]$label = $name) {
    $found = [bool](Wait-Text $name)
    Write-Check "$label -> 文本「$name」可见" $found
}

function Assert-Regex([string]$pattern, [string]$label) {
    $hit = Wait-Regex $pattern
    Write-Check "$label -> 匹配 /$pattern/" ([bool]$hit)
}

function Select-Nav([string]$name) {
    $deadline = (Get-Date).AddSeconds(4)
    $item = $null
    while ((Get-Date) -lt $deadline -and -not $item) {
        $item = Get-Element $name 'ListItem'
        if (-not $item) { Start-Sleep -Milliseconds 180 }
    }
    if (-not $item) { throw "Navigation item not found: $name" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 700
}

function Invoke-Button([string]$name) {
    $button = Wait-Until { Get-Element $name 'Button' } 4000
    if (-not $button) { throw "Button not found: $name" }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 650
}

function Set-Keyword([string]$value) {
    $edit = Wait-Until { Get-Element '搜索关键词' 'Edit' } 4000
    if (-not $edit) { throw 'Search keyword edit was not found.' }
    $edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value)
    Start-Sleep -Milliseconds 600
}

function Select-Combo([string]$name, [string]$value) {
    $combo = Wait-Until { Get-Element $name 'ComboBox' } 4000
    if (-not $combo) { throw "ComboBox not found: $name" }
    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Start-Sleep -Milliseconds 300
    $desktop = [System.Windows.Automation.AutomationElement]::RootElement
    $condPid = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $script:Proc.Id)
    $condName = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $value)
    $condType = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ListItem)
    $cond = New-Object System.Windows.Automation.AndCondition($condPid, $condName, $condType)
    $item = $desktop.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if (-not $item) { throw "ComboBox option not found: $value" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 700
}

function Set-RecentSlider([double]$value) {
    $slider = Wait-Until { Get-Element '最近游玩显示数量滑块' 'Slider' } 4000
    if (-not $slider) { throw 'Recent-count slider was not found.' }
    $slider.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).SetValue($value)
    Start-Sleep -Milliseconds 650
}

try {
    if (-not $NoLaunch) {
        $pkg = Get-AppxPackage 'FlexScoreboard'
        # A running main window keeps its in-memory data; restart so the test starts from the sample state.
    Get-Process -Name FlexScoreboard -ErrorAction SilentlyContinue |
            Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
            Stop-Process -Force
        Start-Sleep -Milliseconds 800
        $script:Proc = $null
        $script:Root = $null
        Start-Process explorer.exe "shell:AppsFolder\$($pkg.PackageFamilyName)!App"
        $script:Proc = Wait-Until { Get-AppProcess } 8000
    if (-not $script:Proc) { throw 'FlexScoreboard did not launch.' }
        $script:Root = [System.Windows.Automation.AutomationElement]::FromHandle($script:Proc.MainWindowHandle)
        Start-Sleep -Seconds 2
    }

    Write-Host '=== 概览与个人信息 ==='
    Assert-Text '概览' '启动页标题'
    Assert-Text '离线旅人' '玩家名称'
    Assert-Text 'DX RATING' 'Rating 标题'
    Assert-Text '14732' 'Rating 总值'
    Assert-Text '星海漫游者（示例）' '玩家称号'
    Assert-Text '真皆传' '段位'
    Assert-Text '真皆传・极' '阶级'
    Assert-Text '100 0000 0000 0001' '好友码'
    Assert-Regex '^展示最近 3 首（设置中已选 10 首）' '默认最近设置'

    Write-Host '=== Best 15 ==='
    Select-Nav 'Best 15'
    Assert-Regex '^B15 总分\s+4743$' 'Best 15 页与总分'
    Assert-Text '4743' 'B15 总分值'
    Assert-Text '系ぎて' 'Best 15 第一首'
    Assert-Text 'PANDORA PARADOXXX' 'Best 15 第二首'
    Assert-Text 'AP+' 'Best 15 连击徽章'
    $images = @(Get-ElementsMatching '^系ぎて 占位曲绘$|^PANDORA PARADOXXX 占位曲绘$' 'Image')
    Write-Check 'Best 15 -> 歌曲缩略图 Image 已在 UI 树出现（前两张）' ($images.Count -ge 2)

    Write-Host '=== Best 35 ==='
    Select-Nav 'Best 35'
    Assert-Regex '^B35 总分\s+9989$' 'Best 35 页与总分'
    Assert-Text 'ツギハギスタッカート' 'Best 35 第二首'
    Assert-Text '9989' 'B35 总分值'

    Write-Host '=== AP / FC 列表 ==='
    Select-Nav 'AP 谱面'
    Assert-Regex '^AP / AP\+\s+11$' 'AP 页计数（AP + AP+）'
    Assert-Text '其中 AP+（101.0000%）' 'AP+ 说明'
    Assert-Text '其中 AP（100.0000%）' 'AP 说明'
    Select-Nav 'FC 谱面'
    Assert-Regex '^FC 谱面\s+36$' 'FC 页计数（含 AP / AP+）'
    Assert-Text '其中 FC / FC+' 'FC+ 说明'
    Assert-Text '其中 AP / AP+（也计入 FC）' 'AP 计入 FC 的口径'

    Write-Host '=== 最近游玩（默认） ==='
    Select-Nav '最近游玩'
    Assert-Text '显示 10 首' '最近游玩默认徽章'
    Assert-Text '当前展示最近 10 首，共 50 首本地示例记录' '最近游玩默认说明'

    Write-Host '=== 成绩查询 ==='
    Select-Nav '成绩查询'
    Assert-Text '找到 60 / 60 张谱面' '初始结果数'
    Set-Keyword 'pandora'
    Assert-Text '找到 2 / 60 张谱面' '关键词大小写不敏感（DX + 标准）'
    $pandoraTitles = @(Get-ElementsMatching '^PANDORA PARADOXXX$' 'Text')
    Write-Check '关键词 pandora -> 出现 2 条 PANDORA 谱面' ($pandoraTitles.Count -eq 2)
    Select-Combo '谱面类型' 'DX'
    Assert-Text '找到 1 / 60 张谱面' '关键词 + DX 类型组合筛选'
    Set-Keyword 'zzzz-no-hit'
    Assert-Text '找到 0 / 60 张谱面' '无结果计数'
    Assert-Text '没有匹配的谱面' '空状态提示'
    Invoke-Button '重置筛选'
    Assert-Text '找到 60 / 60 张谱面' '重置恢复全部结果'
    Select-Combo '连击状态' '仅 AP / AP+'
    Assert-Text '找到 11 / 60 张谱面' '仅 AP / AP+ 状态筛选'
    Invoke-Button '重置筛选'
    Assert-Text '找到 60 / 60 张谱面' '再次重置恢复全部结果'

    Write-Host '=== 设置与最近游玩联动 ==='
    Select-Nav '设置'
    Assert-Text '最近游玩显示数量' '设置页标题项'
    Assert-Text '当前设置：最近游玩显示 10 首' '设置页初始值保持默认 10（未在进入时被初始化事件改成 1）'
    Set-RecentSlider 1
    Assert-Text '当前设置：最近游玩显示 1 首' '滑块调到最小 1'
    Set-RecentSlider 50
    Assert-Text '当前设置：最近游玩显示 50 首' '滑块调到最大 50'
    Set-RecentSlider 5
    Assert-Text '当前设置：最近游玩显示 5 首' '滑块调到 5'
    Invoke-Button '查看最近游玩'
    Assert-Text '显示 5 首' '最近游玩徽章即时联动为 5'
    Assert-Text '当前展示最近 5 首，共 50 首本地示例记录' '最近游玩说明即时联动为 5'
    $recentTimes = @(Get-ElementsMatching '^\d{2}-\d{2}\s+\d{2}:\d{2}$' 'Text')
    Write-Check '显示 5 首时 -> UI 树只有 5 条最近游玩时间' ($recentTimes.Count -eq 5)
    Invoke-Button '调整最近游玩显示数量'
    Assert-Text '当前设置：最近游玩显示 5 首' '设置值在同一次运行内保留'
    Invoke-Button '增加'
    Assert-Text '当前设置：最近游玩显示 6 首' 'NumberBox 增加按钮让设置加 1'
    Invoke-Button '减少'
    Assert-Text '当前设置：最近游玩显示 5 首' 'NumberBox 减少按钮让设置减 1'
    Write-Host '=== 玩家卡片 -> 玩家与凭据页面 ==='
    Invoke-Button '打开玩家与凭据页面'
    Assert-Text '玩家与凭据' '点击左上角玩家卡片进入凭据页面'
    Assert-Text '舞萌 DX 玩家信息' '凭据页显示舞萌玩家查询'
    Assert-Text '中二节奏玩家信息' '凭据页显示中二节奏玩家查询'
    Assert-Text '获取玩家信息' '玩家信息获取按钮已启用'
    Assert-Text '获取中二节奏数据' '中二节奏数据获取按钮已启用'

    $lookupEdit = Wait-Until { Get-Element '好友码' 'Edit' } 4000
    if ($lookupEdit) {
        $lookupEdit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('not-a-number')
        Start-Sleep -Milliseconds 300
        Invoke-Button '获取玩家信息'
        Assert-Text '请输入纯数字的好友码或 QQ 号。' '非数字输入在客户端被拦截，不请求后端'
    }
    else {
        Write-Check '凭据页好友码输入框可访问' $false
    }

    $chuniEdit = Wait-Until { Get-Element '中二节奏好友码' 'Edit' } 4000
    if ($chuniEdit) {
        $chuniEdit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('not-a-number')
        Start-Sleep -Milliseconds 300
        Invoke-Button '获取中二节奏数据'
        Assert-Text '请输入纯数字的中二节奏好友码。' '中二节奏非数字输入在客户端被拦截'
    }
    else {
        Write-Check '凭据页中二节奏好友码输入框可访问' $false
    }

    Write-Host '=== 设置影响概览 ==='
    Select-Nav '概览'
    Assert-Regex '^展示最近 3 首（设置中已选 5 首）' '概览反映新的最近设置'
    Assert-Text '14732' '返回概览后 Rating 未变'

    Write-Host '=== 舞萌 / 中二节奏切换卡 ==='
    Invoke-Button '切换到中二节奏'
    Assert-Text 'CHUNITHM RATING' '切换到中二节奏后显示对应概览页'
    Assert-Text '离线旅人（中二）' '中二节奏示例玩家信息'
    Assert-Text '14.25' '中二节奏示例 Rating'
    Assert-Text 'OVER POWER' '中二节奏 OP 展示'
    Invoke-Button '切换到舞萌 DX'
    Assert-Text '离线旅人' '切回舞萌 DX 后显示舞萌玩家'
    Assert-Text '14732' '切回舞萌 DX 后 Rating 正确'
}
catch {
    Write-Check "UI 冒烟脚本异常：$($_.Exception.Message)" $false
}

Write-Host ''
Write-Host "通过 $($script:Passed)，失败 $($script:Failed)"
if ($script:Failed -gt 0) { exit 1 }
