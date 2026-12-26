# Starts the app, requires a visible window, and saves a screenshot and any errors.
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$started = Get-Date
$process = Start-Process $App -PassThru
$visible = $false
for ($i = 0; $i -lt 40 -and -not $process.HasExited; $i++) {
    Start-Sleep -Milliseconds 500
    $process.Refresh()
    if ($process.MainWindowHandle -ne 0) { $visible = $true; break }
}
Start-Sleep 3
$process.Refresh()
Write-Host "exited=$($process.HasExited) window=$visible title='$($process.MainWindowTitle)'"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$area = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$image = [System.Drawing.Bitmap]::new($area.Width, $area.Height)
[System.Drawing.Graphics]::FromImage($image).CopyFromScreen($area.Location, [System.Drawing.Point]::Empty, $area.Size)
$image.Save("$Out/screen.png")
$log = "$env:LOCALAPPDATA/wvin/error.log"
$failed = Test-Path $log
if ($failed) { Get-Content $log }
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; StartTime = $started; Level = 1, 2 } -ErrorAction SilentlyContinue |
    ForEach-Object { $_.Message }
if ($process.HasExited -or -not $visible -or $failed) { throw 'The app window did not open.' }
Stop-Process $process
