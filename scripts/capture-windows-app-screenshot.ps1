$ErrorActionPreference = "Stop"
$exe = Join-Path $PWD "artifacts/publish/SwiftUI Preview Studio.exe"
$outDir = Join-Path $PWD "artifacts/screenshots"
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) {
    throw "Published application was not found: $exe"
}
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class PreviewOSWindowCapture {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
}
"@

$modes = @(
    @{ Name = "home"; Label = "Home Screen" },
    @{ Name = "dynamic-island"; Label = "Expanded Dynamic Island" },
    @{ Name = "tab-bar"; Label = "Liquid Glass Tab Bar" },
    @{ Name = "tab-bar-lens"; Label = "Tab Bar Magnification Lens" },
    @{ Name = "control-center"; Label = "Control Center" },
    @{ Name = "notification-center"; Label = "Notification Center" },
    @{ Name = "app-switcher"; Label = "App Switcher" },
    @{ Name = "lock-screen"; Label = "Lock Screen" },
    @{ Name = "settings"; Label = "Settings" }
)
$manifest = [System.Collections.Generic.List[string]]::new()
$manifest.Add("PreviewOS screenshot matrix")
$manifest.Add("Captured: $((Get-Date).ToString('o'))")
$manifest.Add("Executable: $exe")

foreach ($mode in $modes) {
    $process = $null
    $bitmap = $null
    $graphics = $null
    try {
        Write-Host "Capturing PreviewOS $($mode.Label)..."
        $process = Start-Process -FilePath $exe -ArgumentList "--previewos-capture=$($mode.Name)" -PassThru
        $handle = [IntPtr]::Zero
        $deadline = (Get-Date).AddSeconds(45)
        while ((Get-Date) -lt $deadline) {
            $process.Refresh()
            if ($process.HasExited) {
                throw "Application exited during $($mode.Label) startup (code $($process.ExitCode))."
            }
            if ($process.MainWindowHandle -ne [IntPtr]::Zero) {
                $handle = $process.MainWindowHandle
                break
            }
            Start-Sleep -Milliseconds 500
        }
        if ($handle -eq [IntPtr]::Zero) {
            throw "Application window did not appear for $($mode.Label) within 45 seconds."
        }
        [PreviewOSWindowCapture]::ShowWindow($handle, 9) | Out-Null
        [PreviewOSWindowCapture]::SetForegroundWindow($handle) | Out-Null
        Start-Sleep -Seconds 3
        $process.Refresh()
        $handle = $process.MainWindowHandle
        $rect = New-Object PreviewOSWindowCapture+RECT
        if (![PreviewOSWindowCapture]::GetWindowRect($handle, [ref]$rect)) {
            throw "Could not read $($mode.Label) window bounds."
        }
        $width = $rect.Right - $rect.Left
        $height = $rect.Bottom - $rect.Top
        if ($width -lt 900 -or $height -lt 600) {
            throw "Unexpected $($mode.Label) window size: $($width)x$($height)."
        }
        $bitmap = New-Object System.Drawing.Bitmap($width, $height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $hdc = $graphics.GetHdc()
        try {
            $captured = [PreviewOSWindowCapture]::PrintWindow($handle, $hdc, 2)
        }
        finally {
            $graphics.ReleaseHdc($hdc)
            $graphics.Dispose()
            $graphics = $null
        }
        if (!$captured) {
            throw "Windows PrintWindow could not capture $($mode.Label)."
        }
        # Export the simulated iPhone display itself, not the surrounding IDE.
        # Proportional bounds keep the crop stable if the CI window size changes.
        $phoneX = [int][Math]::Round($width * 0.69)
        $phoneY = [int][Math]::Round($height * 0.26)
        $phoneWidth = [int][Math]::Round($width * 0.20)
        $phoneHeight = [int][Math]::Round($height * 0.66)
        if ($phoneX -lt 0 -or $phoneY -lt 0 -or
            ($phoneX + $phoneWidth) -gt $width -or
            ($phoneY + $phoneHeight) -gt $height) {
            throw "Calculated iPhone capture bounds are outside the $($mode.Label) window."
        }
        $phoneBounds = New-Object System.Drawing.Rectangle($phoneX, $phoneY, $phoneWidth, $phoneHeight)
        $phoneBitmap = $bitmap.Clone($phoneBounds, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $outFile = Join-Path $outDir ("previewos-" + $mode.Name + ".png")
            $phoneBitmap.Save($outFile, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally {
            $phoneBitmap.Dispose()
        }
        $file = Get-Item -LiteralPath $outFile
        if ($file.Length -lt 4096) {
            throw "$($mode.Label) screenshot is suspiciously small ($($file.Length) bytes)."
        }
        $manifest.Add("$($mode.Label): $outFile ($($phoneWidth)x$($phoneHeight) iPhone display crop from $($width)x$($height), $($file.Length) bytes)")
        Write-Host "Captured $($mode.Label) iPhone display: $outFile ($($phoneWidth)x$($phoneHeight), $($file.Length) bytes)"
        if ($mode.Name -eq "home") {
            Copy-Item -LiteralPath $outFile -Destination (Join-Path $outDir "swiftui-preview-studio.png") -Force
        }
    }
    finally {
        if ($graphics) { $graphics.Dispose() }
        if ($bitmap) { $bitmap.Dispose() }
        if ($process -and !$process.HasExited) {
            Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
            $process.WaitForExit(5000) | Out-Null
        }
    }
}
$manifestPath = Join-Path $outDir "previewos-screenshot-manifest.txt"
[System.IO.File]::WriteAllLines($manifestPath, $manifest, [System.Text.UTF8Encoding]::new($false))
Write-Host "Captured $($modes.Count) distinct PreviewOS system surfaces."
