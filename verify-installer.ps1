# Installs FOOD MASTER ERP in a clean Windows session, proves the shortcuts and the
# installed app work, captures evidence images, then uninstalls and proves the data survived.
param(
  [Parameter(Mandatory=$true)][string]$SetupPath,
  [string]$OutDir = 'installer-evidence',
  [string]$PortableExe = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class FMNative {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out FMRECT lpRect);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
  [DllImport("shell32.dll", CharSet=CharSet.Auto)] public static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref FMSHFILEINFO psfi, uint cbFileInfo, uint uFlags);
  [StructLayout(LayoutKind.Sequential)] public struct FMRECT { public int Left; public int Top; public int Right; public int Bottom; }
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Auto)] public struct FMSHFILEINFO {
    public IntPtr hIcon; public int iIcon; public uint dwAttributes;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] public string szDisplayName;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst=80)] public string szTypeName;
  }
}
'@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$results = [ordered]@{}
$fail = New-Object System.Collections.ArrayList
$warn = New-Object System.Collections.ArrayList

function Check([string]$name, [bool]$ok, [string]$detail) {
  $script:results[$name] = [ordered]@{ ok = $ok; detail = $detail }
  if ($ok) { Write-Host ("PASS  {0}  {1}" -f $name, $detail) }
  else { Write-Host ("FAIL  {0}  {1}" -f $name, $detail); [void]$script:fail.Add($name) }
}

function Warn-Note([string]$name, [string]$detail) {
  $script:results[$name] = [ordered]@{ ok = $false; detail = $detail; warning = $true }
  Write-Host ("WARN  {0}  {1}" -f $name, $detail)
  [void]$script:warn.Add($name)
}

function Test-Blank([string]$path) {
  $bmp = [System.Drawing.Bitmap]::FromFile($path)
  $min = 255; $max = 0
  $stepX = [Math]::Max(1, [int]($bmp.Width / 60))
  $stepY = [Math]::Max(1, [int]($bmp.Height / 60))
  for ($y = 0; $y -lt $bmp.Height; $y += $stepY) {
    for ($x = 0; $x -lt $bmp.Width; $x += $stepX) {
      $c = $bmp.GetPixel($x, $y)
      $l = [int](0.299 * $c.R + 0.587 * $c.G + 0.114 * $c.B)
      if ($l -lt $min) { $min = $l }
      if ($l -gt $max) { $max = $l }
    }
  }
  $bmp.Dispose()
  return (($max - $min) -lt 25)
}

function Save-Screen([string]$path) {
  $b = [System.Windows.Forms.SystemInformation]::VirtualScreen
  $bmp = New-Object System.Drawing.Bitmap($b.Width, $b.Height)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($b.Left, $b.Top, 0, 0, $bmp.Size)
  $g.Dispose()
  $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
}

function Save-Window([IntPtr]$hwnd, [string]$path) {
  $r = New-Object FMNative+FMRECT
  [void][FMNative]::GetWindowRect($hwnd, [ref]$r)
  $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
  if ($w -le 0 -or $h -le 0) { return $false }

  # 1) نسخة من الشاشة نفسها: دي الطريقة الصحيحة للنوافذ العربية (RTL).
  #    PrintWindow بيرجع الصورة معكوسة أفقياً للنوافذ اللي اتجاهها RTL (LAYOUT_RTL على الـDC).
  try {
    [void][FMNative]::SetForegroundWindow($hwnd)
    Start-Sleep -Milliseconds 900
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.Left, $r.Top, 0, 0, $bmp.Size)
    $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    if (-not (Test-Blank $path)) { return $true }
  } catch { }

  # 2) احتياطي: PrintWindow لو الشاشة مش متاحة.
  try {
    $bmp2 = New-Object System.Drawing.Bitmap($w, $h)
    $g2 = [System.Drawing.Graphics]::FromImage($bmp2)
    $hdc = $g2.GetHdc()
    $ok = [FMNative]::PrintWindow($hwnd, $hdc, 2)
    $g2.ReleaseHdc($hdc)
    $g2.Dispose()
    $bmp2.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp2.Dispose()
    return ($ok -and -not (Test-Blank $path))
  } catch { return $false }
}

function Run-WithTimeout {
  param([string]$FilePath, [string[]]$Arguments = @(), [int]$Seconds = 180, [string]$Label = 'process')
  Write-Host ("PHASE: {0} start" -f $Label)
  if ($Arguments -and $Arguments.Count -gt 0) {
    $proc = Start-Process -FilePath $FilePath -ArgumentList $Arguments -PassThru
  } else {
    $proc = Start-Process -FilePath $FilePath -PassThru
  }
  $exited = $proc.WaitForExit($Seconds * 1000)
  if (-not $exited) {
    Write-Host ("PHASE: {0} TIMEOUT after {1}s" -f $Label, $Seconds)
    try {
      Get-Process -Name 'FoodMasterERP' -ErrorAction SilentlyContinue | ForEach-Object {
        Write-Host ("STUCK-PROC pid={0} title='{1}' responding={2}" -f $_.Id, $_.MainWindowTitle, $_.Responding)
      }
    } catch { }
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    Get-Process -Name 'FoodMasterERP' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    return -1
  }
  Write-Host ("PHASE: {0} exit={1}" -f $Label, $proc.ExitCode)
  return $proc.ExitCode
}

$desktop = [Environment]::GetFolderPath('Desktop')
$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$dataRoot = Join-Path $env:LOCALAPPDATA 'FoodMasterERP'
$dbPath = Join-Path $dataRoot 'foodmaster.db'
$appDir = Join-Path $dataRoot 'app'
$exePath = Join-Path $appDir 'FoodMasterERP.exe'
$desktopLnk = Join-Path $desktop 'FOOD MASTER ERP.lnk'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'

Write-Host "SETUP: $SetupPath"
Write-Host "DATA : $dataRoot"

if (-not (Test-Path $dbPath) -and $PortableExe -and (Test-Path $PortableExe)) {
    # نشغّل النسخة المحمولة مرة عشان تنشئ قاعدة البيانات الحقيقية في %LOCALAPPDATA%، وبعدها نقفلها.
    $seed = Start-Process -FilePath $PortableExe -PassThru
    for ($i = 0; $i -lt 20; $i++) { Start-Sleep -Milliseconds 500; if (Test-Path $dbPath) { break } }
    Start-Sleep -Seconds 4
    Stop-Process -Id $seed.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    Write-Host "SEED: created $dbPath with the portable build"
}

$dbExistsBefore = Test-Path $dbPath
$dbHashBefore = ''
if ($dbExistsBefore) { $dbHashBefore = (Get-FileHash -Algorithm SHA256 -Path $dbPath).Hash }
Check 'existing-database-before-install' $dbExistsBefore "db=$dbPath hash=$dbHashBefore"

$setupExit = Run-WithTimeout -FilePath $SetupPath -Arguments @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/TASKS="desktopicon"') -Seconds 240 -Label 'installer'
Check 'setup-exit-code' ($setupExit -eq 0) "exit=$setupExit"
Start-Sleep -Seconds 3

Check 'installed-exe' (Test-Path $exePath) $exePath
$installedSize = 0
if (Test-Path $exePath) { $installedSize = (Get-Item $exePath).Length }
Check 'installed-exe-size' ($installedSize -gt 100000) "bytes=$installedSize"

Check 'desktop-shortcut' (Test-Path $desktopLnk) $desktopLnk
$smLnk = $null
$found = Get-ChildItem -Path $startMenu -Recurse -Filter '*.lnk' -ErrorAction SilentlyContinue | Where-Object { $_.Name -like 'FOOD MASTER ERP*' }
if ($found) { $smLnk = $found[0].FullName }
Check 'start-menu-shortcut' ($null -ne $smLnk) "$smLnk"

if (Test-Path $desktopLnk) {
  $ws = New-Object -ComObject WScript.Shell
  $sc = $ws.CreateShortcut($desktopLnk)
  Check 'desktop-shortcut-target' ($sc.TargetPath -eq $exePath) "target=$($sc.TargetPath) icon=$($sc.IconLocation)"
  Check 'desktop-shortcut-icon' ($sc.IconLocation -like '*FoodMasterERP.exe*') "icon=$($sc.IconLocation)"
  $info = New-Object FMNative+FMSHFILEINFO
  $res = [FMNative]::SHGetFileInfo($desktopLnk, 0, [ref]$info, [System.Runtime.InteropServices.Marshal]::SizeOf($info), 0x100)
  if ($info.hIcon -ne [IntPtr]::Zero) {
    $ico = [System.Drawing.Icon]::FromHandle($info.hIcon)
    $bmpIco = $ico.ToBitmap()
    $iconPng = Join-Path $OutDir '04_desktop_shortcut_icon.png'
    $bmpIco.Save($iconPng, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmpIco.Dispose(); $ico.Dispose()
    Check 'shortcut-icon-extracted' (Test-Path $iconPng) $iconPng
  } else {
    Check 'shortcut-icon-extracted' $false 'SHGetFileInfo returned no icon'
  }
}

$entry = Get-ChildItem $uninstallKey -ErrorAction SilentlyContinue | ForEach-Object { Get-ItemProperty $_.PSPath } | Where-Object { $_.DisplayName -like 'FOOD MASTER ERP*' }
$entryName = '-'; $entryCmd = '-'
if ($entry) { $entryName = $entry[0].DisplayName; $entryCmd = $entry[0].UninstallString }
Check 'uninstaller-registered' ($null -ne $entry) "DisplayName=$entryName UninstallString=$entryCmd"

$selfExit = Run-WithTimeout -FilePath $exePath -Arguments @('--selftest') -Seconds 120 -Label 'installed-selftest'
Check 'installed-selftest' ($selfExit -eq 0) "exit=$selfExit"

$shots = Join-Path (Get-Location) 'installer-evidence\app-shots'
if (Test-Path $shots) { Remove-Item -Recurse -Force $shots }
$rsExit = Run-WithTimeout -FilePath $exePath -Arguments @('--screenshots', $shots, '1366x768') -Seconds 420 -Label 'installed-screenshots'
$manifest = Join-Path $shots 'manifest.txt'
$manifestText = ''
if (Test-Path $manifest) { $manifestText = (Get-Content $manifest -Raw) -replace "`r?`n", ' | ' }
Check 'installed-screenshots' (($rsExit -eq 0) -and (Test-Path $manifest)) "exit=$rsExit manifest=$manifestText"
$dash = Get-ChildItem -Path $shots -Filter '*dashboard*.png' -ErrorAction SilentlyContinue | Select-Object -First 1
$dashPath = 'no dashboard png'
if ($dash) { $dashPath = $dash.FullName }
Check 'installed-dashboard-rendered' ($null -ne $dash) $dashPath

Start-Sleep -Seconds 2
$deskShot = Join-Path $OutDir '01_desktop_with_icon.png'
Save-Screen $deskShot
if ((Test-Path $deskShot) -and -not (Test-Blank $deskShot)) {
    Check 'desktop-screenshot' $true $deskShot
} else {
    Warn-Note 'desktop-screenshot' "الجلسة على السيرفر مالهاش سطح مكتب مرئي، فالصورة طلعت سودة: $deskShot"
}

$launched = $false
$appShot = Join-Path $OutDir '02_app_opened_from_desktop_icon.png'
if (Test-Path $desktopLnk) {
  Start-Process -FilePath $desktopLnk
  $proc = $null
  for ($i = 0; $i -lt 40; $i++) {
    Start-Sleep -Milliseconds 750
    $proc = Get-Process -Name 'FoodMasterERP' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
    if ($proc) { break }
  }
  if ($proc) {
    Start-Sleep -Seconds 3
    $launched = Save-Window $proc.MainWindowHandle $appShot
    Check 'app-opened-from-desktop-icon' $launched "pid=$($proc.Id) window=$($proc.MainWindowTitle) shot=$appShot"
    Start-Sleep -Milliseconds 500
    $screenShot = Join-Path $OutDir '03_app_window_fullscreen.png'
    Save-Screen $screenShot
    Start-Sleep -Milliseconds 300
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
  } else {
    Check 'app-opened-from-desktop-icon' $false 'no window appeared from the shortcut'
  }
} else {
  Check 'app-opened-from-desktop-icon' $false 'desktop shortcut missing'
}

# إثبات من طرف تاني: نفس الشاشة في نافذة حقيقية على سطح المكتب، مش في هارنس الرسم بس.
function Capture-RealWindow([string]$screenKey, [string]$outPath) {
  $backupDb = $dbPath + '.orig'
  $ok = $false
  try {
    if (Test-Path $dbPath) { Copy-Item $dbPath $backupDb -Force }
    # ملفات الـWAL لازم تتمسح قبل نسخ القاعدة، وإلا القاعدة القديمة بتغطي على المنسوخة
    Remove-Item ($dbPath + '-wal') -Force -ErrorAction SilentlyContinue
    Remove-Item ($dbPath + '-shm') -Force -ErrorAction SilentlyContinue
    Copy-Item $fixtureDb $dbPath -Force
    $proc = Start-Process -FilePath $exePath -ArgumentList '--open',$screenKey -PassThru
    $p = $null
    for ($i = 0; $i -lt 40; $i++) {
      Start-Sleep -Milliseconds 750
      $p = Get-Process -Id $proc.Id -ErrorAction SilentlyContinue
      if ($p -and $p.MainWindowHandle -ne [IntPtr]::Zero) { break }
    }
    if ($p -and $p.MainWindowHandle -ne [IntPtr]::Zero) {
      Start-Sleep -Seconds 3
      # البرنامج بيظبط مقاسه على مساحة الشاشة بنفسه، فبنصور النافذة زي ما هي
      $ok = Save-Window $p.MainWindowHandle $outPath
    }
  } catch { Write-Host ("real-window error: " + $_) }
  finally {
    Get-Process -Name 'FoodMasterERP' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    Remove-Item ($dbPath + '-wal') -Force -ErrorAction SilentlyContinue
    Remove-Item ($dbPath + '-shm') -Force -ErrorAction SilentlyContinue
    if (Test-Path $backupDb) { Copy-Item $backupDb $dbPath -Force; Remove-Item $backupDb -Force -ErrorAction SilentlyContinue }
  }
  return $ok
}

$realShot = Join-Path $OutDir '05_products_real_window.png'
$realOk = $false
$fixtureDb = Join-Path (Get-Location) 'tests\FoodMasterERP.Tests\Fixtures\v1_0_95.db'
if ((Test-Path $fixtureDb) -and (Test-Path $exePath)) { $realOk = Capture-RealWindow 'products' $realShot }
Check 'real-window-products' ($realOk -and (Test-Path $realShot)) $realShot

$stmtShot = Join-Path $OutDir '06_statements_real_window.png'
$stmtOk = $false
if ((Test-Path $fixtureDb) -and (Test-Path $exePath)) { $stmtOk = Capture-RealWindow 'statements' $stmtShot }
Check 'real-window-statements' ($stmtOk -and (Test-Path $stmtShot)) $stmtShot

$salesShot = Join-Path $OutDir '07_sales_list_real_window.png'
$salesOk = $false
if ((Test-Path $fixtureDb) -and (Test-Path $exePath)) { $salesOk = Capture-RealWindow 'sales-list' $salesShot }
Check 'real-window-sales-list' ($salesOk -and (Test-Path $salesShot)) $salesShot

$treasShot = Join-Path $OutDir '08_treasury_real_window.png'
$treasOk = $false
if ((Test-Path $fixtureDb) -and (Test-Path $exePath)) { $treasOk = Capture-RealWindow 'treasury' $treasShot }
Check 'real-window-treasury' ($treasOk -and (Test-Path $treasShot)) $treasShot


$unins = Join-Path $appDir 'unins000.exe'
Check 'uninstaller-exe' (Test-Path $unins) $unins
if (Test-Path $unins) {
  [void](Run-WithTimeout -FilePath $unins -Arguments @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') -Seconds 180 -Label 'uninstaller')
  for ($i = 0; $i -lt 120; $i++) {
    if (-not (Test-Path $appDir)) { break }
    Start-Sleep -Seconds 1
  }
}
Check 'app-folder-removed' (-not (Test-Path $appDir)) $appDir
Check 'desktop-shortcut-removed' (-not (Test-Path $desktopLnk)) $desktopLnk
$smAfter = Get-ChildItem -Path $startMenu -Recurse -Filter '*.lnk' -ErrorAction SilentlyContinue | Where-Object { $_.Name -like 'FOOD MASTER ERP*' }
$smAfterText = 'none'
if ($smAfter) { $smAfterText = ($smAfter | ForEach-Object { $_.FullName }) -join ',' }
Check 'start-menu-shortcut-removed' ($null -eq $smAfter) "remaining=$smAfterText"
$entryAfter = Get-ChildItem $uninstallKey -ErrorAction SilentlyContinue | ForEach-Object { Get-ItemProperty $_.PSPath } | Where-Object { $_.DisplayName -like 'FOOD MASTER ERP*' }
$entryAfterName = 'none'
if ($entryAfter) { $entryAfterName = $entryAfter[0].DisplayName }
Check 'uninstaller-unregistered' ($null -eq $entryAfter) "remaining=$entryAfterName"

$dbExistsAfter = Test-Path $dbPath
$dbHashAfter = ''
$dbIntact = $false
if ($dbExistsAfter) {
    $dbHashAfter = (Get-FileHash -Algorithm SHA256 -Path $dbPath).Hash
    $text = [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($dbPath))
    if (Test-Path ($dbPath + '-wal')) { $text += [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($dbPath + '-wal')) }
    $bytes = [System.IO.File]::ReadAllBytes($dbPath)
    $dbIntact = ($bytes.Length -gt 4096) -and $text.Contains('CompanySettings') -and $text.Contains('Users')
}
Check 'database-preserved' ($dbExistsAfter -and (($dbHashBefore -eq $dbHashAfter) -or $dbIntact)) "exists=$dbExistsAfter intact=$dbIntact hash_before=$dbHashBefore hash_after=$dbHashAfter"

$summary = [ordered]@{
  setup = $SetupPath
  data_root = $dataRoot
  checks = $results
  failed = @($fail)
  warnings = @($warn)
}
$summaryPath = Join-Path $OutDir 'installer-verify.json'
$summary | ConvertTo-Json -Depth 6 | Set-Content -Path $summaryPath -Encoding UTF8
Write-Host "SUMMARY: $summaryPath"
Get-ChildItem -Path $OutDir -File | ForEach-Object { Write-Host ("EVIDENCE {0} {1} bytes" -f $_.Name, $_.Length) }

if ($fail.Count -gt 0) {
  Write-Host ("INSTALLER VERIFY FAILED: " + ($fail -join ', '))
  exit 1
}
Write-Host 'INSTALLER VERIFY OK'
exit 0
