# 编译 GitHub 浏览助手
# 使用 Windows 自带的 .NET Framework 4.x 编译器，无需 Visual Studio

$ErrorActionPreference = 'Stop'

$root  = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc   = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$icon  = Join-Path $root 'assets\icon.ico'
$src   = Join-Path $root 'src\Main.cs'
$dist  = Join-Path $root 'dist'
$out   = Join-Path $dist 'GitHub浏览助手.exe'

if (-not (Test-Path $csc)) {
    throw "找不到 csc.exe，请确认已安装 .NET Framework 4.x：$csc"
}

New-Item -ItemType Directory -Path $dist -Force | Out-Null

$args = @(
    '/target:winexe'
    "/out:$out"
    '/optimize+'
    '/codepage:65001'
    "/win32icon:$icon"
    '/r:System.dll'
    '/r:System.Core.dll'
    '/r:System.Drawing.dll'
    '/r:System.Windows.Forms.dll'
    $src
)

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }

$f = Get-Item -LiteralPath $out
Write-Host "编译成功：$($f.FullName)  ($([math]::Round($f.Length / 1KB, 0)) KB)"
