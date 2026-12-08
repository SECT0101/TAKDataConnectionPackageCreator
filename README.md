# TDCPC – TAK Data Connection Package Creator

<p align="center"><img src="docs/logo.png" width="260" alt="TDCPC shield"></p>

[![Buy Me a Coffee](https://img.shields.io/badge/Buy_me_a_coffee-support-FFDD00?logo=buymeacoffee&logoColor=black)](https://www.buymeacoffee.com/sect0101)

**Builds TAK data packages on Windows and Linux.** It puts server connections with their certificates, ATAK settings, maps and files into one `.zip` that ATAK, WinTAK and iTAK can import. It is one small program that runs on everything from Windows XP to Windows 11, and on Linux (Ubuntu, Debian, Raspberry Pi OS, Rocky/RHEL, Fedora).

> Current version: 2.0.1

**Running your own TAK Server?** [TAK Data Connection Package Creator Web](https://github.com/SECT0101/TAKDataConnectionPackageCreatorWeb) is the Web Edition. It runs on the server, builds the same packages, and adds TAK users, certificates and fast onboarding.

<p align="center"><img src="docs/screenshots/servers.png" width="800" alt="TDCPC Servers tab"></p>

## Features

- **Server connections:** one or several TAK Servers in one package, over SSL/TLS, TCP or QUIC
- **Certificates:** a client certificate per user, or certificate enrollment (user name and password, typed on the device or in the package)
- **Certificate checks:** catches a wrong `.p12` password before you hand the package out, and shows each certificate's expiry date with a warning 30 days ahead. Works on old Windows too, even with modern AES-encrypted certificates
- **ATAK settings:** callsign, team, role, units and the other common settings on one tab, plus all 309 settings from ATAK's own settings screens, searchable. **Lock** grays a setting out on the device and **Hide** removes it from the menu
- **Maps and files:** KML/KMZ, GeoTIFF, MBTiles, overlays, icon sets, CoT and anything else. A package can also be just files, with no server
- **Batch:** one package per person, each with their own certificate, callsign, team and role, from a list or a CSV file (Excel works)
- **QR codes:** iTAK and ATAK can add a server by scanning
- **Preview:** shows exactly what goes into the `.zip` before you build it
- **Open a package:** load an existing package (made by TDCPC or TAK Server), change it and build a new one
- **Profiles:** save a whole setup and load it later. Your last entries come back when you restart. Passwords are never saved
- **Leaves your files alone:** builds in memory and writes only the `.zip` you save

## Screenshots

| | |
|---|---|
| <img src="docs/screenshots/files.png" width="440" alt="Files"> | <img src="docs/screenshots/quick-settings.png" width="440" alt="Quick Settings"> |
| Files | Quick Settings |
| <img src="docs/screenshots/all-settings.png" width="440" alt="All Settings"> | <img src="docs/screenshots/batch.png" width="440" alt="Batch"> |
| All Settings | Batch |
| <img src="docs/screenshots/preview.png" width="440" alt="Preview"> | <img src="docs/screenshots/qr-code.png" width="440" alt="QR Code"> |
| Preview | QR Code |

All screenshots use demo data and were taken on Linux; on Windows the program uses the normal Windows look.

## Requirements

| | |
|---|---|
| Windows | XP SP3, Vista, 7, 8, 10 or 11, with .NET Framework 4.0 or newer (built into Windows 8, 10 and 11; a free download for XP, Vista and 7) |
| Linux | Ubuntu, Debian, Raspberry Pi OS (Pi 4/5), Rocky, Alma, RHEL or Fedora with a desktop; Mono is installed for you |

## Quick start

1. Download `TDCPC-2.0.1.zip` from the latest release, unzip it and run `TDCPC.exe`.
2. **Servers:** click *Add*. Enter a name and the address (for example `tak.example.com`), keep port `8089` and `ssl`, pick the CA trust store `.p12` and its password, then the user's client certificate and its password. Green text means the password is right.
3. Optionally add files on **Files** and settings on **Quick Settings** or **All Settings**.
4. Click **Build Package...** and save the `.zip`.
5. Import it on the device: ATAK *Import Manager*, WinTAK *Data Package Manager*, or open the file in iTAK.

## Linux

Download `TDCPC-2.0.1-linux.zip` from the latest release and unzip it, then either:

- **Ubuntu, Debian, Raspberry Pi OS:** `sudo apt install ./tdcpc_2.0.1_all.deb`
- **Any supported distro, including Rocky/Alma/RHEL/Fedora:** `sudo ./install.sh` (installs Mono if needed, from EPEL on Rocky/Alma/RHEL). Remove with `sudo ./uninstall.sh`.

Start it from the applications menu or with `tdcpc`. It is the same program as on Windows, running on Mono, so the window keeps its Windows-style controls.

## Package layout

The packages follow the same layout as the connection packages TAK Server makes:

```
MANIFEST/manifest.xml        name, uid, delete-after-import, contents
certs/<name>.pref            server connections (cot_streams) and ATAK settings
certs/<truststore>.p12       CA trust store(s)
certs/<user>.p12             client certificate(s)
<your files>                 maps, overlays, etc.
```

A data package stores the certificate passwords in plain text, as all TAK connection packages do. Treat the `.zip` like a key.

## Repository layout

```
TDCPC.exe              # the release build (Windows and Linux)
src/                   # the program (C#, .NET Framework 4.0)
├── MainForm.cs        # main window, menus, profiles
├── ServersTab.cs, FilesTab.cs, SettingsTabs.cs, BatchTab.cs, PreviewQrTabs.cs
├── Model.cs           # package building and opening
├── Pkcs12.cs          # certificate password and expiry checks
├── AtakPrefs.cs, AtakPrefs.Data.cs   # the ATAK settings list
├── QrCode.cs, Zip.cs, Ui.cs, AboutForm.cs, Program.cs
├── art/               # icon, logo and patch
└── build.sh           # builds TDCPC.exe with Mono
linux/
├── install.sh, uninstall.sh, tdcpc, tdcpc.desktop, icons/
├── package.sh         # builds the .deb and the Linux zip
└── README-LINUX.TXT   # the Linux user guide (in the Linux zip)
docs/
├── README.TXT         # the Windows user guide (in the Windows zip)
├── licenses/          # QR code generator license
├── screenshots/       # demo-data screenshots
├── logo.png           # the TDCPC shield
└── social-preview.png # link preview image
.github/
└── FUNDING.yml        # Buy Me a Coffee (Sponsor button)
```

## Building from source

The program is C# for .NET Framework 4.0 with no other dependencies. With Mono installed:

```
sh src/build.sh        # writes TDCPC.exe to the repository root
sh linux/package.sh    # Linux .deb and zip in linux/dist/
```

## Credits

- QR code encoder ported from the [Project Nayuki QR Code generator](https://www.nayuki.io/page/qr-code-generator-library) (MIT), see `docs/licenses/`
- The ATAK settings list comes from the setting screens and `SupportedPreferenceDisable.txt` in the ATAK-CIV source (GPL-3.0)

## Legal

Use TDCPC only with TAK Servers you administer or are authorized to use. A data package holds certificates and their passwords: keep it as safe as the server. You are responsible for complying with all applicable laws and policies. This project is not affiliated with or endorsed by the TAK Product Center.

## License

GNU GPL-3.0-or-later, see [LICENSE](LICENSE). Copyright (c) 2026 SECT0101.
