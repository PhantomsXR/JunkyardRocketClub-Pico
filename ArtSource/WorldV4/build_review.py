"""Arrange unretouched approved mockups and Unity captures for visual comparison."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
REVIEW = ROOT / "Design/WorldAndUIV4"
DESIGN = ROOT / "Design/PC-Mobile-UIUX-v2/screens"
for mode in ("pc", "mobile"):
    states = ("workshop", "place", "prepare", "flight", "result", "library")
    height = 360 if mode == "pc" else 296
    canvas = Image.new("RGB", (1280, len(states) * (height + 26)), (20, 31, 36))
    draw = ImageDraw.Draw(canvas)
    for row, state in enumerate(states):
        y = row * (height + 26)
        for col, path in enumerate((DESIGN / f"{mode}-{state}.png", REVIEW / f"ui-{mode}/{state}.png")):
            if not path.exists():
                raise FileNotFoundError(path)
            draw.text((col * 640 + 8, y + 5), f"{state} / {'approved design' if col == 0 else 'Unity Editor'}", fill="white")
            image = Image.open(path).convert("RGB")
            image.thumbnail((640, height), Image.Resampling.LANCZOS)
            canvas.paste(image, (col * 640 + (640 - image.width) // 2, y + 26 + (height - image.height) // 2))
    canvas.save(REVIEW / f"comparison-{mode}.jpg", quality=92)

for mode in ("pc", "mobile"):
    folder = REVIEW / f"world-{mode}"
    names = [f"follow-{height}-yaw-{yaw}" for height in (25, 130, 500, 1000) for yaw in (0, 120, 240)] + ["overhead", "sky-zenith"]
    canvas = Image.new("RGB", (960, 1010), (20, 31, 36))
    draw = ImageDraw.Draw(canvas)
    for i, name in enumerate(names):
        x, y = i % 3 * 320, i // 3 * 202
        canvas.paste(Image.open(folder / f"{name}.png").resize((320, 180), Image.Resampling.LANCZOS), (x, y + 22))
        draw.text((x + 5, y + 4), name, fill="white")
    canvas.save(folder / "contact-sheet.jpg", quality=92)
