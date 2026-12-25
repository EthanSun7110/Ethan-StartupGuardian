$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$icoPath = Join-Path $root 'app.ico'
$outExe = Join-Path $root '开机自启守护.exe'

# 1. Generate a crisp shield-with-checkmark icon (.ico with PNG-compressed 64x64 frame)
Add-Type -AssemblyName System.Drawing
$size = 64
$bmp = New-Object System.Drawing.Bitmap($size, $size)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

# Shield shape
$shieldPath = New-Object System.Drawing.Drawing2D.GraphicsPath
$pts = @(
    (New-Object System.Drawing.PointF(32, 4)),
    (New-Object System.Drawing.PointF(56, 13)),
    (New-Object System.Drawing.PointF(54, 34)),
    (New-Object System.Drawing.PointF(44, 51)),
    (New-Object System.Drawing.PointF(32, 60)),
    (New-Object System.Drawing.PointF(20, 51)),
    (New-Object System.Drawing.PointF(10, 34)),
    (New-Object System.Drawing.PointF(8, 13))
)
$shieldPath.AddClosedCurve($pts, 0.18)

$gradBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(0, 4)),
    (New-Object System.Drawing.Point(64, 60)),
    [System.Drawing.Color]::FromArgb(255, 37, 99, 235),
    [System.Drawing.Color]::FromArgb(255, 29, 78, 216)
)
$g.FillPath($gradBrush, $shieldPath)

$borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 191, 219, 254), 2.2)
$g.DrawPath($borderPen, $shieldPath)

# Checkmark inside shield
$checkPen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, 5.2)
$checkPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$checkPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$checkPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
$g.DrawLines($checkPen, @(
    (New-Object System.Drawing.PointF(20, 33)),
    (New-Object System.Drawing.PointF(29, 42)),
    (New-Object System.Drawing.PointF(45, 23))
))

$g.Dispose()
$gradBrush.Dispose()
$borderPen.Dispose()
$checkPen.Dispose()
$shieldPath.Dispose()

# Save as ICO wrapping PNG
$msPng = New-Object System.IO.MemoryStream
$bmp.Save($msPng, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $msPng.ToArray()
$msPng.Dispose()
$bmp.Dispose()

$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
# ICONDIR
$bw.Write([UInt16]0) # reserved
$bw.Write([UInt16]1) # type = icon
$bw.Write([UInt16]1) # count = 1
# ICONDIRENTRY
$bw.Write([Byte]64)  # width
$bw.Write([Byte]64)  # height
$bw.Write([Byte]0)   # color count
$bw.Write([Byte]0)   # reserved
$bw.Write([UInt16]1) # planes
$bw.Write([UInt16]32) # bit count
$bw.Write([UInt32]$pngBytes.Length)
$bw.Write([UInt32]22) # offset (6 + 16)
$bw.Write($pngBytes)
$bw.Dispose()
$fs.Dispose()

Write-Host "Generated icon: $icoPath"

# 2. Compile with .NET Framework 4.x csc.exe
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

$sources = @(
    (Join-Path $root 'Program.cs'),
    (Join-Path $root 'PrivilegeHelper.cs'),
    (Join-Path $root 'GuardianEngine.cs'),
    (Join-Path $root 'AutostartHelper.cs'),
    (Join-Path $root 'Theme.cs'),
    (Join-Path $root 'Views.cs'),
    (Join-Path $root 'SubViews.cs'),
    (Join-Path $root 'MainForm.cs')
)

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    "/win32icon:$icoPath",
    "/out:$outExe",
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Xml.dll'
) + $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }

$fi = Get-Item $outExe
Write-Host "Build succeeded: $($fi.FullName) ($($fi.Length) bytes)"
