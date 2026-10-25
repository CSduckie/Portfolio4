"""Encode existing Unity captures; run after all three recordings have finished.

Input: Son/, SchoolBoy/, Father/, each containing frame_0000.png onward.
Output: three 20 fps GIFs, a 3-column / 4-row contact sheet, and summary JSON.
Only palette quantization is applied to GIF pixels. Source PNGs are never changed.
"""

from __future__ import annotations

import json
import re
from pathlib import Path

from PIL import Image, ImageChops


ROOT = Path(__file__).resolve().parent
ACTORS = ("Son", "SchoolBoy", "Father")
FRAME_SIZE = (640, 400)
FPS = 20
FRAME_MS = 1000 // FPS
PALETTE_SAMPLES_PER_ACTOR = 12
FRAME_NAME = re.compile(r"frame_(\d{4,})\.png\Z")


def sample_indices(count: int, samples: int) -> list[int]:
    if samples == 1:
        return [0]
    return [round(index * (count - 1) / (samples - 1)) for index in range(samples)]


def read_frame(path: Path) -> Image.Image:
    with Image.open(path) as source:
        source.load()
        if source.size != FRAME_SIZE:
            raise ValueError(f"{path.name}: expected {FRAME_SIZE}, got {source.size}")
        if "A" in source.getbands() and source.getchannel("A").getextrema() != (255, 255):
            raise ValueError(f"{path}: nonopaque capture; refusing to composite it")
        return source.convert("RGB")


def discover_frames(actor: str) -> list[Path]:
    folder = ROOT / actor
    numbered = []
    for path in folder.glob("frame_*.png"):
        match = FRAME_NAME.fullmatch(path.name)
        if match is None:
            raise ValueError(f"Unexpected capture filename: {path}")
        numbered.append((int(match.group(1)), path))
    numbered.sort(key=lambda item: item[0])
    numbers = [number for number, _ in numbered]
    if len(numbers) < 4 or numbers != list(range(len(numbers))):
        raise ValueError(
            f"{actor}: need at least four consecutive frames starting at 0000; "
            f"found {len(numbers)} files. Finish recording before encoding."
        )
    return [path for _, path in numbered]


def shared_palette(series: dict[str, list[Path]]) -> Image.Image:
    # These thumbnails are only a palette-training sample, never output frames.
    samples = []
    try:
        for actor in ACTORS:
            frames = series[actor]
            for index in sorted(set(sample_indices(len(frames), PALETTE_SAMPLES_PER_ACTOR))):
                with read_frame(frames[index]) as frame:
                    samples.append(frame.resize((320, 200), Image.Resampling.NEAREST))
        columns = 6
        rows = (len(samples) + columns - 1) // columns
        atlas = Image.new("RGB", (columns * 320, rows * 200))
        try:
            for index, sample in enumerate(samples):
                atlas.paste(sample, ((index % columns) * 320, (index // columns) * 200))
            trained = atlas.quantize(colors=256, method=Image.Quantize.MEDIANCUT,
                                     dither=Image.Dither.NONE)
            try:
                palette = Image.new("P", (1, 1))
                colors = trained.getpalette()
                palette.putpalette((colors + [0] * 768)[:768])
                return palette
            finally:
                trained.close()
        finally:
            atlas.close()
    finally:
        for sample in samples:
            sample.close()


def frame_difference(previous: Image.Image, current: Image.Image) -> dict:
    difference = ImageChops.difference(previous, current)
    channels = difference.split()
    rg = ImageChops.lighter(channels[0], channels[1])
    maximum = ImageChops.lighter(rg, channels[2])
    try:
        histogram = maximum.histogram()
        pixel_count = current.width * current.height
        changed = pixel_count - histogram[0]
        bounds = maximum.getbbox()
        return {
            "changed_pixels": changed,
            "changed_fraction": round(changed / pixel_count, 8),
            "mean_max_channel_delta": round(
                sum(level * count for level, count in enumerate(histogram)) / pixel_count, 6
            ),
            "difference_bbox": list(bounds) if bounds is not None else None,
        }
    finally:
        maximum.close()
        rg.close()
        for channel in channels:
            channel.close()
        difference.close()


def inspect_encoded(path: Path, expected_ms: int) -> dict:
    with Image.open(path) as encoded:
        count = encoded.n_frames
        durations = []
        for index in range(count):
            encoded.seek(index)
            if encoded.size != FRAME_SIZE:
                raise ValueError(f"{path.name}: encoded canvas size changed")
            durations.append(encoded.info.get("duration", 0))
        total_ms = sum(durations)
        if total_ms != expected_ms:
            raise ValueError(f"{path.name}: duration {total_ms}ms != {expected_ms}ms")
        encoded.seek(0)
        if encoded.info.get("loop") != 0:
            raise ValueError(f"{path.name}: loop is not infinite")
        return {
            "nframes": count,
            "duration_ms": total_ms,
            "duration_seconds": total_ms / 1000,
            "encoded_frame_durations_ms": durations,
            "filebytes": path.stat().st_size,
        }


def encode_actor(actor: str, paths: list[Path], palette: Image.Image) -> dict:
    frames = []
    differences = []
    previous = None
    longest_unchanged_run = 1
    unchanged_run = 1
    try:
        for index, path in enumerate(paths):
            current = read_frame(path)
            if previous is not None:
                metrics = frame_difference(previous, current)
                metrics["from_frame"] = index - 1
                metrics["to_frame"] = index
                differences.append(metrics)
                unchanged_run = unchanged_run + 1 if metrics["changed_pixels"] == 0 else 1
                longest_unchanged_run = max(longest_unchanged_run, unchanged_run)
                previous.close()
            previous = current
            frames.append(current.quantize(palette=palette, dither=Image.Dither.NONE))
        destination = ROOT / f"{actor}_Runtime.gif"
        frames[0].save(
            destination, format="GIF", save_all=True, append_images=frames[1:],
            duration=FRAME_MS, loop=0, disposal=1, optimize=False,
            palette=bytes(palette.getpalette()), include_color_table=False,
        )
        encoded = inspect_encoded(destination, len(paths) * FRAME_MS)
        changed_pairs = sum(item["changed_pixels"] > 0 for item in differences)
        result = {
            "actor": actor,
            "source_folder": actor,
            "gif": destination.name,
            "source_nframes": len(paths),
            "source_first_frame": paths[0].name,
            "source_last_frame": paths[-1].name,
            "fps": FPS,
            **encoded,
            "frame_difference_detection": {
                "domain": "Original full RGB PNG frames, before GIF quantization",
                "consecutive_pairs": len(differences),
                "changed_pairs": changed_pairs,
                "identical_pairs": len(differences) - changed_pairs,
                "longest_identical_frame_run": longest_unchanged_run,
                "all_source_frames_identical": changed_pairs == 0,
                "max_changed_fraction": max(item["changed_fraction"] for item in differences),
                "pairs": differences,
            },
        }
        print(f"{actor}: {len(paths)} source frames -> {encoded['nframes']} GIF frames, "
              f"{encoded['duration_seconds']:.2f}s, {encoded['filebytes']:,} bytes, "
              f"{changed_pairs}/{len(differences)} changing pairs", flush=True)
        return result
    finally:
        if previous is not None:
            previous.close()
        for frame in frames:
            frame.close()


def contact_sheet(series: dict[str, list[Path]]) -> dict:
    sheet = Image.new("RGB", (FRAME_SIZE[0] * 3, FRAME_SIZE[1] * 4))
    cells = []
    try:
        for column, actor in enumerate(ACTORS):
            paths = series[actor]
            for row, index in enumerate(sample_indices(len(paths), 4)):
                with read_frame(paths[index]) as frame:
                    sheet.paste(frame, (column * FRAME_SIZE[0], row * FRAME_SIZE[1]))
                cells.append({"column": column, "row": row, "actor": actor,
                              "source_frame": paths[index].name,
                              "source_frame_index": index, "time_seconds": index / FPS})
        destination = ROOT / "Character_Runtime_ContactSheet.png"
        sheet.save(destination)
        return {"file": destination.name, "columns": list(ACTORS), "rows": 4,
                "size": list(sheet.size), "filebytes": destination.stat().st_size, "cells": cells}
    finally:
        sheet.close()


def main() -> None:
    series = {actor: discover_frames(actor) for actor in ACTORS}
    palette = shared_palette(series)
    try:
        results = [encode_actor(actor, series[actor], palette) for actor in ACTORS]
    finally:
        palette.close()
    summary = {
        "fps": FPS,
        "source_frame_size": list(FRAME_SIZE),
        "global_palette_colors": 256,
        "palette_scope": "One shared global palette across all three GIFs",
        "dither": "none",
        "loop": 0,
        "notes": [
            "No interpolation, generated frames, overlays, crops, or source PNG modifications.",
            "Pillow may combine consecutive identical quantized frames and preserve their total duration.",
            "Source-frame differences establish visible pixel change, not an independent animation-behavior test.",
        ],
        "actors": results,
        "contact_sheet": contact_sheet(series),
    }
    destination = ROOT / "Character_Runtime_Gif_Summary.json"
    destination.write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Summary: {destination}", flush=True)


if __name__ == "__main__":
    main()
