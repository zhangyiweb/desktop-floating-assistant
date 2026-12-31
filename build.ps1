$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root "src"
$outExe = Join-Path $root "桌面悬浮助手.exe"
$iconPath = Join-Path $srcDir "app.ico"
$qrPath = Join-Path $srcDir "wechat_pay_qr.png"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "未找到 .NET Framework C# 编译器: $csc"
}

$files = Get-ChildItem -Path $srcDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }
if ($files.Count -eq 0) {
    throw "未在 $srcDir 中找到任何 .cs 源码文件"
}

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/unsafe+",
    "/utf8output",
    "/out:$outExe",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll",
    "/r:System.Management.dll"
)

if (Test-Path $iconPath) {
    $argsList += "/win32icon:$iconPath"
}

if (Test-Path $qrPath) {
    $argsList += "/resource:$qrPath,ClashTunWidget.wechat_pay_qr.png"
}

$argsList += $files

Write-Host "正在编译 $($files.Count) 个源码文件 -> $outExe ..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}

$info = Get-Item $outExe
Write-Host "编译成功: $($info.FullName) ($($info.Length) bytes)"
