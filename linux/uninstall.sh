#!/bin/sh
# Removes TDCPC that was installed with install.sh. Mono is left installed.
# Your saved profiles in ~/.config/TDCPC are kept.
set -e
PREFIX=/usr/local
if [ "$(id -u)" -ne 0 ]; then
    echo "Please run as root:  sudo ./uninstall.sh"
    exit 1
fi
rm -f "$PREFIX/bin/tdcpc" "$PREFIX/share/applications/tdcpc.desktop"
rm -f "$PREFIX/lib/tdcpc/TDCPC.exe"
rmdir "$PREFIX/lib/tdcpc" 2>/dev/null || true
for s in 16 24 32 48 64 128 256; do
    rm -f "$PREFIX/share/icons/hicolor/${s}x${s}/apps/tdcpc.png"
done
rm -f "$PREFIX/share/doc/tdcpc/README.TXT" "$PREFIX/share/doc/tdcpc/LICENSE.TXT"
rmdir "$PREFIX/share/doc/tdcpc" 2>/dev/null || true
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q "$PREFIX/share/applications" || true
echo "TDCPC removed. Mono was left installed. Your profiles in ~/.config/TDCPC were kept."
