#!/bin/sh
# Builds the Linux release files from ../TDCPC.exe (build it first with src/build.sh):
#   dist/tdcpc_<version>_all.deb            Debian / Ubuntu / Raspberry Pi OS package
#   dist/TDCPC-<version>-linux/             folder for the zip (TDCPC.exe, install.sh, the .deb ...)
set -e
cd "$(dirname "$0")"
VERSION=2.0.1
ROOT="$(pwd)/.."
DIST="$(pwd)/dist"
EXE="$ROOT/TDCPC.exe"
[ -f "$EXE" ] || { echo "Build TDCPC.exe first (src/build.sh)"; exit 1; }
rm -rf "$DIST"
mkdir -p "$DIST"

# ---------------- .deb ----------------
PKG="$DIST/deb"
install -d "$PKG/DEBIAN" "$PKG/usr/lib/tdcpc" "$PKG/usr/bin" "$PKG/usr/share/applications" "$PKG/usr/share/doc/tdcpc"
install -m 644 "$EXE" "$PKG/usr/lib/tdcpc/TDCPC.exe"
install -m 755 tdcpc "$PKG/usr/bin/tdcpc"
install -m 644 tdcpc.desktop "$PKG/usr/share/applications/tdcpc.desktop"
for s in 16 24 32 48 64 128 256; do
    install -d "$PKG/usr/share/icons/hicolor/${s}x${s}/apps"
    install -m 644 "icons/tdcpc-$s.png" "$PKG/usr/share/icons/hicolor/${s}x${s}/apps/tdcpc.png"
done
{
    echo "Format: https://www.debian.org/doc/packaging-manuals/copyright-format/1.0/"
    echo "Upstream-Name: TDCPC"
    echo
    echo "Files: *"
    echo "Copyright: 2026 SECT0101"
    echo "License: GPL-3.0+"
    sed 's/^$/./; s/^/ /' "$ROOT/LICENSE"
} > "$PKG/usr/share/doc/tdcpc/copyright"
printf 'tdcpc (%s) stable; urgency=medium\n\n  * Linux support (Mono): .deb package and install script.\n\n -- SECT0101 <79482336+SECT0101@users.noreply.github.com>  %s\n' \
    "$VERSION" "$(date -R)" | gzip -9n > "$PKG/usr/share/doc/tdcpc/changelog.gz"
SIZE=$(du -sk "$PKG/usr" | cut -f1)
cat > "$PKG/DEBIAN/control" <<EOF
Package: tdcpc
Version: $VERSION
Section: net
Priority: optional
Architecture: all
Depends: mono-runtime (>= 6.8), libmono-system-windows-forms4.0-cil | mono-libraries, libmono-system-core4.0-cil | mono-libraries, libgdiplus
Installed-Size: $SIZE
Maintainer: SECT0101 <79482336+SECT0101@users.noreply.github.com>
Description: TAK Data Connection Package Creator
 Builds TAK data packages for ATAK, WinTAK and iTAK: server connections
 with their certificates, ATAK settings (with lock and hide), maps and
 other files. Includes certificate password and expiry checks, batch
 packages per person, iTAK/ATAK QR codes and saved profiles.
EOF
cat > "$PKG/DEBIAN/postinst" <<'EOF'
#!/bin/sh
set -e
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q /usr/share/applications || true
command -v gtk-update-icon-cache >/dev/null 2>&1 && gtk-update-icon-cache -q -t /usr/share/icons/hicolor || true
exit 0
EOF
cp "$PKG/DEBIAN/postinst" "$PKG/DEBIAN/postrm"
chmod 755 "$PKG/DEBIAN/postinst" "$PKG/DEBIAN/postrm"
dpkg-deb --root-owner-group -Zxz --build "$PKG" "$DIST/tdcpc_${VERSION}_all.deb" >/dev/null
rm -rf "$PKG"

# ---------------- zip folder ----------------
Z="$DIST/TDCPC-$VERSION-linux"
install -d "$Z/icons"
install -m 644 "$EXE" "$Z/TDCPC.exe"
install -m 755 tdcpc install.sh uninstall.sh "$Z/"
install -m 644 tdcpc.desktop "$Z/"
install -m 644 icons/*.png "$Z/icons/"
install -m 644 README-LINUX.TXT "$Z/README.TXT"
install -m 644 "$ROOT/LICENSE" "$Z/LICENSE.TXT"
install -m 644 "$DIST/tdcpc_${VERSION}_all.deb" "$Z/"
(cd "$DIST" && zip -q -r -X "TDCPC-$VERSION-linux.zip" "TDCPC-$VERSION-linux")
echo "built: $DIST/tdcpc_${VERSION}_all.deb and $DIST/TDCPC-$VERSION-linux.zip"
