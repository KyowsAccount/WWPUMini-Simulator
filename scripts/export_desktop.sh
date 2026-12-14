#!/usr/bin/env bash
set -euo pipefail

# Uso: ./scripts/export_desktop.sh [Linux|"Windows Desktop"] [caminho_binario_godot]
PRESET="${1:-Linux}"
GODOT_BIN="${2:-${GODOT_BIN:-godot4}}"
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_DIR="$ROOT_DIR/godot"

if ! command -v "$GODOT_BIN" >/dev/null 2>&1; then
  echo "Erro: executável do Godot .NET não encontrado ('$GODOT_BIN')."
  echo "Instale o Godot 4.7.2 .NET com Export Templates ou informe o caminho via GODOT_BIN."
  exit 1
fi

if [ ! -f "$GODOT_DIR/export_presets.cfg" ]; then
  echo "Copiando modelo godot/export_presets.cfg.example -> godot/export_presets.cfg..."
  cp "$GODOT_DIR/export_presets.cfg.example" "$GODOT_DIR/export_presets.cfg"
fi

echo "[1/3] Validando build e testes .NET..."
dotnet build "$ROOT_DIR/WwpuMiniSimulator.sln" --nologo -v q
dotnet test "$ROOT_DIR/WwpuMiniSimulator.sln" --no-build --nologo -v q

if [ "$PRESET" = "Windows Desktop" ]; then
  OUT_DIR="$ROOT_DIR/exports/windows"
  OUT_BIN="$OUT_DIR/WWPUMiniSimulator.exe"
else
  OUT_DIR="$ROOT_DIR/exports/linux"
  OUT_BIN="$OUT_DIR/WWPUMiniSimulator.x86_64"
fi

mkdir -p "$OUT_DIR"
echo "[2/3] Exportando preset '$PRESET'..."
"$GODOT_BIN" --headless --path "$GODOT_DIR" --export-release "$PRESET" "$OUT_BIN"

echo "[3/3] Copiando gpu_commands.json, textures/ e examples/ ao lado do executável..."
cp "$GODOT_DIR/gpu_commands.json" "$OUT_DIR/gpu_commands.json"
mkdir -p "$OUT_DIR/textures"
cp "$GODOT_DIR/textures/"*.png "$OUT_DIR/textures/"
rm -rf "$OUT_DIR/examples" && cp -r "$ROOT_DIR/examples" "$OUT_DIR/examples"

echo "Concluído: $OUT_BIN"
