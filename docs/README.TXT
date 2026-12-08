TDCPC - TAK Data Connection Package Creator 2.0.1
=================================================

Builds TAK data packages: server connections with their certificates,
ATAK settings, maps and files, in one .zip that ATAK, WinTAK and iTAK import.

Runs on Windows XP SP3 through Windows 11 with .NET Framework 4.0 or newer
(built into Windows 8, 10 and 11). No installer: just run TDCPC.exe.

QUICK START
1. Servers tab: click Add. Enter a name and the server address (for example
   tak.example.com), keep port 8089 and ssl. Pick the CA trust store (.p12)
   and its password, then the user's client certificate and its password.
   Green text = the password is right; red = wrong password.
   No client certificate? Choose "Certificate enrollment": the device asks
   for its user name and password when it connects.
2. Optional: Files tab for maps (KML/KMZ, GeoTIFF, MBTiles) and other files;
   Quick Settings / All Settings for callsign, team, role, units and any
   ATAK setting. Lock = grayed out on the device, Hide = removed from its menu.
3. Click Build Package... and save the .zip.
4. Import it: ATAK Import Manager, WinTAK Data Package Manager, or open the
   file in iTAK.

MORE
- Batch tab: one package per person, each with their own certificate,
  callsign, team and role. Fill in the list or import a CSV
  (Save CSV template... gives you one to fill in with Excel).
- QR Code tab: iTAK and ATAK can add a server by scanning.
- Preview tab: exactly what goes into the .zip.
- File > Open package: load an existing package, change it, build a new one.
- File > Save/Load profile: keep a whole setup for next time.
  Passwords are never saved; enter them again each time.

IMPORTANT
A TAK data package stores the certificate passwords in plain text, like
every TAK connection package. Treat the .zip like a key.

Copyright (c) 2026 SECT0101. GNU GPL-3.0-or-later (see LICENSE.TXT).
QR encoder: Project Nayuki QR Code generator (MIT).
ATAK settings list from the ATAK-CIV source (GPL-3.0).
Not affiliated with or endorsed by the TAK Product Center.
