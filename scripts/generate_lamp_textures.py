#!/usr/bin/env python3
"""Gera texturas originais 16x16 em pixel art para as lâmpadas do WWPU Mini Simulator."""

import math
import os
import struct
import zlib


def write_png_rgba(path: str, width: int, height: int, pixels: list[tuple[int, int, int, int]]) -> None:
    raw = bytearray()
    for y in range(height):
        raw.append(0)  # filtro PNG None
        row_start = y * width
        for x in range(width):
            r, g, b, a = pixels[row_start + x]
            raw.extend((r, g, b, a))

    def chunk(tag: bytes, data: bytes) -> bytes:
        crc = zlib.crc32(tag + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)  # RGBA 8-bit
    compressed = zlib.compress(bytes(raw), level=9)
    png_bytes = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", compressed) + chunk(b"IEND", b"")

    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(png_bytes)


def lerp_rgb(c1: tuple[int, int, int], c2: tuple[int, int, int], t: float) -> tuple[int, int, int]:
    t = max(0.0, min(1.0, t))
    return (
        int(round(c1[0] + (c2[0] - c1[0]) * t)),
        int(round(c1[1] + (c2[1] - c1[1]) * t)),
        int(round(c1[2] + (c2[2] - c1[2]) * t)),
    )


def generate_lamp_off() -> list[tuple[int, int, int, int]]:
    pixels: list[tuple[int, int, int, int]] = []
    for y in range(16):
        for x in range(16):
            border = min(x, y, 15 - x, 15 - y)
            if border == 0:
                rgb = (33, 25, 21)  # #211915 borda externa escura
            elif border == 1:
                rgb = (74, 57, 48) if (x < 14 and y < 14) else (48, 37, 31)  # chanfro sutil
            else:
                dx = (x - 7.5) / 5.5
                dy = (y - 7.5) / 5.5
                dist = math.sqrt(dx * dx + dy * dy)
                base = lerp_rgb((87, 69, 58), (58, 45, 38), min(1.0, dist * 0.9))
                # grade discreta estilo filamento/moldura interna
                is_cross = (x in (7, 8) and y in (3, 12)) or (y in (7, 8) and x in (3, 12))
                is_diag = abs(x - y) in (0, 1) and border == 2
                if is_cross or is_diag:
                    base = lerp_rgb(base, (40, 31, 26), 0.55)
                rgb = base
            pixels.append((rgb[0], rgb[1], rgb[2], 255))
    return pixels


def generate_lamp_on() -> list[tuple[int, int, int, int]]:
    pixels: list[tuple[int, int, int, int]] = []
    for y in range(16):
        for x in range(16):
            border = min(x, y, 15 - x, 15 - y)
            dx = (x - 7.5) / 6.5
            dy = (y - 7.5) / 6.5
            dist = math.sqrt(dx * dx + dy * dy)
            if border == 0:
                rgb = (122, 66, 22)  # #7a4216 borda âmbar quente
            elif border == 1:
                rgb = lerp_rgb((232, 156, 50), (190, 108, 28), min(1.0, dist * 0.6))
            else:
                if dist < 0.36:
                    rgb = lerp_rgb((255, 246, 200), (255, 217, 102), dist / 0.36)
                elif dist < 0.78:
                    rgb = lerp_rgb((255, 217, 102), (238, 156, 42), (dist - 0.36) / 0.42)
                else:
                    rgb = lerp_rgb((238, 156, 42), (186, 102, 24), (dist - 0.78) / 0.45)
            pixels.append((rgb[0], rgb[1], rgb[2], 255))
    return pixels


def main() -> None:
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    textures_dir = os.path.join(root, "godot", "textures")
    off_path = os.path.join(textures_dir, "lamp_off.png")
    on_path = os.path.join(textures_dir, "lamp_on.png")
    write_png_rgba(off_path, 16, 16, generate_lamp_off())
    write_png_rgba(on_path, 16, 16, generate_lamp_on())
    print(f"Gerado: {off_path}")
    print(f"Gerado: {on_path}")


if __name__ == "__main__":
    main()
