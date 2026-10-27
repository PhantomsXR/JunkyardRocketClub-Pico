"""Bake the fixed afternoon sky in linear radiance, independently of a display tone mapper.

Single scattering: exponential Rayleigh/Mie density, spherical earth, view/sun optical
depth. This is a small offline lookup, not an implementation of Hillaire's multi-scatter
LUT pipeline. Units are kilometres. References and limitations are in README.md.
"""
from pathlib import Path
import json
import math
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Atmosphere"
OUTPUT.mkdir(parents=True, exist_ok=True)
WIDTH, HEIGHT = 256, 128
R, OUTER = 6360.0, 6440.0
BETA_R = np.array([0.0058, 0.0135, 0.0331])
BETA_M, MIE_G = 0.006, 0.76
SUN_ELEVATION = math.radians(48)
SUN = np.array([0.0, math.sin(SUN_ELEVATION), math.cos(SUN_ELEVATION)])


def exit_distance(position, direction):
    b = np.sum(position * direction, axis=-1)
    return -b + np.sqrt(np.maximum(0, b * b - np.sum(position * position, axis=-1) + OUTER * OUTER))


def bake(altitude):
    azimuth = (np.arange(WIDTH) + 0.5) / WIDTH * math.pi
    elevation_y = ((np.arange(HEIGHT) + 0.5) / HEIGHT) ** 2
    horizontal = np.sqrt(1 - elevation_y ** 2)
    rays = np.stack(np.broadcast_arrays(horizontal[:, None] * np.sin(azimuth), elevation_y[:, None], horizontal[:, None] * np.cos(azimuth)), axis=-1)
    observer = np.array([0.0, R + altitude, 0.0])
    step = exit_distance(observer, rays) / 40
    view_r = np.zeros((HEIGHT, WIDTH))
    view_m = np.zeros_like(view_r)
    integral_r = np.zeros((HEIGHT, WIDTH, 3))
    integral_m = np.zeros_like(integral_r)
    for i in range(40):
        point = observer + rays * ((i + 0.5) * step[..., None])
        height = np.maximum(0, np.linalg.norm(point, axis=-1) - R)
        density_r, density_m = np.exp(-height / 8), np.exp(-height / 1.2)
        sun_step = exit_distance(point, SUN) / 12
        sun_r, sun_m = np.zeros_like(view_r), np.zeros_like(view_r)
        for j in range(12):
            sun_point = point + SUN * ((j + 0.5) * sun_step[..., None])
            h = np.maximum(0, np.linalg.norm(sun_point, axis=-1) - R)
            sun_r += np.exp(-h / 8) * sun_step
            sun_m += np.exp(-h / 1.2) * sun_step
        transmittance = np.exp(-BETA_R * (view_r + density_r * step * 0.5 + sun_r)[..., None]
                               - BETA_M * (view_m + density_m * step * 0.5 + sun_m)[..., None])
        integral_r += transmittance * (density_r * step)[..., None]
        integral_m += transmittance * (density_m * step)[..., None]
        view_r += density_r * step
        view_m += density_m * step
    mu = np.sum(rays * SUN, axis=-1)
    phase_r = 3 / (16 * math.pi) * (1 + mu * mu)
    phase_m = (1 - MIE_G ** 2) / (4 * math.pi * (1 + MIE_G ** 2 - 2 * MIE_G * mu) ** 1.5)
    radiance = 24 * (BETA_R * integral_r * phase_r[..., None] + BETA_M * integral_m * phase_m[..., None])
    # Small art-directed sky fill compensates for the omitted multiple scattering.
    radiance += np.array([0.018, 0.026, 0.035])
    return radiance


def save_hdr(path, radiance):
    # Radiance scanlines run top to bottom; texture V=0 remains the horizon.
    rgb = radiance[::-1]
    peak = np.maximum(np.max(rgb, axis=-1), 1e-30)
    mantissa, exponent = np.frexp(peak)
    scale = mantissa * 256 / peak
    rgbe = np.empty((HEIGHT, WIDTH, 4), dtype=np.uint8)
    rgbe[..., :3] = np.clip(rgb * scale[..., None], 0, 255).astype(np.uint8)
    rgbe[..., 3] = np.clip(exponent + 128, 0, 255).astype(np.uint8)
    with path.open("wb") as file:
        file.write(f"#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y {HEIGHT} +X {WIDTH}\n".encode())
        for row in rgbe:
            file.write(bytes([2, 2, WIDTH >> 8, WIDTH & 255]))
            for channel in range(4):
                for start in range(0, WIDTH, 128):
                    data = row[start:start + 128, channel].tobytes()
                    file.write(bytes([len(data)]))
                    file.write(data)


report = {"model": "single scattering, 40 view / 12 sunlight samples", "units": "km", "size": [WIDTH, HEIGHT], "sunElevationDegrees": 48, "linear": True, "artFill": [0.018, 0.026, 0.035]}
for name, altitude in (("DaylightLow", 0.002), ("DaylightHigh", 1.5)):
    image = bake(altitude)
    save_hdr(OUTPUT / f"{name}.hdr", image)
    report[name] = {"observerMetres": altitude * 1000, "minimum": float(image.min()), "maximum": float(image.max())}
(Path(__file__).parent / "bake-report.json").write_text(json.dumps(report, indent=2) + "\n")
print(json.dumps(report, indent=2))
