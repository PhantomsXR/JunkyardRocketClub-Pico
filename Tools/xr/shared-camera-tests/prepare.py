#!/usr/bin/env python3
"""Build the extended replay used by SharedCameraTests from the fixed camera fixtures."""
import argparse
from pathlib import Path
import shutil
import subprocess
import sys

import cv2


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    output = args.output.resolve()
    source = output / "short"
    output.mkdir(parents=True, exist_ok=True)
    generator = Path(__file__).resolve().parents[1] / "fixed-camera-tests" / "fixtures.py"
    subprocess.run([sys.executable, str(generator), str(source)], check=True)
    shutil.copy2(source / "intrinsics.json", output / "intrinsics.json")
    for orientation in ("horizontal", "vertical"):
        capture = cv2.VideoCapture(str(source / f"{orientation}.avi"))
        writer = cv2.VideoWriter(str(output / f"{orientation}.avi"),
                                 cv2.VideoWriter_fourcc(*"MJPG"), 30, (960, 540))
        try:
            if not writer.isOpened():
                raise RuntimeError("Could not open the extended video fixture")
            for frame_number, repeats in ((0, 180), (36, 90), (60, 360)):
                capture.set(cv2.CAP_PROP_POS_FRAMES, frame_number)
                ok, frame = capture.read()
                if not ok:
                    raise RuntimeError(f"Missing {orientation} frame {frame_number}")
                for _ in range(repeats):
                    writer.write(frame)
        finally:
            writer.release()
            capture.release()
        shutil.copy2(source / f"{orientation}-expected.json", output / f"{orientation}-expected.json")


if __name__ == "__main__":
    main()
