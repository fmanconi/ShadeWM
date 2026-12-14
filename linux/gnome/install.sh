#!/usr/bin/env bash
set -euo pipefail

UUID="shadewm@fmanconi.github.io"
SRC_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DEST_DIR="${HOME}/.local/share/gnome-shell/extensions/${UUID}"

echo "Compiling GSettings schema..."
glib-compile-schemas "${SRC_DIR}/schemas"

echo "Installing to ${DEST_DIR}..."
mkdir -p "$(dirname "${DEST_DIR}")"
rm -rf "${DEST_DIR}"
cp -r "${SRC_DIR}" "${DEST_DIR}"

if command -v gnome-extensions >/dev/null 2>&1; then
  gnome-extensions enable "${UUID}" || true
fi

echo "ShadeWM GNOME Shell extension installed! Restart GNOME Shell (Alt+F2 -> r on X11, or log out/in on Wayland) to activate."
