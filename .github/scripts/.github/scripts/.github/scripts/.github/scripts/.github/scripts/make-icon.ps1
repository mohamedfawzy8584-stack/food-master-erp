# Builds the FOOD MASTER ERP application icon (.ico) without any binary file in the repo.
# Multi-size ICO with PNG-compressed entries (Windows Vista+).
param([Parameter(Mandatory=$true)][string]$OutPath)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$navy  = [System.Drawing.Color]::FromArgb(255, 14, 36, 56)
$gold  = [System.Drawing.Color]::FromArgb(255, 224, 190, 106)
$line  = [System.Drawing.Color]::FromArgb(255, 200, 162, 74)
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$blobs = New-Object System.Collections.ArrayList

foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [double]($s * 0.04)
    $w = $s - 1 - $pad * 2
    $r = [Math]::Max(2.0, $s * 0.20)
    $d = $r * 2
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc([single]$pad, [single]$pad, [single]$d, [single]$d, 180, 90)
    $path.AddArc([single]($pad + $w - $d), [single]$pad, [single]$d, [single]$d, 270, 90)
    $path.AddArc([single]($pad + $w - $d), [single]($pad + $w - $d), [single]$d, [single]$d, 0, 90)
    $path.AddArc([single]$pad, [single]($pad + $w - $d), [single]$d, [single]$d, 90, 90)
    $path.CloseFigure()

    $bg = New-Object System.Drawing.SolidBrush $navy
    $g.FillPath($bg, $path)
    $pen = New-Object System.Drawing.Pen $line, ([single][Math]::Max(1.0, $s * 0.045))
    $g.DrawPath($pen, $path)

    $font = New-Object System.Drawing.Font('Segoe UI', [single]($s * 0.44), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $rect = New-Object System.Drawing.RectangleF([single]0, [single]($s * 0.02), [single]$s, [single]$s)
    $goldBrush = New-Object System.Drawing.SolidBrush $gold
    $g.DrawString('FM', $font, $goldBrush, $rect, $sf)

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    [void]$blobs.Add($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
    $pen.Dispose(); $bg.Dispose(); $goldBrush.Dispose(); $font.Dispose(); $path.Dispose()
}

$dir = Split-Path -Parent $OutPath
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }

$fs = [System.IO.File]::Create($OutPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)                 # reserved
$bw.Write([UInt16]1)                 # type: icon
$bw.Write([UInt16]$sizes.Count)      # image count
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $data = $blobs[$i]
    $dim = 0
    if ($s -lt 256) { $dim = $s }
    $bw.Write([byte]$dim)            # width  (0 means 256)
    $bw.Write([byte]$dim)            # height (0 means 256)
    $bw.Write([byte]0)               # palette colours
    $bw.Write([byte]0)               # reserved
    $bw.Write([UInt16]1)             # colour planes
    $bw.Write([UInt16]32)            # bits per pixel
    $bw.Write([UInt32]$data.Length)  # bytes in resource
    $bw.Write([UInt32]$offset)       # offset of resource
    $offset += $data.Length
}
foreach ($d in $blobs) { $bw.Write($d) }
$bw.Flush(); $bw.Close(); $fs.Close()

$info = Get-Item $OutPath
Write-Host ("ICON OK  {0}  {1} bytes  sizes: {2}" -f $info.FullName, $info.Length, ($sizes -join ','))
