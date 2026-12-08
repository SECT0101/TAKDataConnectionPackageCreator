#!/bin/sh
# Builds TDCPC.exe for .NET Framework 4.0 (runs on Windows XP SP3 through Windows 11).
# Needs Mono's C# compiler (mcs) and its 4.0 reference assemblies.
set -e
cd "$(dirname "$0")"
API=${API:-/usr/lib/mono/4.0-api}
mcs -nologo -nostdlib -noconfig -optimize+ -target:winexe -platform:anycpu \
    -out:../TDCPC.exe -win32icon:art/TDCPC.ico \
    -resource:art/logo_small.png,logo_small.png -resource:art/patch.png,patch.png -resource:art/TDCPC.ico,TDCPC.ico \
    -r:$API/mscorlib.dll -r:$API/System.dll -r:$API/System.Core.dll -r:$API/System.Xml.dll \
    -r:$API/System.Drawing.dll -r:$API/System.Windows.Forms.dll -r:$API/System.Security.dll \
    *.cs
echo "built ../TDCPC.exe"
