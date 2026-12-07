# TDCPC – TAK Data Connection Package Creator

<p align="center"><img src="docs/logo.png" width="260" alt="TDCPC shield"></p>

[![Buy Me a Coffee](https://img.shields.io/badge/Buy_me_a_coffee-support-FFDD00?logo=buymeacoffee&logoColor=black)](https://www.buymeacoffee.com/sect0101)

**Builds TAK data packages on Windows.** Server connections with their certificates, ATAK settings, maps and files, all in one `.zip` that ATAK, WinTAK and iTAK import. One small program, no installer, and it runs on everything from Windows XP to Windows 11.

> Current version: 2.0.0

## Features

- **Server connections:** one or several TAK Servers in one package, over SSL/TLS, TCP or QUIC
- **Certificates:** a client certificate per user, or certificate enrollment (user name and password, typed on the device or in the package)
- **Certificate checks:** catches a wrong `.p12` password before you hand the package out, and shows each certificate's expiry date with a warning 30 days ahead. Works on old Windows too, even with modern AES-encrypted certificates
- **ATAK settings:** callsign, team, role, units and the other common settings on one tab, plus all 309 settings from ATAK's own settings screens, searchable. **Lock** greys a setting out on the device and **Hide** removes it from the menu
- **Maps and files:** KML/KMZ, GeoTIFF, MBTiles, overlays, icon sets, CoT and anything else. A package can also be just files, with no server
- **Batch:** one package per person, each with their own certificate, callsign, team and role, from a list or a CSV file (Excel works)
- **QR codes:** iTAK and ATAK can add a server by scanning
- **Preview:** shows exactly what goes into the `.zip` before you build it
- **Open a package:** load an existing package (made by TDCPC or TAK Server), change it and build a new one
- **Profiles:** save a whole setup and load it later. Your last entries come back when you restart. Passwords are never saved
- **Leaves your files alone:** builds in memory and writes only the `.zip` you save

## Requirements

| | |
|---|---|
| OS | Windows XP SP3, Vista, 7, 8, 10 or 11 |
| .NET | .NET Framework 4.0 or newer (built into Windows 8, 10 and 11; a free download for XP and 7) |

## Quick start

1. Download `TDCPC-2.0.0.zip` from the latest release, unzip it and run `TDCPC.exe`.
2. **Servers:** click *Add*. Enter a name and the address (for example `tak.example.com`), keep port `8089` and `ssl`, pick the CA trust store `.p12` and its password, then the user's client certificate and its password. Green text means the password is right.
3. Optionally add files on **Files** and settings on **Quick Settings** or **All Settings**.
4. Click **Build Package...** and save the `.zip`.
5. Import it on the device: ATAK *Import Manager*, WinTAK *Data Package Manager*, or open the file in iTAK.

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

## Building from source

The program is C# for .NET Framework 4.0 with no other dependencies. With Mono installed:

```
sh src/build.sh
```

This writes `TDCPC.exe` to the repository root.

## Credits

- QR code encoder ported from the [Project Nayuki QR Code generator](https://www.nayuki.io/page/qr-code-generator-library) (MIT), see `docs/licenses/`
- The ATAK settings list comes from the setting screens and `SupportedPreferenceDisable.txt` in the ATAK-CIV source

TDCPC is not affiliated with or endorsed by the TAK Product Center.

## License

MIT, see [LICENSE](LICENSE).
