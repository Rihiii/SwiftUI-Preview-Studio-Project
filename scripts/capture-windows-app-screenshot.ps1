$ErrorActionPreference = "Stop"
$exe = Join-Path $PWD "artifacts/publish/SwiftUI Preview Studio.exe"
$outDir = Join-Path $PWD "artifacts/screenshots"
$outFile = Join-Path $outDir "swiftui-preview-studio.png"
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Published application was not found: $exe" }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class WindowCapture {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
}
"@
$process = $null
try {
    $process = Start-Process -FilePath $exe -PassThru
    $handle = [IntPtr]::Zero
    $deadline = (Get-Date).AddSeconds(45)
    while ((Get-Date) -lt $deadline) {
        $process.Refresh()
        if ($process.HasExited) { throw "SwiftUI Preview Studio exited during startup (code $($process.ExitCode))." }
        if ($process.MainWindowHandle -ne [IntPtr]::Zero) { $handle = $process.MainWindowHandle; break }
        Start-Sleep -Milliseconds 500
    }
    if ($handle -eq [IntPtr]::Zero) { throw "The application window did not appear within 45 seconds. GUI capture requires an interactive Windows desktop session." }
    [WindowCapture]::ShowWindow($handle, 9) | Out-Null
    [WindowCapture]::SetForegroundWindow($handle) | Out-Null
    Start-Sleep -Seconds 5
    $process.Refresh()
    $handle = $process.MainWindowHandle
    $rect = New-Object WindowCapture+RECT
    if (![WindowCapture]::GetWindowRect($handle, [ref]$rect)) { throw "Could not read the application window bounds." }
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    if ($width -lt 900 -or $height -lt 600) { throw "Application window is unexpectedly small: $($width)x$($height)." }
    $bitmap = New-Object System.Drawing.Bitmap($width, $height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $hdc = $graphics.GetHdc()
    try { $captured = [WindowCapture]::PrintWindow($handle, $hdc, 2) }
    finally { $graphics.ReleaseHdc($hdc); $graphics.Dispose() }
    if (!$captured) { $bitmap.Dispose(); throw "Windows PrintWindow could not capture the application window." }
    $bitmap.Save($outFile, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    $file = Get-Item -LiteralPath $outFile
    if ($file.Length -lt 20000) { throw "Screenshot file is unexpectedly small ($($file.Length) bytes); refusing to upload a likely blank capture." }
    Write-Host "Screenshot saved: $outFile"
    Write-Host "Image size: $($width)x$($height); bytes: $($file.Length)"
}
finally {
    if ($process -and !$process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
}
