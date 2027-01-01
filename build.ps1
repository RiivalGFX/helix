# Compiles src\*.cs to bin\<Name>.exe, runs its self-test, exits non-zero on any miss.
# Extra arguments are passed on as the self-test's name filter: build.ps1 box.M
# A running Helix.exe locks its own file; build beside it with: build.ps1 -Name Helix-next
param([string]$Filter = "", [ValidatePattern("^[\w-]+$")][string]$Name = "Helix")
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$bin = Join-Path $root "bin"
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
# Windows' own description of its OCR and picture types. Every Windows 10 and 11 has these files; nothing is installed.
$winmd = Get-ChildItem "$env:WINDIR\System32\WinMetadata" -Filter Windows.*.winmd | ForEach-Object { $_.FullName }
if (-not $winmd) { Write-Output "BUILD FAILED: no Windows metadata in $env:WINDIR\System32\WinMetadata"; exit 1 }
$exe = Join-Path $bin "$Name.exe"
$log = Join-Path $bin "selftest.log"

New-Item -ItemType Directory -Force $bin | Out-Null
foreach ($old in @($exe, $log)) { if (Test-Path $old) { Remove-Item $old -Force } }

$refs = @(
    "System.Drawing.dll", "System.Windows.Forms.dll", "System.Web.Extensions.dll",
    "$fw\System.Runtime.WindowsRuntime.dll", "$fw\System.Runtime.dll", "$fw\System.Threading.Tasks.dll",
    "$fw\System.IO.dll", "$fw\System.Runtime.InteropServices.WindowsRuntime.dll"
) + $winmd
# A response file, because the paths hold spaces and brackets.
$rsp = @("-nologo", "-target:winexe", "-platform:x64", "-optimize+", "-warn:4", "-codepage:65001", "-out:`"$exe`"")
$rsp += $refs | ForEach-Object { "-r:`"$_`"" }
# The picture for the app, when there is one: held inside the exe (Theme.Mark reads it) and made into
# the exe's icon. Without it the app draws its own mark and the exe keeps the plain Windows icon.
$art = Join-Path $root "assets\icon.png"
if (Test-Path $art) {
    Add-Type -AssemblyName System.Drawing
    $ico = Join-Path $bin "app.ico"
    $src = [System.Drawing.Image]::FromFile($art)
    $sizes = 16, 32, 48, 256
    $pngs = foreach ($size in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.DrawImage($src, (New-Object System.Drawing.Rectangle(0, 0, $size, $size)))
        $g.Dispose()
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        , $ms.ToArray()
    }
    $src.Dispose()
    # An .ico file holding one PNG per size.
    $out = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter($out)
    $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$sizes.Count)
    $at = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $side = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
        $w.Write([byte]$side); $w.Write([byte]$side); $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]32)
        $w.Write([int32]$pngs[$i].Length); $w.Write([int32]$at)
        $at += $pngs[$i].Length
    }
    foreach ($png in $pngs) { $w.Write($png) }
    [System.IO.File]::WriteAllBytes($ico, $out.ToArray())
    $rsp += "-resource:`"$art`",icon.png"
    $rsp += "-win32icon:`"$ico`""
}
$rsp += Get-ChildItem (Join-Path $root "src") -Filter *.cs | Sort-Object Name | ForEach-Object { "`"$($_.FullName)`"" }
$rspFile = Join-Path $bin "build.rsp"
[System.IO.File]::WriteAllLines($rspFile, [string[]]$rsp)

& "$fw\csc.exe" "@$rspFile"
if ($LASTEXITCODE -ne 0) { Write-Output "BUILD FAILED"; exit 1 }
Write-Output "BUILD OK"

# A winexe has no console, so the self-test writes its report to a file.
$testArgs = @("--selftest")
if ($Filter) { $testArgs += $Filter }
$p = Start-Process -FilePath $exe -ArgumentList $testArgs -Wait -PassThru
if (Test-Path $log) { Get-Content $log -Encoding UTF8 } else { Write-Output "SELFTEST wrote no report"; exit 1 }
exit $p.ExitCode
