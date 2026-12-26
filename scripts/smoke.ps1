# Smoke-test the published app without installing an audio effect or changing a profile.
param([string]$App, [string]$Out, [switch]$TestSpectrum)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class WvinSmoke {
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindowW(string className, string title);
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll")]
    public static extern bool PostMessageW(IntPtr window, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
}
'@

function Assert-WvinWindow([IntPtr]$Handle, [int]$SliderCount, [string]$File) {
    $owner = 0
    [void][WvinSmoke]::GetWindowThreadProcessId($Handle, [ref]$owner)
    if ($owner -ne $process.Id -or ![WvinSmoke]::IsWindowVisible($Handle)) {
        throw "Missing wvin window for $File"
    }
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($Handle)
    $condition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::ClassNameProperty, 'Slider')
    $sliders = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
    Write-Host "$($root.Current.Name) - $($sliders.Count) sliders"
    if ($sliders.Count -ne $SliderCount) { throw "Expected $SliderCount sliders" }

    # Capture only this app, even when running the check on a developer's desktop.
    $area = $root.Current.BoundingRectangle
    $image = [System.Drawing.Bitmap]::new([int]$area.Width, [int]$area.Height)
    $graphics = [System.Drawing.Graphics]::FromImage($image)
    try {
        $dc = $graphics.GetHdc()
        try { [void][WvinSmoke]::PrintWindow($Handle, $dc, 2) }
        finally { $graphics.ReleaseHdc($dc) }
        $image.Save((Join-Path $Out $File), [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $graphics.Dispose(); $image.Dispose() }
}

$started = Get-Date
$process = Start-Process $App -PassThru
try {
    for ($i = 0; $i -lt 40 -and !$process.HasExited -and $process.MainWindowHandle -eq [IntPtr]::Zero; $i++) {
        Start-Sleep -Milliseconds 500
        $process.Refresh()
    }
    Start-Sleep -Seconds 2
    $process.Refresh()
    if ($process.HasExited -or !$process.Responding) { throw "wvin failed to start ($($process.ExitCode))" }
    Assert-WvinWindow $process.MainWindowHandle 17 'screen.png'
    $main = $process.MainWindowHandle

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($main)
    $strength = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::NameProperty, '기기 보정 강도'))
    $range = $strength.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).Current
    if ($range.Minimum -ne 0 -or $range.Maximum -ne 200) { throw 'Expected 0–200% device correction' }

    # Both backgrounds default to bars, but an explicit preference belongs to its own view.
    $combos = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::ClassNameProperty, 'ComboBox'))
    foreach ($entry in @{ '전체 창 배경' = 'MainSpectrum'; '빠른 설정 배경' = 'TraySpectrum' }.GetEnumerator()) {
        $picker = $combos | Where-Object { $_.Current.Name -eq $entry.Key } | Select-Object -First 1
        if (!$picker) { throw "Missing picker $($entry.Key)" }
        $selection = $picker.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern)
        $value = [Microsoft.Win32.Registry]::GetValue('HKEY_CURRENT_USER\Software\wvin', $entry.Value, 1)
        $expected = if ($value -eq 0) { '파형' } else { '이퀄라이저' }
        if ($selection.Current.GetSelection()[0].Current.Name -ne $expected) {
            throw "Unexpected style for $($entry.Key), expected $expected"
        }
    }

    # Exercise the same notification as Explorer's left click. Respect an existing opt-out.
    if ([Microsoft.Win32.Registry]::GetValue('HKEY_CURRENT_USER\Software\wvin', 'QuickPanel', 1) -ne 0) {
        $tray = [WvinSmoke]::FindWindowW('wvin-tray', 'wvin')
        $owner = 0
        [void][WvinSmoke]::GetWindowThreadProcessId($tray, [ref]$owner)
        if ($owner -ne $process.Id) { throw 'Missing tray callback window' }
        [void][WvinSmoke]::PostMessageW($tray, 0x8001, 1, 0x0202)
        Start-Sleep -Milliseconds 1500
        $panel = [WvinSmoke]::FindWindowW('WinUIDesktopWin32WindowClass', 'wvin 빠른 설정')
        Assert-WvinWindow $panel 11 'panel.png'
        $window = [WvinSmoke+Rect]::new()
        $client = [WvinSmoke+Rect]::new()
        if (![WvinSmoke]::GetWindowRect($panel, [ref]$window) -or
            ![WvinSmoke]::GetClientRect($panel, [ref]$client) -or
            $window.Right - $window.Left -ne $client.Right -or
            $window.Bottom - $window.Top -ne $client.Bottom) {
            throw 'Quick panel should have no non-client frame'
        }
        [void][WvinSmoke]::PostMessageW($tray, 0x8001, 1, 0x0202)
        Start-Sleep -Milliseconds 600
        if ($process.HasExited -or [WvinSmoke]::IsWindowVisible($panel)) { throw 'Tray toggle failed' }
    }

    function Invoke-WvinButton([IntPtr]$Handle, [string]$Name) {
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($Handle)
        $condition = [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
        $button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if (!$button) { throw "Missing button $Name" }
        $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        Start-Sleep -Milliseconds 1000
    }

    Invoke-WvinButton $main '파형 디스플레이'
    $display = [WvinSmoke]::FindWindowW('WinUIDesktopWin32WindowClass', 'wvin 파형 디스플레이')
    Assert-WvinWindow $display 0 'display.png'
    if ($TestSpectrum -or $env:GITHUB_ACTIONS -eq 'true') {
        $switch = @('이퀄라이저로 전환', '파형으로 전환')
        $mode = [int]([Microsoft.Win32.Registry]::GetValue('HKEY_CURRENT_USER\Software\wvin', 'SpectrumMode', 0) -eq 1)
        Invoke-WvinButton $display $switch[$mode]
        try { Assert-WvinWindow $display 0 'alternate-display.png' }
        finally { Invoke-WvinButton $display $switch[1 - $mode] }
    }
    [void][WvinSmoke]::PostMessageW($display, 0x0010, 0, 0)
    Start-Sleep -Milliseconds 500
    if ($process.HasExited -or [WvinSmoke]::IsWindowVisible($display)) { throw 'Display did not close' }
}
finally {
    if (!$process.HasExited) { Stop-Process -InputObject $process }
    $log = "$env:LOCALAPPDATA/wvin/error.log"
    if ((Test-Path $log) -and (Get-Item $log).LastWriteTime -ge $started) {
        Get-Content $log -Tail 25
        throw 'wvin logged an error during startup.'
    }
}
