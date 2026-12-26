# Toshiba Satellite C55-B Hotkey Fix (Windows 10)

> **[English](README.md)** | **[Bahasa Indonesia](README.id.md)**

A lightweight, zero-dependency user-mode ACPI bridge and Linux GNOME-style OSD for **Toshiba Satellite C55-B** (Compal `ZSWAA` / `Dione 10SU`, `ACPI\TOS1900`) laptops running Windows 10 — restoring native **F4 (Display)**, **F5 (TouchPad toggle)**, and **F12 (Airplane Mode)** without installing unsigned kernel drivers, disabling Secure Boot, or risking keyboard Code 19 errors.

<p align="center">
  <img src="assets/osd-preview.png" alt="GNOME-style icon-only OSD preview: TouchPad On, TouchPad Off, Airplane Mode On, Wireless On" width="440" />
</p>

---

## Why These Hotkeys Fail on Windows 10

On Compal `ZSWAA` motherboards (`TOSCPL00`, BIOS `1.30`, Special Function Mode), pressing `F4`, `F5`, or `F12` does **not** raise an ACPI EC query (`_Q50`). Instead, the Embedded Controller:

1. Writes the 16-bit Toshiba hotkey code into EC RAM `0x3E..0x3F` (`0x3EF4`): `0x13E` (`F4`), `0x13F` (`F5`), `0x158` (`F12`).
2. Emits a PS/2 keyboard doorbell scancode **`Make=0x6E UP` (`VKey=0x86`)** via `ACPI\TOS1106` (`i8042prt`).

On Linux, `toshiba_acpi` installs an `i8042` filter that catches `0x6E` and calls `\_SB.PCI0.LPCB.EC0.NTFY()`, which sets `VALZ.TECF = 1` and fires `Notify(VALZ, 0x80)`.

On Windows 10, that doorbell step depended on Compal's legacy keyboard upper-filter driver **`CeKbFilter.sys`** (*Toshiba Flash Cards Support Driver*), which is often missing or removed after Windows 10 upgrades due to keyboard Code 19 breakage. Without it, `TVALZ_O.SYS` and `TCrdMain_Win8.exe` sit idle forever even though the hardware and EC are completely healthy.

### How `ToshibaNtfyBridge` Solves It

Compal's pre-installed, signed **`LPCFilter.sys`** driver (`PCI\VEN_8086&DEV_9C45&SUBSYS_F91B1179`, attached directly to `\_SB.PCI0.LPCB`) exposes official ACPI evaluation IOCTLs (`0x22E090` / `0x22E0B0`). `ToshibaNtfyBridge.exe` listens globally for `Make=0x6E UP` from `ACPI\TOS1106` via `RawInput` and bridges the missing link cleanly in user mode:

```mermaid
flowchart LR
    EC["EC / PS2 Keyboard<br/>ACPI\TOS1106 (0x6E UP)"] --> Bridge["ToshibaNtfyBridge.exe<br/>RawInput + \\.\LPCFilter"]
    Bridge -->|"Peek EC[0x3E..0x3F]<br/>LPCB.EIOR (0x22E0B0)"| Dispatch{"Hotkey Code"}
    Dispatch -->|"0x13E (F4)"| F4["Clear via LPCB.EIOW<br/>SendInput(Win+P)"]
    Dispatch -->|"0x13F (F5)"| F5["Synaptics COM (SP_DisableState)<br/>Clear via LPCB.EIOW + GNOME OSD<br/>(Fallback: EC0.NTFY)"]
    Dispatch -->|"0x158 (F12)"| F12["Clear via LPCB.EIOW<br/>IRadioManager::SetSystemRadioState<br/>+ GNOME Icon OSD"]
```

### OEM Quirks Fixed Along the Way

| Issue | Root Cause Found via RE | Fix in `ToshibaNtfyBridge` |
| --- | --- | --- |
| **F4 / F5 / F12 dead on Win10** | Missing `CeKbFilter.sys` (`0x6E` -> `EC0.NTFY()`) | Pure user-mode `RawInput` -> `\\.\LPCFilter` ACPI bridge (no custom `.sys`, Secure Boot intact) |
| **F5 TouchPad toggle slow / fragile** | Legacy path routed `0x13F` through `EC0.NTFY()` -> `TVALZ_O.SYS` -> `TCrdMain_Win8.exe` -> Synaptics COM, so it broke whenever the legacy stack was missing | Direct Synaptics COM toggle (`SynCtrl.SynAPICtrl`, `SP_DisableState`) with EC code cleared via `LPCB.EIOW` — instant OSD, zero dependency on `TVALZ_O.SYS` / `TCrdMain_Win8.exe`; automatic `EC0.NTFY()` fallback for non-Synaptics (ELAN/ALPS) touchpads |
| **F12 unresponsive for 5 seconds** | `Thotkey.sys` v9.1.0.0 `EvtDeviceD0Entry` hardcodes a `5000 ms` (`0x1388`) transition lockout (`STATUS_DEVICE_BUSY`), overwriting `TransitionDelayMS`, and forces Win10's top-left flyout | Direct Windows `IRadioManager::SetSystemRadioState` toggle — instant response, zero 5 s lockout, no duplicate top-left bar |
| **F4 shows blue loading cursor** | `TCrdMain_Win8.exe` spawns `Presentation.exe` on every `F4` press to scan Uninstall registry for legacy Intel WiDi | Direct atomic `SendInput(Win+P)` — instant native Project sidebar, zero process spawn, zero cursor spinner |
| **No native Win10 TouchPad OSD** | Windows 10 has no built-in TouchPad flyout; Toshiba's legacy banner clashes with modern UI | Per-pixel alpha (`UpdateLayeredWindow`) GNOME Adwaita-style icon-only squircle OSD, polling live Synaptics COM (`SP_DisableState`) |

---

## Key Behavior Matrix

Tested on **Toshiba Satellite C55-B** (`PSCLUU`, motherboard Compal `ZSWAA`, BIOS `1.30`, Windows 10 Pro 22H2 x64, BIOS *Special Function Mode*):

| Key | Function | Handler | OSD |
| --- | --- | --- | --- |
| `F1` (`?`) | Standard Windows Help | Native Windows (`F1`) | None (not an EC hotkey on C55-B) |
| `F2` / `F3` | Brightness Down / Up | Native ACPI (`EC0._Q11` / `_Q12`) | Native Windows 10 Brightness bar |
| `F4` | Display / Project Switch | `ToshibaNtfyBridge` (`SendInput(Win+P)`) | Native Windows 10 Project sidebar |
| `F5` | TouchPad Toggle | `ToshibaNtfyBridge` (direct Synaptics COM `SP_DisableState`, fallback `EC0.NTFY()`) | GNOME-style icon-only squircle (On / Off) |
| `F6`–`F11` | Media & Volume | Native Windows HID / PS2 | Native Windows 10 Volume bar |
| `F12` | Airplane Mode Toggle | `ToshibaNtfyBridge` (`IRadioManager`) | GNOME-style icon-only squircle (Airplane / Wi-Fi) |

---

## Requirements & Compatibility

`ToshibaNtfyBridge` is **not tied to exact OEM driver versions**: there is zero binary patching and zero hardcoded driver offsets. It relies only on public interfaces — ACPI evaluation IOCTLs through `LPCFilter.sys`, the Synaptics COM API, and standard Win32 APIs. Minor driver and Windows 10 build differences (20H2 / 21H2 / 22H2) are safe.

### Minimal Requirements per Component

| Component | Why It Is Needed | Requirement Level |
| --- | --- | --- |
| **Windows 10 x64** (built-in `.NET Framework 4.x`, `IRadioManager`, `SendInput`) | Runtime, build toolchain (`csc.exe`), and native Display / Radio toggles | Required for all features; minor Win10 version (20H2/21H2/22H2) does not matter |
| **Compal `ZSWAA` / `Dione 10SU` BIOS** (`ACPI\TOS1106` `Make=0x6E`, `LPCB.EIOR`/`EIOW`, `EC0.NTFY`, EC RAM `0x3EF4`) | Emits the `0x6E` hotkey doorbell and stores hotkey codes in EC RAM | Required for all features; other C55-B BIOS versions are generally compatible |
| **`LPCFilter.sys`** (`\\.\LPCFilter`, IOCTL `0x22E090` / `0x22E0B0`) | Reads/clears EC hotkey codes and calls `EC0.NTFY()` from user mode | **Strictly required** for `F4`, `F5`, and `F12`; minor version differences safe. Without it, bridged hotkeys do not fire |
| **Synaptics TouchPad driver** (`SynCOM` / `SynCtrl.SynAPICtrl`) | Direct `F5` TouchPad toggle and `F5` OSD state readback | Required for direct `F5` TouchPad toggle and `F5` OSD; minor version differences safe. Clean Windows 10 installs need **only `LPCFilter.sys` + Synaptics driver** (zero Toshiba Value Added Package / Function Key software needed) |
| **`TVALZ_O.SYS` + `TCrdMain_Win8.exe`** | Legacy `EC0.NTFY()` consumer path | **Optional** — only used as automatic fallback if Synaptics COM is absent (e.g., ELAN/ALPS touchpad) |

> [!WARNING]
> **`CeKbFilter.sys` double-trigger conflict:** If Compal's legacy `CeKbFilter.sys` is still active in the keyboard `UpperFilters`, running `ToshibaNtfyBridge` alongside it can cause double-triggered hotkeys (each key press handled twice — e.g., `F5` toggling on and immediately off). `install_bridge.ps1` and `ToshibaNtfyBridge.exe --log <path>` automatically check for `CeKbFilter` (and warn if `LPCFilter` is missing) so you can spot and resolve the conflict.

---

## Quick Start

### 1. Download or Clone & Build

Either download the prebuilt `ToshibaNtfyBridge.exe` from [GitHub Releases](https://github.com/adammoi/toshiba-c55b-hotkey-fix/releases) and place it in `tools\`, or clone the repository and build from source:

```powershell
git clone https://github.com/adammoi/toshiba-c55b-hotkey-fix.git
cd toshiba-c55b-hotkey-fix
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build_bridge.ps1
```

This compiles [`tools/ToshibaNtfyBridge.cs`](tools/ToshibaNtfyBridge.cs) into `tools/ToshibaNtfyBridge.exe` (~35 KB standalone executable) using Windows' built-in C# compiler.

### 2. Preview the OSD (Optional)

```powershell
.\tools\ToshibaNtfyBridge.exe --test-osd
```

Displays all 4 icon-only OSD states (`Touchpad Off`, `Touchpad On`, `Airplane Mode On`, `Wireless On`) sequentially at bottom-center without changing any system state.

### 3. Install Autostart (Recommended)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\install_bridge.ps1
```

What [`tools/install_bridge.ps1`](tools/install_bridge.ps1) does:
- Runs preflight checks: warns if `CeKbFilter` is active in keyboard `UpperFilters` (double-trigger conflict) and warns if the `LPCFilter` service is not running.
- Disables duplicate Toshiba toast popups in `HKCU\Software\TOSHIBA\FlashCards\Config` (`ToastTouchPad=0`, `ToastWireless=0`, `KB_ToastNotification=0`).
- Copies `ToshibaNtfyBridge.exe` to `%LOCALAPPDATA%\ToshibaNtfyBridge\`.
- Prompts once for UAC to register and start a logon Scheduled Task **`ToshibaNtfyBridge`** with `RunLevel=Highest` (runs silently with zero UAC prompt at every logon, and continues working even while elevated windows like Task Manager or Admin PowerShell are focused).

### 4. Uninstall (Fully Reversible)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\uninstall_bridge.ps1
```

Removes the Scheduled Task, stops and deletes `%LOCALAPPDATA%\ToshibaNtfyBridge\`, and restores Toshiba's toast registry flags (`ToastTouchPad=1`, `ToastWireless=1`, `KB_ToastNotification=1`).

---

## CLI Options

| Flag | Description |
| --- | --- |
| *(none)* | Default mode: bridge active + GNOME-style **icon-only** squircle OSD for `F5` and `F12` |
| `--test-osd` | Preview all 4 OSD icons sequentially and exit |
| `--show-label` | Render wider capsule pill with text labels (`Touchpad On/Off`, `Airplane Mode On/Off`) instead of icon-only |
| `--no-f12-osd` | Disable custom OSD on `F12` (keep `F5` TouchPad OSD only) |
| `--no-osd` | Headless bridge mode (no custom OSD) |
| `--log <path>` | Write timestamped diagnostic log to `<path>` |

---

## Security & Privacy

- **Zero kernel driver changes:** Uses only the OEM-signed `LPCFilter.sys` already present on the machine. Secure Boot and Driver Signature Enforcement stay untouched.
- **No keylogging:** `RawInput` immediately discards every event except `Make=0x6E` break code from `ACPI\TOS1106`. No regular keystrokes are stored, logged, or inspected.
- **No proprietary files redistributed:** This repository contains only clean-room source code and scripts; no Toshiba/Compal binaries, drivers, or BIOS dumps are included.

---

## Disclaimer & License

This project is an independent, community reverse-engineering effort and is not affiliated with or endorsed by Toshiba, Dynabook, or Compal Electronics. Use at your own risk.

Licensed under the [MIT License](LICENSE).
