#!/usr/bin/env python3
"""Turns the frames written by Frames.exe into the README's pictures.

    draw.py <frames file> <output folder>

Each LED becomes a round light on a dark board. A picture whose frames are all the
same is saved as a PNG, any other as a looping GIF. Needs Pillow.
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

STRIP_CELL = 24      # pixels per LED on a strip
PANEL_PIXELS = 240   # the longer side of a panel picture, when its LEDs fit the limits below
PANEL_CELL = (10, 24)  # smallest and largest pixels per LED on a panel
MARGIN = 8
BOARD = (16, 16, 18)
DARK_LED = (38, 38, 42)
SMOOTH = 3           # drawn this many times larger, then scaled down


def read(path):
    """Yields (name, width, height, frame_ms, frames); a frame is a list of (r, g, b)."""
    lines = Path(path).read_text().split("\n")
    at = 0
    while at < len(lines):
        if not lines[at].startswith("picture "):
            at += 1
            continue
        _, name, width, height, frame_ms, count = lines[at].split()
        frames = []
        for line in lines[at + 1:at + 1 + int(count)]:
            raw = bytes.fromhex(line.strip())
            frames.append([tuple(raw[i:i + 3]) for i in range(0, len(raw), 3)])
        yield name, int(width), int(height), int(frame_ms), frames
        at += 1 + int(count)


def shown(color):
    """LEDs look brighter than their numbers: lift dim colours, keep dark ones as an unlit LED."""
    if max(color) == 0:
        return DARK_LED
    return tuple(int(255 * (c / 255) ** 0.6) for c in color)


def draw(frame, width, height):
    rows = max(1, height)
    cell = STRIP_CELL if height == 0 else min(PANEL_CELL[1], max(PANEL_CELL[0], PANEL_PIXELS // max(width, height)))
    big = cell * SMOOTH
    image = Image.new("RGB", ((width * cell + 2 * MARGIN) * SMOOTH, (rows * cell + 2 * MARGIN) * SMOOTH), BOARD)
    pen = ImageDraw.Draw(image)
    gap = big // 8
    for index, color in enumerate(frame):
        x = MARGIN * SMOOTH + (index % width) * big
        y = MARGIN * SMOOTH + (index // width) * big
        pen.rounded_rectangle([x + gap, y + gap, x + big - gap, y + big - gap], radius=big // 4, fill=shown(color))
    return image.resize((image.width // SMOOTH, image.height // SMOOTH), Image.LANCZOS)


def save(name, width, height, frame_ms, frames, folder):
    for old in folder.glob(name + ".*"):
        old.unlink()
    if all(frame == frames[0] for frame in frames):
        target = folder / (name + ".png")
        draw(frames[0], width, height).save(target, optimize=True)
        return target

    # Frames that repeat become one longer frame: smaller files, same picture.
    images, durations = [], []
    for index, frame in enumerate(frames):
        if index > 0 and frame == frames[index - 1]:
            durations[-1] += frame_ms
        else:
            images.append(draw(frame, width, height))
            durations.append(frame_ms)
    target = folder / (name + ".gif")
    images[0].save(target, save_all=True, append_images=images[1:], duration=durations, loop=0, optimize=True)
    return target


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    folder = Path(sys.argv[2])
    folder.mkdir(parents=True, exist_ok=True)
    for name, width, height, frame_ms, frames in read(sys.argv[1]):
        target = save(name, width, height, frame_ms, frames, folder)
        print("  %s (%d kB)" % (target, (target.stat().st_size + 512) // 1024))


if __name__ == "__main__":
    main()
