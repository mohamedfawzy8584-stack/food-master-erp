# Render the design mockups (real XAML) to PNG at two sizes. Fails loudly on a blank render.
param([string]$OutDir = "mockups/out")

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase

$screens = @("today","sale","a5","purchase","items","customers","statement","receipt","accounts")
$sizes = @( ,@(1366,768) + ,@(1920,1080) )
$manifest = @()
$fail = 0
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

foreach ($sz in $sizes) {
  $w = [int]$sz[0]; $h = [int]$sz[1]
  $dir = Join-Path $OutDir ("{0}x{1}" -f $w, $h)
  New-Item -ItemType Directory -Force -Path $dir | Out-Null
  foreach ($name in $screens) {
    try {
      $path = "mockups/$name.xaml"
      if (-not (Test-Path $path)) { throw "missing $path" }
      $xaml = Get-Content -Raw -Encoding UTF8 $path
      $content = [System.Windows.Markup.XamlReader]::Parse($xaml)

      $hostBorder = New-Object System.Windows.Controls.Border
      $hostBorder.Width = $w
      $hostBorder.Height = $h
      $hostBorder.Background = [System.Windows.Media.Brushes]::White
      $hostBorder.FlowDirection = [System.Windows.FlowDirection]::RightToLeft
      $hostBorder.Child = $content

      $size = New-Object System.Windows.Size($w, $h)
      $rect = New-Object System.Windows.Rect(0, 0, $w, $h)
      $hostBorder.Measure($size)
      $hostBorder.Arrange($rect)
      $hostBorder.UpdateLayout()
      [System.Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([System.Action]{}, [System.Windows.Threading.DispatcherPriority]::Background)

      $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap($w, $h, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
      $rtb.Render($hostBorder)

      $out = Join-Path $dir ("{0}.png" -f $name)
      $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
      $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
      $fs = [System.IO.File]::Create($out)
      $enc.Save($fs)
      $fs.Close()

      $len = (Get-Item $out).Length
      if ($len -lt 5000) { throw "blank render ($len bytes)" }
      $manifest += ("OK   {0}x{1}/{2}.png ({3} bytes)" -f $w, $h, $name, $len)
    } catch {
      $fail++
      $manifest += ("FAIL {0}x{1}/{2} : {3}" -f $w, $h, $name, $_.Exception.Message)
    }
  }
}

$manifest += ("total: {0} ok, {1} failed" -f (($screens.Count * 2) - $fail), $fail)
$manifest | Set-Content -Encoding UTF8 (Join-Path $OutDir "manifest.txt")
$manifest | ForEach-Object { Write-Host $_ }
if ($fail -gt 0) { exit 2 }
