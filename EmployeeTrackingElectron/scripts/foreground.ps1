Add-Type @"
using System;
using System.Runtime.InteropServices;
public class EmpTrackForeground {
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
}
"@

$hwnd = [EmpTrackForeground]::GetForegroundWindow()
$procId = 0
[void][EmpTrackForeground]::GetWindowThreadProcessId($hwnd, [ref]$procId)
if ($procId -le 0) { exit 0 }

try {
  $process = Get-Process -Id $procId -ErrorAction Stop
  $description = $null
  try { $description = $process.MainModule.FileVersionInfo.FileDescription } catch { }
  if ($description) { $description } else { $process.ProcessName }
} catch {
  ''
}
