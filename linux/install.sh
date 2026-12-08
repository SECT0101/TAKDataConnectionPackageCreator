#!/bin/sh
# TDCPC 2.0.1 installer for Linux (Ubuntu, Debian, Raspberry Pi OS, Rocky, Alma, RHEL, Fedora).
# Installs Mono if needed, then TDCPC into /usr/local with a menu entry.
# Run from the unzipped TDCPC folder:  sudo ./install.sh
set -e

HERE="$(cd "$(dirname "$0")" && pwd)"
PREFIX=/usr/local

if [ "$(id -u)" -ne 0 ]; then
    echo "Please run as root:  sudo ./install.sh"
    exit 1
fi
if [ ! -f "$HERE/TDCPC.exe" ]; then
    echo "TDCPC.exe is missing. Run install.sh from the unzipped TDCPC folder."
    exit 1
fi

ID=""; ID_LIKE=""; VERSION_ID=""
[ -r /etc/os-release ] && . /etc/os-release
FAMILY="$ID $ID_LIKE"

have_mono_winforms() {
    command -v mono >/dev/null 2>&1 || return 1
    for d in /usr/lib/mono/4.5 /usr/lib64/mono/4.5 /usr/local/lib/mono/4.5; do
        [ -f "$d/System.Windows.Forms.dll" ] && return 0
    done
    return 1
}

install_mono() {
    case "$FAMILY" in
        *debian*|*ubuntu*|*raspbian*)
            echo "Installing Mono with apt..."
            apt-get update
            if apt-cache show libmono-system-windows-forms4.0-cil >/dev/null 2>&1; then
                apt-get install -y mono-runtime libmono-system-windows-forms4.0-cil libmono-system-core4.0-cil libgdiplus
            else
                apt-get install -y mono-runtime mono-libraries libgdiplus
            fi
            ;;
        *fedora*)
            echo "Installing Mono with dnf..."
            dnf install -y mono-core mono-winforms libgdiplus
            ;;
        *rhel*|*centos*|*rocky*|*almalinux*)
            echo "Installing Mono from EPEL with dnf..."
            if ! rpm -q epel-release >/dev/null 2>&1; then
                if ! dnf install -y epel-release; then
                    MAJOR="$(echo "$VERSION_ID" | cut -d. -f1)"
                    dnf install -y "https://dl.fedoraproject.org/pub/epel/epel-release-latest-$MAJOR.noarch.rpm"
                fi
            fi
            dnf install -y mono-core mono-winforms libgdiplus
            ;;
        *)
            echo "I don't know how to install Mono on this system ($ID)."
            echo "Install Mono with Windows Forms support (mono + System.Windows.Forms + libgdiplus), then run this again."
            exit 1
            ;;
    esac
}

if have_mono_winforms; then
    echo "Mono with Windows Forms is already installed."
else
    install_mono
fi

echo "Installing TDCPC into $PREFIX..."
install -d "$PREFIX/lib/tdcpc" "$PREFIX/bin" "$PREFIX/share/applications" "$PREFIX/share/doc/tdcpc"
install -m 644 "$HERE/TDCPC.exe" "$PREFIX/lib/tdcpc/TDCPC.exe"
install -m 755 "$HERE/tdcpc" "$PREFIX/bin/tdcpc"
install -m 644 "$HERE/tdcpc.desktop" "$PREFIX/share/applications/tdcpc.desktop"
for s in 16 24 32 48 64 128 256; do
    install -d "$PREFIX/share/icons/hicolor/${s}x${s}/apps"
    install -m 644 "$HERE/icons/tdcpc-$s.png" "$PREFIX/share/icons/hicolor/${s}x${s}/apps/tdcpc.png"
done
for f in README.TXT LICENSE.TXT; do
    [ -f "$HERE/$f" ] && install -m 644 "$HERE/$f" "$PREFIX/share/doc/tdcpc/$f"
done
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q "$PREFIX/share/applications" || true
command -v gtk-update-icon-cache >/dev/null 2>&1 && gtk-update-icon-cache -q -t "$PREFIX/share/icons/hicolor" || true

echo
echo "TDCPC is installed. Start it from your applications menu (TDCPC) or by typing:  tdcpc"
echo "To remove it later:  sudo ./uninstall.sh"
