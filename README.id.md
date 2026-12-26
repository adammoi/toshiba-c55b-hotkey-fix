# Perbaikan Hotkey Toshiba Satellite C55-B (Windows 10)

> **[English](README.md)** | **[Bahasa Indonesia](README.id.md)**

Bridge ACPI user-mode super ringan tanpa dependensi tambahan + OSD bergaya Linux GNOME untuk laptop **Toshiba Satellite C55-B** (Compal `ZSWAA` / `Dione 10SU`, `ACPI\TOS1900`) di Windows 10 — menghidupkan kembali tombol **F4 (Display)**, **F5 (Toggle TouchPad)**, dan **F12 (Mode Pesawat)** secara responsif tanpa memasang driver kernel unsigned, tanpa mematikan Secure Boot, dan tanpa risiko keyboard error Code 19.

<p align="center">
  <img src="assets/osd-preview.png" alt="Pratinjau OSD icon-only gaya GNOME: TouchPad Aktif, TouchPad Nonaktif, Mode Pesawat Aktif, Wi-Fi Aktif" width="440" />
</p>

---

## Mengapa Hotkey Ini Mati di Windows 10?

Pada motherboard Compal `ZSWAA` (`TOSCPL00`, BIOS `1.30`, *Special Function Mode*), menekan `F4`, `F5`, atau `F12` **tidak** memicu ACPI EC query (`_Q50`). Sebagai gantinya, Embedded Controller (EC):

1. Menulis kode hotkey Toshiba 16-bit ke EC RAM `0x3E..0x3F` (`0x3EF4`): `0x13E` (`F4`), `0x13F` (`F5`), `0x158` (`F12`).
2. Mengirim sinyal doorbell PS/2 **`Make=0x6E UP` (`VKey=0x86`)** melalui perangkat keyboard `ACPI\TOS1106` (`i8042prt`).

Di Linux, modul kernel `toshiba_acpi` memasang filter `i8042` untuk menangkap `0x6E` lalu memanggil `\_SB.PCI0.LPCB.EC0.NTFY()`, yang mengeset `VALZ.TECF = 1` dan mengirim `Notify(VALZ, 0x80)`.

Di Windows 10, peran penerus sinyal tersebut seharusnya dikerjakan driver upper-filter keyboard lama buatan Compal bernama **`CeKbFilter.sys`** (*Toshiba Flash Cards Support Driver*). Driver ini sering hilang atau terhapus setelah upgrade Windows 10 karena rentan memicu keyboard mati (Code 19). Akibatnya, `TVALZ_O.SYS` dan `TCrdMain_Win8.exe` terus menunggu tanpa pernah dibangunkan meskipun hardware dan EC sehat 100%.

### Cara Kerja `ToshibaNtfyBridge`

Driver resmi signed buatan Compal yang sudah terpasang sejak pabrik, **`LPCFilter.sys`** (`PCI\VEN_8086&DEV_9C45&SUBSYS_F91B1179`, menempel langsung pada `\_SB.PCI0.LPCB`), menyediakan IOCTL evaluasi ACPI resmi (`0x22E090` / `0x22E0B0`). `ToshibaNtfyBridge.exe` mendengarkan `Make=0x6E UP` dari `ACPI\TOS1106` melalui `RawInput` lalu menjembatani rantai yang terputus sepenuhnya dari user-mode:

```mermaid
flowchart LR
    EC["EC / Keyboard PS2<br/>ACPI\TOS1106 (0x6E UP)"] --> Bridge["ToshibaNtfyBridge.exe<br/>RawInput + \\.\LPCFilter"]
    Bridge -->|"Baca EC[0x3E..0x3F]<br/>LPCB.EIOR (0x22E0B0)"| Dispatch{"Kode Hotkey"}
    Dispatch -->|"0x13E (F4)"| F4["Clear via LPCB.EIOW<br/>SendInput(Win+P)"]
    Dispatch -->|"0x13F (F5)"| F5["EC0.NTFY (0x22E090)<br/>TVALZ_O -> TCrdMain -> SynCOM<br/>+ OSD Ikon GNOME"]
    Dispatch -->|"0x158 (F12)"| F12["Clear via LPCB.EIOW<br/>IRadioManager::SetSystemRadioState<br/>+ OSD Ikon GNOME"]
```

### Masalah Bawaan OEM yang Sekalian Diselesaikan

| Masalah | Akar Masalah (Hasil Reverse Engineering) | Solusi di `ToshibaNtfyBridge` |
| --- | --- | --- |
| **F4 / F5 / F12 mati di Win10** | Driver `CeKbFilter.sys` tidak ada (`0x6E` -> `EC0.NTFY()`) | Bridge user-mode murni `RawInput` -> `\\.\LPCFilter` (nol driver `.sys` baru, Secure Boot utuh) |
| **F12 tidak responsif selama 5 detik** | `Thotkey.sys` v9.1.0.0 (`EvtDeviceD0Entry`) meng-hardcode timer lockout `5000 ms` (`0x1388`, mengembalikan `STATUS_DEVICE_BUSY`) yang menimpa `TransitionDelayMS`, sekaligus memunculkan bar hitam pojok kiri atas Windows | Toggle langsung lewat API resmi Windows `IRadioManager::SetSystemRadioState` — respons instan, nol lockout 5 detik, nol bar duplikat di kiri atas |
| **F4 memunculkan lingkaran biru loading di kursor** | `TCrdMain_Win8.exe` menjalankan `Presentation.exe` tiap kali `F4` ditekan untuk mengecek registry `Uninstall` Intel WiDi lama | `SendInput(Win+P)` atomik langsung — panel *Project* muncul instan, nol proses baru, nol kursor loading |
| **Windows 10 tidak punya OSD TouchPad** | Windows 10 tidak menyediakan popup bawaan untuk TouchPad; banner lama Toshiba kurang seragam | OSD squircle icon-only gaya GNOME Adwaita (`UpdateLayeredWindow` 32-bit ARGB, click-through, tanpa curi fokus), membaca state asli dari Synaptics COM (`SP_DisableState`) |

---

## Ringkasan Fungsi Tombol

Teruji langsung pada **Toshiba Satellite C55-B** (`PSCLUU`, motherboard Compal `ZSWAA`, BIOS `1.30`, Windows 10 Pro 22H2 x64, *Special Function Mode*):

| Tombol | Fungsi | Penanganan | OSD |
| --- | --- | --- | --- |
| `F1` (`?`) | Help standar Windows | Bawaan Windows (`F1`) | Tidak ada (bukan hotkey EC di C55-B) |
| `F2` / `F3` | Kecerahan Layar Turun / Naik | Native ACPI (`EC0._Q11` / `_Q12`) | Bar Brightness bawaan Windows 10 |
| `F4` | Ganti Layar / Proyektor | `ToshibaNtfyBridge` (`SendInput(Win+P)`) | Panel *Project* bawaan Windows 10 |
| `F5` | Aktif/Nonaktifkan TouchPad | `EC0.NTFY()` -> `TCrdMain_Win8.exe` -> Synaptics COM | Squircle icon-only gaya GNOME (Aktif / Nonaktif) |
| `F6`–`F11` | Media & Volume | Standar HID / PS2 Windows | Bar Volume bawaan Windows 10 |
| `F12` | Toggle Mode Pesawat | `ToshibaNtfyBridge` (`IRadioManager`) | Squircle icon-only gaya GNOME (Pesawat / Wi-Fi) |

---

## Prasyarat

- **Hardware:** Toshiba Satellite C55-B (Compal `ZSWAA` / `Dione 10SU` atau seri Toshiba berbasis Compal lain yang mengirim `Make=0x6E` pada `ACPI\TOS1106` dan memiliki `LPCFilter.sys`).
- **Sistem Operasi:** Windows 10 64-bit (menggunakan compiler bawaan `.NET Framework 4.x` `csc.exe` — tidak perlu Visual Studio, .NET SDK, atau paket eksternal).
- **Driver OEM Bawaan yang Sudah Terpasang:**
  - `LPCFilter.sys` (Compal LPC Lower Filter Driver pada `PCI\VEN_8086&DEV_9C45&SUBSYS_F91B1179`)
  - `TVALZ_O.SYS` + `TCrdMain_Win8.exe` + driver Synaptics TouchPad (`SynCOM`) untuk toggle TouchPad `F5`.

---

## Cara Pakai

### 1. Clone & Build

```powershell
git clone https://github.com/adammoi/toshiba-c55b-hotkey-fix.git
cd toshiba-c55b-hotkey-fix
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build_bridge.ps1
```

Perintah di atas meng-compile [`tools/ToshibaNtfyBridge.cs`](tools/ToshibaNtfyBridge.cs) menjadi `tools/ToshibaNtfyBridge.exe` (~33 KB standalone) memakai compiler C# bawaan Windows.

### 2. Pratinjau OSD (Opsional)

```powershell
.\tools\ToshibaNtfyBridge.exe --test-osd
```

Menampilkan pratinjau keempat ikon OSD (`Touchpad Nonaktif`, `Touchpad Aktif`, `Mode Pesawat Aktif`, `Wi-Fi Aktif`) secara berurutan di tengah bawah layar tanpa mengubah pengaturan sistem.

### 3. Pasang Autostart (Rekomendasi)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\install_bridge.ps1
```

Yang dilakukan [`tools/install_bridge.ps1`](tools/install_bridge.ps1):
- Mematikan toast duplikat Toshiba di `HKCU\Software\TOSHIBA\FlashCards\Config` (`ToastTouchPad=0`, `ToastWireless=0`, `KB_ToastNotification=0`).
- Menyalin `ToshibaNtfyBridge.exe` ke `%LOCALAPPDATA%\ToshibaNtfyBridge\`.
- Meminta izin UAC 1x untuk mendaftarkan dan menjalankan Scheduled Task **`ToshibaNtfyBridge`** (`AtLogOn`, `RunLevel=Highest`) sehingga otomatis jalan tanpa UAC tiap login dan tetap responsif bahkan saat jendela Administrator (seperti Task Manager / Admin PowerShell) sedang fokus.

### 4. Uninstall (Bisa Dikembalikan Penuh)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\uninstall_bridge.ps1
```

Menghapus Scheduled Task, menghentikan dan menghapus folder `%LOCALAPPDATA%\ToshibaNtfyBridge\`, serta mengembalikan flag toast bawaan Toshiba (`ToastTouchPad=1`, `ToastWireless=1`, `KB_ToastNotification=1`).

---

## Opsi CLI

| Flag | Keterangan |
| --- | --- |
| *(tanpa flag)* | Mode default: bridge aktif + OSD squircle **icon-only** gaya GNOME untuk `F5` dan `F12` |
| `--test-osd` | Putar pratinjau 4 ikon OSD secara berurutan lalu keluar |
| `--show-label` | Gunakan bentuk kapsul dengan label teks (`Touchpad On/Off`, `Airplane Mode On/Off`) alih-alih icon-only |
| `--no-f12-osd` | Nonaktifkan OSD custom untuk `F12` (hanya tampilkan OSD untuk `F5`) |
| `--no-osd` | Mode bridge saja tanpa OSD custom |
| `--log <path>` | Tulis log diagnostik ber-timestamp ke `<path>` |

---

## Keamanan & Privasi

- **Tanpa modifikasi driver kernel:** Hanya memanfaatkan driver resmi signed `LPCFilter.sys` yang sudah ada di perangkat. Secure Boot dan Driver Signature Enforcement tetap utuh.
- **Bukan keylogger:** `RawInput` langsung mengabaikan semua input kecuali break code `Make=0x6E` dari `ACPI\TOS1106`. Tidak ada tombol biasa yang dicatat atau disimpan.
- **Tanpa file proprietary:** Repositori ini hanya berisi source code dan skrip open-source; tidak menyertakan binary driver, DLL, maupun dump firmware BIOS milik Toshiba/Compal.

---

## Sangkalan & Lisensi

Proyek ini merupakan hasil reverse engineering independen komunitas dan tidak berafiliasi dengan Toshiba, Dynabook, maupun Compal Electronics. Gunakan dengan risiko sendiri.

Dirilis di bawah [Lisensi MIT](LICENSE).
