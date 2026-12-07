# Changelog

TDCPC versions. Newest first.

## 2.0.0
First release under the TDCPC name: a rework of an older, unnamed Mission Package Creator.

Fixes:
- Packages held only the certificates, preferences and XML files, not the whole chosen folder
- No crash when the save dialog is cancelled or the .zip already exists; a failed build never leaves a broken package
- The source folder is never written to (no more MANIFEST folder or stray .pref files left behind)
- Certificates picked from any folder are included
- The file list no longer doubles up when you search twice
- Empty boxes are caught before building
- Names and passwords with &, < or " no longer break the package
- Names made only of symbols no longer produce a ".pref" file with no name

New:
- Several servers in one package; SSL, TCP or QUIC; client certificate or certificate enrollment
- Certificate password check and expiry warning, also for AES certificates on older Windows
- Quick Settings and all 309 ATAK settings, with lock and hide
- Maps and other files, and packages with only files
- Batch: one package per person from a list or CSV
- iTAK and ATAK QR codes
- Preview, open an existing package, saved profiles, last entries remembered (never passwords)
- Delete-after-import and connection widget options
- New name, shield logo and icon; runs on Windows XP SP3 through Windows 11
