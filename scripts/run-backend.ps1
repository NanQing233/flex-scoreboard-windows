param(
    [string]$KeyFile = 'C:\secrets\lxns-developer.key',
    [int]$Port = 5188
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$repoRoot = Split-Path -Parent $projectRoot
$toolsRoot = Join-Path $repoRoot '.tools'

$localDotnet = Join-Path $toolsRoot 'dotnet\dotnet.exe'
if (Test-Path $localDotnet) {
    $dotnet = $localDotnet
    $env:DOTNET_ROOT = Join-Path $toolsRoot 'dotnet'
    $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
}
else {
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $command) { throw '未找到 .NET SDK。请安装 .NET 10 SDK，或把便携 SDK 放在仓库 .tools\dotnet。' }
    $dotnet = $command.Source
}

if (-not (Test-Path -LiteralPath $KeyFile)) {
    throw "找不到密钥文件：$KeyFile。请把开发者密钥放在受保护的位置，或通过 -KeyFile 指定。"
}

$env:LXNS_API_KEY_FILE = (Resolve-Path -LiteralPath $KeyFile).Path
$env:FLEXSCOREBOARD_BACKEND_URL = "http://127.0.0.1:$Port"
$env:DOTNET_CLI_HOME = Join-Path $toolsRoot 'dotnet-home'
$env:NUGET_PACKAGES = Join-Path $toolsRoot 'nuget-packages'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $toolsRoot 'nuget-http-cache'
$env:TEMP = Join-Path $toolsRoot 'temp'
$env:TMP = $env:TEMP
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_NOLOGO = '1'
$env:MSBUILDDISABLENODEREUSE = '1'
foreach ($path in @($env:DOTNET_CLI_HOME, $env:NUGET_PACKAGES, $env:NUGET_HTTP_CACHE_PATH, $env:TEMP)) {
    New-Item -ItemType Directory -Path $path -Force | Out-Null
}

Write-Host "==> 启动 Flex Scoreboard 本地后端：http://127.0.0.1:$Port（仅回环监听）"
& $dotnet run --project (Join-Path $projectRoot 'backend\FlexScoreboard.Backend\FlexScoreboard.Backend.csproj') -c Debug --no-launch-profile
exit $LASTEXITCODE
