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
    Dispatch -->|"0x13F (F5)"| F5["Synaptics COM (SP_DisableState)<br/>Clear via LPCB.EIOW + OSD GNOME<br/>(Fallback: EC0.NTFY)"]
    Dispatch -->|"0x158 (F12)"| F12["Clear via LPCB.EIOW<br/>IRadioManager::SetSystemRadioState<br/>+ OSD Ikon GNOME"]
```

### Masalah Bawaan OEM yang Sekalian Diselesaikan

| Masalah | Akar Masalah (Hasil Reverse Engineering) | Solusi di `ToshibaNtfyBridge` |
| --- | --- | --- |
| **F4 / F5 / F12 mati di Win10** | Driver `CeKbFilter.sys` tidak ada (`0x6E` -> `EC0.NTFY()`) | Bridge user-mode murni `RawInput` -> `\\.\LPCFilter` (nol driver `.sys` baru, Secure Boot utuh) |
| **Toggle TouchPad F5 lambat / rapuh** | Jalur lama mengarahkan `0x13F` lewat `EC0.NTFY()` -> `TVALZ_O.SYS` -> `TCrdMain_Win8.exe` -> Synaptics COM, sehingga gagal saat stack lama tidak terpasang | Toggle langsung lewat Synaptics COM (`SynCtrl.SynAPICtrl`, `SP_DisableState`) dengan kode EC dibersihkan via `LPCB.EIOW` — OSD instan, nol ketergantungan pada `TVALZ_O.SYS` / `TCrdMain_Win8.exe`; fallback otomatis `EC0.NTFY()` untuk TouchPad non-Synaptics (ELAN/ALPS) |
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
| `F5` | Aktif/Nonaktifkan TouchPad | `ToshibaNtfyBridge` (langsung Synaptics COM `SP_DisableState`, fallback `EC0.NTFY()`) | Squircle icon-only gaya GNOME (Aktif / Nonaktif) |
| `F6`–`F11` | Media & Volume | Standar HID / PS2 Windows | Bar Volume bawaan Windows 10 |
| `F12` | Toggle Mode Pesawat | `ToshibaNtfyBridge` (`IRadioManager`) | Squircle icon-only gaya GNOME (Pesawat / Wi-Fi) |

---

## Prasyarat & Kompatibilitas

`ToshibaNtfyBridge` **tidak terikat pada versi driver OEM tertentu**: tidak ada binary patching dan tidak ada offset driver yang di-hardcode. Program ini hanya memakai antarmuka publik — IOCTL evaluasi ACPI melalui `LPCFilter.sys`, API Synaptics COM, dan API Win32 standar. Perbedaan versi minor driver maupun build Windows 10 (20H2 / 21H2 / 22H2) aman.

### Prasyarat Minimal per Komponen

| Komponen | Alasan Dibutuhkan | Tingkat Kebutuhan |
| --- | --- | --- |
| **Windows 10 x64** (bawaan `.NET Framework 4.x`, `IRadioManager`, `SendInput`) | Runtime, toolchain build (`csc.exe`), serta toggle Display / Radio bawaan Windows | Wajib untuk semua fitur; versi minor Win10 (20H2/21H2/22H2) tidak berpengaruh |
| **BIOS Compal `ZSWAA` / `Dione 10SU`** (`ACPI\TOS1106` `Make=0x6E`, `LPCB.EIOR`/`EIOW`, `EC0.NTFY`, EC RAM `0x3EF4`) | Mengirim doorbell hotkey `0x6E` dan menyimpan kode hotkey di EC RAM | Wajib untuk semua fitur; versi BIOS C55-B lain umumnya kompatibel |
| **`LPCFilter.sys`** (`\\.\LPCFilter`, IOCTL `0x22E090` / `0x22E0B0`) | Membaca/membersihkan kode hotkey EC dan memanggil `EC0.NTFY()` dari user mode | **Wajib mutlak** untuk `F4`, `F5`, dan `F12`; perbedaan versi minor aman. Tanpa ini, hotkey yang dijembatani tidak akan terpicu |
| **Driver Synaptics TouchPad** (`SynCOM` / `SynCtrl.SynAPICtrl`) | Toggle TouchPad `F5` langsung dan pembacaan status OSD `F5` | Wajib untuk toggle TouchPad `F5` langsung dan OSD `F5`; perbedaan versi minor aman. Instalasi Windows 10 bersih cukup dengan **`LPCFilter.sys` + driver Synaptics saja** (tanpa Toshiba Value Added Package / software Function Key) |
| **`TVALZ_O.SYS` + `TCrdMain_Win8.exe`** | Jalur konsumen lama `EC0.NTFY()` | **Opsional** — hanya dipakai sebagai fallback otomatis jika Synaptics COM tidak tersedia (mis. TouchPad ELAN/ALPS) |

> [!WARNING]
> **Konflik double-trigger `CeKbFilter.sys`:** Jika `CeKbFilter.sys` lama dari Compal masih aktif di `UpperFilters` keyboard, menjalankan `ToshibaNtfyBridge` bersamanya dapat memicu hotkey ganda (satu tekanan tombol ditangani dua kali — mis. `F5` langsung aktif lalu nonaktif lagi). `install_bridge.ps1` dan `ToshibaNtfyBridge.exe --log <path>` otomatis memeriksa keberadaan `CeKbFilter` (serta memperingatkan jika `LPCFilter` tidak ada) sehingga konflik bisa langsung terdeteksi dan diselesaikan.

---

## Cara Pakai

### 1. Unduh atau Clone & Build

Unduh `ToshibaNtfyBridge.exe` siap pakai dari [GitHub Releases](https://github.com/adammoi/toshiba-c55b-hotkey-fix/releases) lalu letakkan di `tools\`, atau clone repositori dan build dari source:

```powershell
git clone https://github.com/adammoi/toshiba-c55b-hotkey-fix.git
cd toshiba-c55b-hotkey-fix
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build_bridge.ps1
```

Perintah di atas meng-compile [`tools/ToshibaNtfyBridge.cs`](tools/ToshibaNtfyBridge.cs) menjadi `tools/ToshibaNtfyBridge.exe` (~35 KB standalone) memakai compiler C# bawaan Windows.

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
- Menjalankan preflight check: memperingatkan jika `CeKbFilter` aktif di `UpperFilters` keyboard (konflik double-trigger) dan memperingatkan jika service `LPCFilter` tidak berjalan.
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
