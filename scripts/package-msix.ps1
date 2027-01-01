param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$CertificateThumbprint = ''
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$appDir = Join-Path $projectRoot 'src\FlexScoreboard.App'
$manifestPath = Join-Path $appDir 'Package.appxmanifest'
[xml]$manifest = Get-Content -Raw -Encoding UTF8 $manifestPath
$version = [string]$manifest.Package.Identity.Version

$output = Join-Path $projectRoot "src\FlexScoreboard.App\bin\x64\$Configuration\net10.0-windows10.0.19041.0\win-x64"
if (-not (Test-Path (Join-Path $output 'FlexScoreboard.exe'))) {
    throw "找不到 $Configuration 构建输出。请先运行 scripts\build.ps1 -Configuration $Configuration。"
}

function Find-SdkTool([string]$name) {
    $command = Get-Command $name -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (Test-Path $kits) {
        $candidate = Get-ChildItem $kits -Directory |
            Sort-Object Name -Descending |
            ForEach-Object { Join-Path $_.FullName "x64\$name.exe" } |
            Where-Object { Test-Path $_ } |
            Select-Object -First 1
        if ($candidate) { return $candidate }
    }
    throw "未找到 $name.exe，请安装 Windows SDK。"
}

$makeAppx = Find-SdkTool 'makeappx'
$signTool = Find-SdkTool 'signtool'
$artifacts = Join-Path $projectRoot 'artifacts\msix'
$stage = Join-Path $artifacts 'stage'
$msix = Join-Path $artifacts "FlexScoreboard_${version}_x64.msix"
New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
if (Test-Path $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null

# Stage a clean loose-layout copy. PDBs, the build recipe and the publish scratch folder
# are not package payload. The COM widget provider is inside FlexScoreboard.exe itself.
Copy-Item -Path (Join-Path $output '*') -Destination $stage -Recurse -Force
# License and third-party notices are distribution documents, not PRI resources.
# Stage them here so the build stays warning-free and the MSIX carries them verbatim.
Copy-Item -LiteralPath (Join-Path $projectRoot 'LICENSE') -Destination (Join-Path $stage 'LICENSE.txt') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'licenses') -Destination (Join-Path $stage 'licenses') -Recurse -Force
Get-ChildItem $stage -Filter '*.pdb' -File -Recurse | Remove-Item -Force
Get-ChildItem $stage -Filter '*.appxrecipe' -File | Remove-Item -Force
$publishScratch = Join-Path $stage 'publish'
if (Test-Path $publishScratch) { Remove-Item -LiteralPath $publishScratch -Recurse -Force }

Write-Host "==> MakeAppx $version"
& $makeAppx pack /d $stage /p $msix /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'makeappx pack 失败，请查看上方输出。' }

$cert = if ($CertificateThumbprint) {
    Get-Item "Cert:\CurrentUser\My\$CertificateThumbprint" -ErrorAction Stop
} else {
    Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object Subject -eq 'CN=NanQing' |
        Select-Object -First 1
}
if (-not $cert) {
    throw '未找到 CN=NanQing 的本机代码签名证书。请先创建并信任开发证书，详见 README。'
}

Write-Host "==> SignTool $($cert.Thumbprint)"
& $signTool sign /fd SHA256 /sha1 $cert.Thumbprint $msix | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'signtool sign 失败。' }

$hash = (Get-FileHash $msix -Algorithm SHA256).Hash
Set-Content -Path (Join-Path $artifacts 'SHA256SUMS.txt') -Encoding ASCII -Value "$hash *$(Split-Path $msix -Leaf)"
Write-Host "MSIX: $msix"
Write-Host "SHA256: $hash"
