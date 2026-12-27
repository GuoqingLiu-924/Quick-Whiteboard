#!/usr/bin/env bash
set -euo pipefail

script_directory="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
if [[ -d "$script_directory/dist/QuickWhiteboard-linux-x64" ]]; then
    source_directory="$script_directory/dist/QuickWhiteboard-linux-x64"
else
    source_directory="$script_directory/QuickWhiteboard-linux-x64"
fi
install_directory="${XDG_DATA_HOME:-$HOME/.local/share}/quick-whiteboard"
applications_directory="${XDG_DATA_HOME:-$HOME/.local/share}/applications"

if [[ ! -x "$source_directory/QuickWhiteboard" ]]; then
    echo "The self-contained Linux build was not found at $source_directory" >&2
    echo "Run the Release publish command first, or use the supplied package folder." >&2
    exit 1
fi

mkdir -p "$install_directory" "$applications_directory"
cp -a "$source_directory/." "$install_directory/"
chmod +x "$install_directory/QuickWhiteboard"

cat > "$applications_directory/quick-whiteboard.desktop" <<DESKTOP
[Desktop Entry]
Type=Application
Name=Quick Whiteboard
Comment=Light cross-platform desktop whiteboard
Exec=$install_directory/QuickWhiteboard
Terminal=false
Categories=Graphics;
Icon=$install_directory/Assets/quick-whiteboard.png
StartupWMClass=QuickWhiteboard
StartupNotify=true
DESKTOP

echo "Quick Whiteboard installed to $install_directory"
echo "You can launch it from the desktop application menu."
