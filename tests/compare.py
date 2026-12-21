"""Score only synthetic test clips produced by tests/Quality.cs. Requires Pillow and FFmpeg."""
from pathlib import Path
import math
import shutil
import subprocess
import sys
from PIL import Image, ImageChops, ImageStat

root = Path(__file__).resolve().parent.parent / ".deps"
folder = root / "quality"
ffmpeg = shutil.which("ffmpeg") or next((root / "verify").rglob("ffmpeg-*.exe"))
panels = [(16, 45, 850, 310), (855, 48, 1266, 300), (0, 320, 1280, 720)]
refs = [Image.open(folder / f"ref{i}.png").convert("L") for i in range(4)]
width, height = refs[0].size
print("case     frames   small-text    thin-lines   changing-text  [PSNR Y dB]")

def score(clip):
    cmd = [str(ffmpeg), "-loglevel", "error", "-i", str(clip), "-map", "0:v:0",
           "-vf", "setpts=N/(10*TB),scale=in_range=tv:out_range=pc,format=gray", "-fps_mode", "passthrough",
           "-f", "rawvideo", "-"]
    errors = [0.0] * len(panels)
    seen = set()
    count = 0
    with subprocess.Popen(cmd, stdout=subprocess.PIPE) as proc:
        while raw := proc.stdout.read(width * height):
            frame = Image.frombytes("L", (width, height), raw)
            if not count and frame.getextrema()[1] < 16:
                continue  # no chart yet
            index = min(3, frame.getpixel((8,8)) // 64)
            seen.add(index)
            delta = ImageChops.difference(frame, refs[index])
            for i, panel in enumerate(panels):
                errors[i] += ImageStat.Stat(delta.crop(panel)).rms[0] ** 2
            count += 1
        if proc.wait() or count < 10 or len(seen) != 4:
            raise ValueError(f"Incomplete capture {clip}")
    scores = [10 * math.log10(255**2 * count / max(1e-8, e)) for e in errors]
    print(f"{clip.stem:10}{count:4}   " + " ".join(f"{s:10.2f}" for s in scores))

for clip in ([folder / (s + ".mp4") for s in sys.argv[1:]] or sorted(folder.glob("*.mp4"))):
    score(clip)
