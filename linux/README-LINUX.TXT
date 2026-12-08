TDCPC - TAK Data Connection Package Creator 2.0.1 for Linux
==========================================================

The same TDCPC program as on Windows, running on Mono. Builds TAK data
packages: server connections with their certificates, ATAK settings,
maps and files, in one .zip that ATAK, WinTAK and iTAK import.

Runs on: Ubuntu, Debian, Raspberry Pi OS (Pi 4/5), Rocky, Alma, RHEL
and Fedora. Needs a desktop (X11 or Wayland with XWayland).

INSTALL - pick one
A) Ubuntu, Debian, Raspberry Pi OS: install the .deb
     sudo apt install ./tdcpc_2.0.1_all.deb
   apt installs Mono with it.

B) Any of the above, including Rocky/Alma/RHEL/Fedora: run the script
     sudo ./install.sh
   It installs Mono if needed (Rocky/Alma/RHEL: from EPEL), then TDCPC.
   Remove later with:  sudo ./uninstall.sh

START
From your applications menu (TDCPC), or type:  tdcpc

QUICK START
1. Servers tab: click Add. Enter a name and the server address (for example
   tak.example.com), keep port 8089 and ssl. Pick the CA trust store (.p12)
   and its password, then the user's client certificate and its password.
   Green text = the password is right; red = wrong password.
   No client certificate? Choose "Certificate enrollment".
2. Optional: Files tab for maps (KML/KMZ, GeoTIFF, MBTiles) and other files;
   Quick Settings / All Settings for callsign, team, role, units and any
   ATAK setting. Lock = grayed out on the device, Hide = removed from its menu.
3. Click Build Package... and save the .zip.
4. Import it: ATAK Import Manager, WinTAK Data Package Manager, or open the
   file in iTAK.

NOTES
- Profiles and your last entries are kept in ~/.config/TDCPC. Passwords are
  never saved.
- The window uses Mono's Windows-style controls, so it looks a little
  different from other Linux apps. Everything works the same as on Windows.

IMPORTANT
A TAK data package stores the certificate passwords in plain text, like
every TAK connection package. Treat the .zip like a key.

Copyright (c) 2026 SECT0101. GNU GPL-3.0-or-later (see LICENSE.TXT).
QR encoder: Project Nayuki QR Code generator (MIT).
ATAK settings list from the ATAK-CIV source (GPL-3.0).
Not affiliated with or endorsed by the TAK Product Center.
