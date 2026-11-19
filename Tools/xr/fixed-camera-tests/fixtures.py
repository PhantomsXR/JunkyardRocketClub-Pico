#!/usr/bin/env python3
"""Create RGB fixtures and exercise the sample's registration plus lens calibration."""
import argparse
import importlib.util
import json
from pathlib import Path
from types import SimpleNamespace

import cv2
import numpy as np

ROOT = Path(__file__).resolve().parents[3]
SAMPLE = ROOT / "JunkyardRocketClub/Packages/com.phantomlab.xr-observer/Samples~/FixedCameraAprilTag/Tools/fixed_camera.py"
spec = importlib.util.spec_from_file_location("fixed_camera", SAMPLE)
sample = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sample)

WIDTH, HEIGHT = 960, 540
K = np.array([[835., 0., 466.3], [0., 817., 279.2], [0., 0., 1.]])
DISTORTION = np.array([-.17, .09, .0007, -.0009, -.03])
OBJECT_FROM_MARKER = np.array([[1., 0., 0.], [0., 0., 1.], [0., 1., 0.]])
CHECK_POINTS = np.array([
    [0, .0005, 0], [-.115, .0005, .045], [.115, .0005, -.065], [.084, .028, .05]
])
CORNERS_IMAGE = np.array([[0., 0.], [999., 0.], [999., 999.], [0., 999.]], np.float32)


def normalized(v):
    return v / np.linalg.norm(v)


def camera_pose(position, target=(0, 0, 0)):
    # Independent geometric fixture in the marker's Unity coordinate convention.
    forward = normalized(np.array(target) - position)
    right = normalized(np.cross([0, 0, 1], forward))
    up = np.cross(forward, right)
    camera_from_marker = np.array([right, -up, forward])
    rotation, _ = cv2.Rodrigues(camera_from_marker @ OBJECT_FROM_MARKER)
    return rotation, -camera_from_marker @ position


def pixels(points, pose):
    return sample.projection(np.asarray(points), *pose, K)


def perspective(board, corners, pose, background):
    image = np.full((HEIGHT, WIDTH, 3), background, dtype=np.uint8)
    transform = cv2.getPerspectiveTransform(CORNERS_IMAGE, pixels(corners, pose).astype(np.float32))
    cv2.warpPerspective(board, transform, (WIDTH, HEIGHT), dst=image, flags=cv2.INTER_LINEAR,
                        borderMode=cv2.BORDER_TRANSPARENT)
    return image


def world_pose_for_lens(rotation, position):
    return np.asarray(rotation, dtype=float).reshape(3), np.asarray(position, dtype=float).reshape(3)


def distort_mapper():
    x, y = np.meshgrid(np.arange(WIDTH, dtype=np.float32), np.arange(HEIGHT, dtype=np.float32))
    distorted = np.stack((x, y), axis=-1).reshape(-1, 1, 2)
    return cv2.undistortPoints(distorted, K, DISTORTION, P=K).reshape(HEIGHT, WIDTH, 2)


def calibration_views(out, distortion_map):
    board = np.ones((1000, 1000, 3), np.uint8) * 255
    for y in range(7):
        for x in range(10):
            if (x + y) % 2 == 0:
                board[100 + 100*y:200 + 100*y, 45 + 90*x:45 + 90*(x+1)] = 0
    square = .023
    # The 10 by 7 checker occupies [45,945] x [100,800] on the canvas.
    left, top = -.5 * (10 * square), -.5 * (7 * square)
    x0, y0 = left - 45 * square / 90, top - 100 * square / 100
    x1, y1 = x0 + 999 * square / 90, y0 + 999 * square / 100
    paper = np.array([[x0, y0, 0], [x1, y0, 0], [x1, y1, 0], [x0, y1, 0]])
    rng = np.random.default_rng(4290)
    paths = []
    for i in range(18):
        pose = world_pose_for_lens(rng.uniform([-.6, -.8, -.3], [.6, .8, .3]),
                                   rng.uniform([-.14, -.09, .52], [.14, .09, .8]))
        image = perspective(board, paper, pose, (166, 174, 181))
        path = out / f"chess-{i:02}.png"
        cv2.imwrite(str(path), cv2.remap(image, distortion_map, None, cv2.INTER_LINEAR))
        paths.append(path)
    model = out / "chess-intrinsics.json"
    sample.calibrate(SimpleNamespace(cols=9, rows=6, square_mm=23, images=paths, output=model))
    recovered = json.loads(model.read_text())
    estimated_k = np.array(recovered["intrinsics"])
    focal_error = float(np.max(np.abs(np.diag(estimated_k)[:2] / np.diag(K)[:2] - 1)))
    assert focal_error < .02, focal_error
    return {"rmsPixels": recovered["calibrationRmsPixels"], "maximumRelativeFocalError": focal_error}


def board_view(pose, occluded, tag):
    # Test geometry is computed independently from detectMarkers and solvePnP.
    canvas = np.full((1000, 1000, 3), (207, 219, 224), np.uint8)
    for e in range(40, 1000, 80):
        cv2.line(canvas, (e, 0), (e, 999), (187, 201, 204), 1)
        cv2.line(canvas, (0, e), (999, e), (187, 201, 204), 1)
    # Black detection border is 200 pixels on a 400 mm panel (80 mm at 2.5 px/mm).
    canvas[370:630, 370:630] = 255
    if not occluded:
        canvas[400:600, 400:600] = cv2.cvtColor(tag, cv2.COLOR_GRAY2BGR)
    else:
        canvas[350:650, 350:650] = (104, 120, 146)
    # Edges are at +/-200 mm; the tag edges are at +/-40 mm.
    edge = .2 - .0002
    physical = [[-edge, edge, 0], [edge, edge, 0], [edge, -edge, 0], [-edge, -edge, 0]]
    # Source pixel centres 400..599 straddle the exact physical detection edge.
    image = perspective(canvas, physical, pose, (99, 102, 105))
    targets = pixels(CHECK_POINTS @ OBJECT_FROM_MARKER.T, pose)
    for index in (1, 2):
        cx, cy = np.round(targets[index]).astype(int)
        cv2.circle(image, (cx, cy), 5, (38, 39, 157), 1, cv2.LINE_AA)
    return image, targets


def fixture(out, name, first_position, moved_position, distortion_map, expected_tilt):
    size = .08
    tag = cv2.aruco.generateImageMarker(sample.DETECTOR_DICTIONARY, 7, 200)
    first_pose = camera_pose(np.array(first_position, dtype=float))
    moved_pose = camera_pose(np.array(moved_position, dtype=float), target=(.028, 0, -.01))
    frames = [
        board_view(first_pose, False, tag),
        board_view(first_pose, True, tag),
        board_view(moved_pose, False, tag),
    ]
    raw = [cv2.remap(image, distortion_map, None, cv2.INTER_LINEAR) for image, _ in frames]
    path = out / f"{name}.avi"
    writer = cv2.VideoWriter(str(path), cv2.VideoWriter_fourcc(*"MJPG"), 30, (WIDTH, HEIGHT))
    assert writer.isOpened()
    sequence = [0] * 36 + [1] * 24 + [2] * 45
    for index in sequence:
        writer.write(raw[index])
    writer.release()

    fit = sample.FixedRegistration(size, 7, K)
    map_x, map_y = cv2.initUndistortRectifyMap(K, DISTORTION, None, K, (WIDTH, HEIGHT), cv2.CV_16SC2)
    snapshots, saw_invalid = {}, False
    capture = cv2.VideoCapture(str(path))
    for i, index in enumerate(sequence):
        ok, frame = capture.read()
        assert ok
        image = cv2.remap(frame, map_x, map_y, cv2.INTER_LINEAR)
        state = fit.observe(image, i / 30)
        if state == "registration_moved":
            assert fit.locked is None and index == 2
            saw_invalid = True
        if fit.locked and index not in snapshots and (index != 2 or saw_invalid):
            error, rvec, tvec, _ = fit.locked
            estimate = pixels(CHECK_POINTS @ OBJECT_FROM_MARKER.T, (rvec, tvec))
            max_error = float(np.linalg.norm(estimate - frames[index][1], axis=1).max())
            assert max_error < 3, (name, index, max_error)
            snapshots[index] = {"frame": i, "state": state, "markerRmsPixels": error,
                                "maxCheckPointErrorPixels": max_error}
    capture.release()
    assert len(snapshots) == 3 and saw_invalid
    report = {"orientation": name, "intendedPhysicalMount": expected_tilt, "video": str(path),
              "first": snapshots[0], "occluded": snapshots[1], "relocked": snapshots[2],
              "referencePointsInUnity": CHECK_POINTS.tolist()}
    metadata = dict(width=WIDTH, height=HEIGHT,
                    expectedFirst=[{"x": float(x), "y": float(y)} for x, y in frames[0][1]],
                    expectedMoved=[{"x": float(x), "y": float(y)} for x, y in frames[2][1]])
    (out / f"{name}-expected.json").write_text(json.dumps(metadata))
    return report


def verify_duplicate_id():
    image = np.full((HEIGHT, WIDTH, 3), 255, dtype=np.uint8)
    for x in (190, 580):
        pixels = cv2.aruco.generateImageMarker(sample.DETECTOR_DICTIONARY, 7, 120)
        image[210:330, x:x+120] = cv2.cvtColor(pixels, cv2.COLOR_GRAY2BGR)
    registration = sample.FixedRegistration(.08, 7, K)
    assert registration.observe(image, 0) == "ambiguous_tag" and registration.locked is None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=True)
    (out / "intrinsics.json").write_text(json.dumps(dict(width=WIDTH, height=HEIGHT,
                                                        intrinsics=K.tolist(), distortion=DISTORTION.tolist())))
    mapping = distort_mapper()
    result = {
        "openCv": cv2.__version__,
        "syntheticLens": calibration_views(out, mapping),
        "sameIdAmbiguityRejected": True,
        "scenarios": [
            fixture(out, "horizontal", [.23, .68, -.42], [.145, .73, -.35], mapping, "Plane flat, camera diagonally above"),
            fixture(out, "vertical", [-.28, .69, .11], [-.15, .75, .19], mapping, "Plane upright, camera oblique and slightly above"),
        ],
    }
    verify_duplicate_id()
    (out / "fixture-results.json").write_text(json.dumps(result, indent=2) + "\n")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
