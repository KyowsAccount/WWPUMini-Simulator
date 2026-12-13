#!/bin/bash
# Abre o simulador em telas virtuais (Xvfb) de várias resoluções e escalas de interface e roda check_ui_fit.gd.
# Precisa de: Xvfb, o Godot 4.7.2 .NET em $GODOT e `dotnet build godot/Wwpu.Godot.csproj` feito antes.
#   GODOT=/caminho/Godot_v4.7.2-stable_mono_linux.x86_64 bash scripts/check_ui_resolutions.sh [--shots pasta]
# Com --shots, também grava uma captura PNG de cada combinação (precisa do ImageMagick: import).
set -u
# sem o .NET no ambiente o Godot dá "signal 11" ao carregar a cena (log: "Failed to load hostfxr")
export DOTNET_ROOT="${DOTNET_ROOT:-/root/.dotnet}"
export PATH="$PATH:$DOTNET_ROOT"
GODOT="${GODOT:-godot}"
SHOTS=""
if [ "${1:-}" = "--shots" ]; then SHOTS="$2"; mkdir -p "$SHOTS"; fi
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SIZES="800x600 1024x600 1024x768 1280x720 1280x800 1366x768 1440x900 1600x900 1920x1080 1920x1200 2560x1440 3440x1440 3840x2160"
SCALES="0 5 10 -3"   # passos de Ctrl+ (+0,1 cada): 100%, 150%, 200%, 70%
failed=0
n=$((300 + RANDOM % 100))
for size in $SIZES; do
  for steps in $SCALES; do
    n=$((n + 1))
    Xvfb :$n -screen 0 ${size}x24 >/dev/null 2>&1 & xvfb=$!
    sleep 1.5
    out=$(HOME=$(mktemp -d) DISPLAY=:$n timeout 90 "$GODOT" --path "$ROOT/godot" --rendering-driver opengl3 \
          -s "$ROOT/scripts/check_ui_fit.gd" -- "$steps" 2>&1 | grep -E "^(OK|FALHA|      )")
    if [ -n "$SHOTS" ]; then
      # segunda abertura só para fotografar (a primeira fecha ao terminar o script)
      HOME=$(mktemp -d) DISPLAY=:$n timeout 40 "$GODOT" --path "$ROOT/godot" --rendering-driver opengl3 >/dev/null 2>&1 & app=$!
      sleep 14
      DISPLAY=:$n import -window root "$SHOTS/${size}_escala${steps}.png" 2>/dev/null
      kill $app 2>/dev/null
    fi
    kill $xvfb 2>/dev/null
    wait $xvfb 2>/dev/null
    if [ -z "$out" ]; then out="FALHA ${size} escala+${steps}: o Godot não respondeu"; fi
    echo "$out"
    if echo "$out" | grep -q "^FALHA"; then failed=1; fi
  done
done
exit $failed
