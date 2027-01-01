param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$repoRoot = $projectRoot
$toolsRoot = Join-Path $repoRoot '.tools'

# The workspace may not have a machine-wide .NET SDK installed. Prefer the local SDK used
# for the prototype, and keep dotnet/NuGet temp state inside the workspace.
$localDotnet = Join-Path $toolsRoot 'dotnet\dotnet.exe'
if (Test-Path $localDotnet) {
    $dotnet = $localDotnet
    $env:DOTNET_ROOT = Join-Path $toolsRoot 'dotnet'
    $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
}
else {
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $command) {
        throw '未找到 .NET SDK。请安装 .NET 10 SDK，或把便携 SDK 放在仓库 .tools\dotnet。'
    }
    $dotnet = $command.Source
}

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

Write-Host "==> 构建 Flex Scoreboard.App ($Configuration, x64)"
$backendPublish = Join-Path $projectRoot 'src\FlexScoreboard.App\Backend'
Write-Host "==> 发布内置本地服务 ($Configuration, win-x64, self-contained)"
if (Test-Path $backendPublish) { Remove-Item -LiteralPath $backendPublish -Recurse -Force }
& $dotnet publish (Join-Path $projectRoot 'backend\FlexScoreboard.Backend\FlexScoreboard.Backend.csproj') `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None -p:DebugSymbols=false -p:NuGetAudit=false `
    -o $backendPublish --nologo -v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $dotnet build (Join-Path $projectRoot 'src\FlexScoreboard.App\FlexScoreboard.App.csproj') `
    -c $Configuration -p:Platform=x64 -p:NuGetAudit=false --nologo -v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (-not $SkipTests) {
    Write-Host '==> 运行核心单元测试（FlexScoreboard.Core.Tests）'
    & $dotnet test (Join-Path $projectRoot 'tests\FlexScoreboard.Core.Tests\FlexScoreboard.Core.Tests.csproj') `
        -c Debug -p:NuGetAudit=false --nologo -v:minimal
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host '==> 构建并测试本地后端（FlexScoreboard.Backend.Tests）'
    & $dotnet test (Join-Path $projectRoot 'backend\FlexScoreboard.Backend.Tests\FlexScoreboard.Backend.Tests.csproj') `
        -c Debug -p:NuGetAudit=false --nologo -v:minimal
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
