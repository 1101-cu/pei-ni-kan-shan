param(
  [Parameter(Mandatory=$true)][int]$ProcessId,
  [Parameter(Mandatory=$true)][string]$OutDir,
  [string]$Name = "shot",
  [double]$Fx = -1,      # click position as fraction of client width
  [double]$Fy = -1,      # click position as fraction of client height
  [int]$WaitMs = 1400
)

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Cap2 {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint data, UIntPtr extra);
}
"@
[Cap2]::SetProcessDPIAware() | Out-Null

$p = Get-Process -Id $ProcessId
$hwnd = $p.MainWindowHandle
if ($hwnd -eq [IntPtr]::Zero) { throw "no main window" }

[Cap2]::ShowWindow($hwnd, 3) | Out-Null
[Cap2]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Milliseconds 400

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null

$cr0 = New-Object Cap2+RECT
[Cap2]::GetClientRect($hwnd, [ref]$cr0) | Out-Null

if ($Fx -ge 0 -and $Fy -ge 0) {
  $org0 = New-Object Cap2+POINT
  $org0.X = 0; $org0.Y = 0
  [Cap2]::ClientToScreen($hwnd, [ref]$org0) | Out-Null
  $tx = [int]($org0.X + $cr0.Right * $Fx)
  $ty = [int]($org0.Y + $cr0.Bottom * $Fy)
  [Cap2]::SetCursorPos($tx, $ty) | Out-Null
  Start-Sleep -Milliseconds 180
  [Cap2]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 90
  [Cap2]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds $WaitMs
}

$wr = New-Object Cap2+RECT
[Cap2]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
$cr = New-Object Cap2+RECT
[Cap2]::GetClientRect($hwnd, [ref]$cr) | Out-Null
$org = New-Object Cap2+POINT
$org.X = 0; $org.Y = 0
[Cap2]::ClientToScreen($hwnd, [ref]$org) | Out-Null

$w = $wr.Right - $wr.Left
$h = $wr.Bottom - $wr.Top
if ($w -le 0 -or $h -le 0) { throw "window rect invalid: $w x $h" }
$offX = $org.X - $wr.Left
$offY = $org.Y - $wr.Top
$cw = $cr.Right
$ch = $cr.Bottom

$bmp = New-Object System.Drawing.Bitmap($w, $h)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc()
[Cap2]::PrintWindow($hwnd, $hdc, 2) | Out-Null
$g.ReleaseHdc($hdc)
$g.Dispose()

$rect = New-Object System.Drawing.Rectangle($offX, $offY, $cw, $ch)
$crop = $bmp.Clone($rect, $bmp.PixelFormat)
$bmp.Dispose()
$path = Join-Path $OutDir ("{0}.png" -f $Name)
$crop.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
$crop.Dispose()
Write-Output ("SAVED {0} client {1}x{2} window {3}x{4}" -f $path, $cw, $ch, $w, $h)
