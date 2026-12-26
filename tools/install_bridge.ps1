param(
    [string]$TargetUser = "$env:USERDOMAIN\$env:USERNAME",
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "ToshibaNtfyBridge"),
    [switch]$KeepToshibaToast,
    [switch]$Elevated
)

$ErrorActionPreference = 'Stop'
$taskName = 'ToshibaNtfyBridge'
$srcExe = Join-Path $PSScriptRoot 'ToshibaNtfyBridge.exe'
$buildScript = Join-Path $PSScriptRoot 'build_bridge.ps1'

if (-not (Test-Path $srcExe)) {
    if (Test-Path $buildScript) {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $buildScript
        if ($LASTEXITCODE -ne 0) { throw "Build gagal (exit $LASTEXITCODE)." }
    } else {
        throw "Binary tidak ditemukan: $srcExe"
    }
}

# Non-elevated phase: preflight diagnostics + update current user's HKCU toast settings
if (-not $Elevated) {
    try {
        $kbClass = 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4D36E96B-E325-11CE-BFC1-08002BE10318}'
        $upperFilters = (Get-ItemProperty -Path $kbClass -Name 'UpperFilters' -ErrorAction SilentlyContinue).UpperFilters
        if ($upperFilters -and ($upperFilters | Where-Object { $_ -ieq 'CeKbFilter' })) {
            Write-Warning "CeKbFilter.sys is active in keyboard UpperFilters. Running ToshibaNtfyBridge alongside CeKbFilter may cause double-triggered hotkeys (F4/F5/F12)."
        }
    } catch {
    }
    $lpc = Get-Service -Name 'LPCFilter' -ErrorAction SilentlyContinue
    if (-not $lpc -or $lpc.Status -ne 'Running') {
        Write-Warning "LPCFilter.sys service was not detected as Running. F4/F5/F12 bridging requires Compal LPCFilter.sys (\\.\LPCFilter)."
    }
    if (-not $KeepToshibaToast) {
        $regPath = 'HKCU:\Software\TOSHIBA\FlashCards\Config'
        if (Test-Path $regPath) {
            Set-ItemProperty -Path $regPath -Name 'ToastTouchPad' -Type DWord -Value 0
            Set-ItemProperty -Path $regPath -Name 'ToastWireless' -Type DWord -Value 0
            Set-ItemProperty -Path $regPath -Name 'KB_ToastNotification' -Type DWord -Value 0
            Write-Output "HKCU_TOAST_DISABLED: ToastTouchPad=0, ToastWireless=0, KB_ToastNotification=0"
        }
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
        '-TargetUser', "`"$TargetUser`"",
        '-InstallDir', "`"$InstallDir`"",
        '-Elevated'
    )
    if ($KeepToshibaToast) { $argList += '-KeepToshibaToast' }
    $proc = Start-Process -FilePath 'powershell.exe' -ArgumentList $argList -Verb RunAs -Wait -PassThru
    exit $proc.ExitCode
}

# Elevated phase: stop existing instance, deploy binary to C:, register & start HighestAvailable Scheduled Task
if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
    Stop-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
}
Get-Process -Name 'ToshibaNtfyBridge' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
$dstExe = Join-Path $InstallDir 'ToshibaNtfyBridge.exe'
Copy-Item -Path $srcExe -Destination $dstExe -Force

if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
}

$action = New-ScheduledTaskAction -Execute $dstExe -WorkingDirectory $InstallDir
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $TargetUser
$principal = New-ScheduledTaskPrincipal -UserId $TargetUser -LogonType Interactive -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet `
    -AllowStartIfOnBatteries `
    -DontStopIfGoingOnBatteries `
    -ExecutionTimeLimit ([TimeSpan]::Zero) `
    -MultipleInstances IgnoreNew `
    -RestartCount 3 `
    -RestartInterval (New-TimeSpan -Minutes 1)

Register-ScheduledTask `
    -TaskName $taskName `
    -Description 'Compal ZSWAA 0x6E ACPI hotkey bridge (F4/F5/F12) + GNOME-style OSD' `
    -Action $action `
    -Trigger $trigger `
    -Principal $principal `
    -Settings $settings `
    -Force | Out-Null

Start-ScheduledTask -TaskName $taskName
Start-Sleep -Milliseconds 600
$running = Get-Process -Name 'ToshibaNtfyBridge' -ErrorAction SilentlyContinue
if (-not $running) {
    throw "Scheduled task terdaftar tetapi proses ToshibaNtfyBridge tidak berjalan."
}
Write-Output "INSTALL_OK: Task=$taskName Exe=$dstExe PID=$($running.Id -join ',')"
