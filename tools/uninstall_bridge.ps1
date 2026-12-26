param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "ToshibaNtfyBridge"),
    [switch]$KeepToastDisabled,
    [switch]$Elevated
)

$ErrorActionPreference = 'Stop'
$taskName = 'ToshibaNtfyBridge'

if (-not $Elevated -and -not $KeepToastDisabled) {
    $regPath = 'HKCU:\Software\TOSHIBA\FlashCards\Config'
    if (Test-Path $regPath) {
        Set-ItemProperty -Path $regPath -Name 'ToastTouchPad' -Type DWord -Value 1
        Set-ItemProperty -Path $regPath -Name 'ToastWireless' -Type DWord -Value 1
        Set-ItemProperty -Path $regPath -Name 'KB_ToastNotification' -Type DWord -Value 1
        Write-Output "HKCU_TOAST_RESTORED: ToastTouchPad=1, ToastWireless=1, KB_ToastNotification=1"
    }
}

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator
)

if (-not $isAdmin) {
    $argList = @(
        '-NoProfile',
        '-ExecutionPolicy', 'Bypass',
        '-File', "`"$PSCommandPath`"",
        '-InstallDir', "`"$InstallDir`"",
        '-Elevated'
    )
    if ($KeepToastDisabled) { $argList += '-KeepToastDisabled' }
    $proc = Start-Process -FilePath 'powershell.exe' -ArgumentList $argList -Verb RunAs -Wait -PassThru
    exit $proc.ExitCode
}

if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
    Stop-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
}

Get-Process -Name 'ToshibaNtfyBridge' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 250

if (Test-Path $InstallDir) {
    Remove-Item -Path $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Output "UNINSTALL_OK: Task=$taskName dihapus & binary dibersihkan."
