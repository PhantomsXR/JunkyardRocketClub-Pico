#!/usr/bin/env python3
"""Fixed-camera AprilTag sample. Frames and their poses share one localhost message."""
import argparse
from collections import deque
import json
import math
import socket
import struct
import sys
import time
from pathlib import Path

import cv2
import numpy as np

FAMILY = "tag36h11"
PORT = 17896
MAX_REPROJECTION = 2.0
DETECTOR_DICTIONARY = cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_APRILTAG_36h11)


def detector():
    settings = cv2.aruco.DetectorParameters()
    settings.cornerRefinementMethod = cv2.aruco.CORNER_REFINE_SUBPIX
    return cv2.aruco.ArucoDetector(DETECTOR_DICTIONARY, settings)


def marker_points(size):
    half = size / 2
    # IPPE_SQUARE expects canonical top left, top right, bottom right, bottom left.
    return np.array([[-half, half, 0], [half, half, 0],
                     [half, -half, 0], [-half, -half, 0]], dtype=np.float64)


def rms_distance(left, right):
    return float(np.sqrt(np.mean(np.sum((left - right) ** 2, axis=-1))))


def projection(points, rotation, translation, intrinsics):
    return cv2.projectPoints(points, rotation, translation, intrinsics, None)[0].reshape(-1, 2)


def pose_difference_degrees(left, right):
    delta, _ = cv2.Rodrigues(left @ right.T)
    return float(np.rad2deg(np.linalg.norm(delta)))


def estimate_pose(points, corners, intrinsics):
    if min(np.linalg.norm(corners - np.roll(corners, 1, axis=0), axis=1)) < 24:
        return None
    count, rotations, translations, _ = cv2.solvePnPGeneric(
        points, corners, intrinsics, None, flags=cv2.SOLVEPNP_IPPE_SQUARE
    )
    candidates = []
    for index in range(count):
        rotation, translation = rotations[index], translations[index]
        matrix, _ = cv2.Rodrigues(rotation)
        if np.any((points @ matrix.T + translation.ravel())[:, 2] <= 0):
            continue
        # The camera must be in front of the tag's printed face.
        if (-matrix.T @ translation).ravel()[2] <= 0:
            continue
        error = rms_distance(projection(points, rotation, translation, intrinsics), corners)
        if math.isfinite(error):
            candidates.append((error, rotation, translation, matrix))
    candidates.sort(key=lambda candidate: candidate[0])
    if not candidates or candidates[0][0] > MAX_REPROJECTION:
        return None
    best = candidates[0]
    if len(candidates) > 1:
        other = candidates[1]
        if other[0] - best[0] < .15 and pose_difference_degrees(best[3], other[3]) > 3:
            return None  # The planar pose is ambiguous at this viewing angle.
    return best


def camera_in_unity_marker(rotation, translation):
    # Object basis: right, printed top, outward. OpenCV camera: right, down, forward.
    # Unity marker: right, outward, printed top. Unity camera: right, up, forward.
    object_from_marker = np.array([[1, 0, 0], [0, 0, 1], [0, 1, 0]], dtype=float)
    camera_basis = np.diag([1, -1, 1])
    camera_from_marker = camera_basis @ rotation @ object_from_marker
    marker_from_camera = camera_from_marker.T
    position = -marker_from_camera @ camera_basis @ translation.ravel()
    return {
        "position": vector(position),
        "forward": vector(marker_from_camera[:, 2]),
        "up": vector(marker_from_camera[:, 1]),
    }


def vector(values):
    return dict(zip(("x", "y", "z"), (float(value) for value in values)))


class FixedRegistration:
    def __init__(self, size, tag_id, intrinsics):
        self.points = marker_points(size)
        self.tag_id = tag_id
        self.intrinsics = intrinsics
        self.detector = detector()
        self.samples = deque(maxlen=60)
        self.locked = None
        self.moved_frames = 0

    def observe(self, frame, timestamp):
        corners, ids, _ = self.detector.detectMarkers(cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY))
        matches = [] if ids is None else [corners[i].reshape(4, 2) for i, tag in enumerate(ids.ravel())
                                         if tag == self.tag_id]
        if len(matches) != 1:
            self.samples.clear()
            self.moved_frames = 0
            return "ambiguous_tag" if matches else "tag_hidden"

        if self.locked is not None:
            _, rotation, translation, _ = self.locked
            displacement = rms_distance(
                projection(self.points, rotation, translation, self.intrinsics), matches[0]
            )
            self.moved_frames = self.moved_frames + 1 if displacement > 6 else 0
            if self.moved_frames < 3:
                return "locked"
            self.locked = None
            self.samples.clear()
            self.moved_frames = 0
            return "registration_moved"

        candidate = estimate_pose(self.points, matches[0], self.intrinsics)
        if candidate is None:
            self.samples.clear()
            return "pose_uncertain"

        if self.samples and rms_distance(matches[0], self.samples[0][1]) > 3:
            self.samples.clear()
        self.samples.append((timestamp, matches[0]))
        if len(self.samples) >= 5 and timestamp - self.samples[0][0] >= .25:
            steady_corners = np.asarray([corners for _, corners in self.samples]).mean(axis=0)
            self.locked = estimate_pose(self.points, steady_corners, self.intrinsics)
            self.samples.clear()
            if self.locked is not None:
                return "locked"
        return "acquiring"

    def metadata(self, timestamp, status, width, height, size):
        k = self.intrinsics
        result = dict(
            version=1, timestamp=timestamp, status=status, valid=self.locked is not None,
            markerId=f"{FAMILY}:{self.tag_id}", markerSizeMetres=size,
            width=width, height=height, fx=k[0, 0], fy=k[1, 1], cx=k[0, 2], cy=k[1, 2]
        )
        if self.locked is not None:
            error, _, translation, matrix = self.locked
            result.update(camera_in_unity_marker(matrix, translation))
            result["reprojectionPixels"] = error
        return result


def open_camera(index, width, height, fps):
    camera = cv2.VideoCapture(index, cv2.CAP_AVFOUNDATION if sys.platform == "darwin" else cv2.CAP_ANY)
    if not camera.isOpened():
        camera.release()
        raise RuntimeError(f"Could not open camera {index}. Check connection and OS camera permission.")
    camera.set(cv2.CAP_PROP_FRAME_WIDTH, width)
    camera.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
    camera.set(cv2.CAP_PROP_FPS, fps)
    return camera


def capture_calibration(args):
    camera = open_camera(args.camera, args.width, args.height, args.fps)
    args.directory.mkdir(parents=True, exist_ok=True)
    window = "Chessboard capture: Space saves / Q quits"
    pattern = (args.cols, args.rows)
    try:
        while True:
            ok, frame = camera.read()
            if not ok:
                raise RuntimeError("Camera stopped returning frames")
            found, corners = chessboard(frame, pattern)
            preview = frame.copy()
            if found:
                cv2.drawChessboardCorners(preview, pattern, corners, True)
            cv2.imshow(window, preview)
            key = cv2.waitKey(1) & 0xFF
            if key in (ord("q"), 27):
                return
            if key == 32 and found:
                destination = args.directory / f"calibration-{time.time_ns()}.png"
                if not cv2.imwrite(str(destination), frame):
                    raise RuntimeError(f"Could not save {destination}")
                print(destination, flush=True)
    finally:
        camera.release()
        cv2.destroyAllWindows()


def chessboard(frame, pattern):
    grey = cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY)
    found, corners = cv2.findChessboardCorners(grey, pattern)
    if found:
        criteria = (cv2.TERM_CRITERIA_EPS | cv2.TERM_CRITERIA_MAX_ITER, 40, .001)
        corners = cv2.cornerSubPix(grey, corners, (7, 7), (-1, -1), criteria)
    return found, corners


def calibrate(args):
    objects, detections = [], []
    object_points = np.zeros((args.cols * args.rows, 3), np.float32)
    object_points[:, :2] = np.mgrid[0:args.cols, 0:args.rows].T.reshape(-1, 2) * (args.square_mm / 1000)
    size = None
    for filename in args.images:
        frame = cv2.imread(str(filename))
        if frame is None:
            raise ValueError(f"Cannot read {filename}")
        dimensions = (frame.shape[1], frame.shape[0])
        if size is not None and dimensions != size:
            raise ValueError("Calibration photos must all have the same resolution")
        size = dimensions
        found, corners = chessboard(frame, (args.cols, args.rows))
        if found:
            objects.append(object_points)
            detections.append(corners)
        else:
            print(f"Chessboard not found: {filename}", file=sys.stderr)
    if len(detections) < 10:
        raise ValueError("Use at least 10 successful chessboard views at different angles and positions")
    error, matrix, distortion, _, _ = cv2.calibrateCamera(objects, detections, size, None, None)
    if not math.isfinite(error) or error > 1:
        raise ValueError(f"Calibration RMS error is {error:.3f} px. Capture sharper, more varied views.")
    args.output.write_text(json.dumps(dict(width=size[0], height=size[1], intrinsics=matrix.tolist(),
                                          distortion=distortion.ravel().tolist(),
                                          calibrationRmsPixels=error), indent=2) + "\n")
    print(f"{args.output}: {len(detections)} views, {error:.3f} px RMS")


def load_camera_model(path):
    model = json.loads(path.read_text())
    width, height = model["width"], model["height"]
    k, distortion = np.array(model["intrinsics"], np.float64), np.array(model["distortion"], np.float64)
    if (not isinstance(width, int) or not isinstance(height, int) or not 1 <= width <= 4096 or not 1 <= height <= 4096
            or k.shape != (3, 3) or not np.all(np.isfinite(k)) or k[0, 0] <= 0 or k[1, 1] <= 0
            or not np.allclose(k[2], [0, 0, 1]) or distortion.size not in (4, 5, 8, 12, 14)
            or not np.all(np.isfinite(distortion))):
        raise ValueError("Invalid camera model")
    return width, height, k, distortion


def send_frame(connection, metadata, bgr_frame):
    ok, encoded = cv2.imencode(".jpg", bgr_frame, [cv2.IMWRITE_JPEG_QUALITY, 88])
    if not ok or encoded.nbytes > 8 * 1024 * 1024:
        raise RuntimeError("Could not encode the camera frame")
    header = json.dumps(metadata, allow_nan=False, separators=(",", ":")).encode()
    connection.sendall(struct.pack("!II", len(header), encoded.nbytes))
    connection.sendall(header)
    connection.sendall(encoded)


def serve(args):
    width, height, k, distortion = load_camera_model(args.intrinsics)
    # Keep the calibration projection unchanged and rectify the real image to it.
    map_x, map_y = cv2.initUndistortRectifyMap(k, distortion, None, k, (width, height), cv2.CV_16SC2)
    camera = (cv2.VideoCapture(str(args.video)) if args.video else
              open_camera(args.camera, width, height, args.fps))
    try:
        ok, frame = camera.read()
        if not ok:
            raise RuntimeError("Cannot read the first camera frame")
        if frame.shape[1::-1] != (width, height):
            raise RuntimeError(f"Camera returned {frame.shape[1]} × {frame.shape[0]}, calibration requires {width} × {height}")
        with socket.socket() as listener:
            listener.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            listener.bind(("127.0.0.1", args.port))
            listener.listen(1)
            print(f"Fixed camera ready on 127.0.0.1:{args.port}. Start the Unity sample.", flush=True)
            while True:
                connection, _ = listener.accept()
                with connection:
                    connection.settimeout(1)
                    if args.video:
                        camera.set(cv2.CAP_PROP_POS_FRAMES, 0)
                    registration = FixedRegistration(args.tag_mm / 1000, args.tag_id, k)
                    start = time.monotonic()
                    next_frame = start
                    try:
                        while True:
                            ok, frame = camera.read()
                            if not ok:
                                if args.video:
                                    return
                                raise RuntimeError("Camera stopped returning frames")
                            if frame.shape[1::-1] != (width, height):
                                raise RuntimeError("Camera resolution changed; calibrate again")
                            now = time.monotonic()
                            rectified = cv2.remap(frame, map_x, map_y, cv2.INTER_LINEAR)
                            status = registration.observe(rectified, now)
                            send_frame(connection, registration.metadata(now - start, status, width, height,
                                                                        args.tag_mm / 1000), rectified)
                            if args.video:
                                next_frame += 1 / args.fps
                                time.sleep(max(0, next_frame - time.monotonic()))
                    except (BrokenPipeError, ConnectionResetError, TimeoutError):
                        continue
    finally:
        camera.release()


def print_tag(args):
    pixels = cv2.aruco.generateImageMarker(DETECTOR_DICTIONARY, args.tag_id, 8)
    quiet = 1
    size = args.tag_mm * (8 + quiet * 2) / 8
    rects = "\n".join(f'<rect x="{x+quiet}" y="{y+quiet}" width="1" height="1"/>'
                      for y, row in enumerate(pixels) for x, pixel in enumerate(row) if pixel == 0)
    args.output.write_text(
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{size:g}mm" height="{size:g}mm" viewBox="0 0 10 10">\n'
        '<rect width="10" height="10" fill="white"/>\n' + rects + "\n</svg>\n"
    )
    print(f"{args.output}: {args.tag_mm:g} mm detected edge, including one module of white margin outside that edge")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(required=True)
    capture = sub.add_parser("capture")
    capture.set_defaults(run=capture_calibration)
    capture.add_argument("--directory", type=Path, required=True)
    capture.add_argument("--width", type=int, default=1280)
    capture.add_argument("--height", type=int, default=720)
    calibration = sub.add_parser("calibrate")
    calibration.set_defaults(run=calibrate)
    calibration.add_argument("--images", type=Path, nargs="+", required=True)
    calibration.add_argument("--square-mm", type=float, default=25)
    calibration.add_argument("--output", type=Path, default=Path("intrinsics.json"))
    for command in (capture, calibration):
        command.add_argument("--cols", type=int, default=9, help="Number of inner chessboard corners")
        command.add_argument("--rows", type=int, default=6, help="Number of inner chessboard corners")
    stream = sub.add_parser("serve")
    stream.set_defaults(run=serve)
    stream.add_argument("--intrinsics", type=Path, required=True)
    stream.add_argument("--port", type=int, default=PORT)
    stream.add_argument("--video", type=Path, help="Replay a camera recording with the same calibration")
    for command in (capture, stream):
        command.add_argument("--camera", type=int, default=0)
        command.add_argument("--fps", type=int, default=30)
    tag = sub.add_parser("tag")
    tag.set_defaults(run=print_tag)
    tag.add_argument("--output", type=Path, default=Path("AprilTag.svg"))
    for command in (stream, tag):
        command.add_argument("--tag-mm", type=float, default=80)
        command.add_argument("--tag-id", type=int, default=7)
    args = parser.parse_args()
    try:
        if hasattr(args, "tag_mm") and (not math.isfinite(args.tag_mm) or args.tag_mm <= 0
                                         or not 0 <= args.tag_id < len(DETECTOR_DICTIONARY.bytesList)):
            raise ValueError("Use a positive edge length and an ID in the tag36h11 dictionary")
        if hasattr(args, "fps") and not 1 <= args.fps <= 120:
            raise ValueError("FPS must be between 1 and 120")
        if hasattr(args, "cols") and (args.cols < 3 or args.rows < 3):
            raise ValueError("Use at least 3 × 3 inner chessboard corners")
        if hasattr(args, "square_mm") and (not math.isfinite(args.square_mm) or args.square_mm <= 0):
            raise ValueError("The chessboard square size must be positive")
        args.run(args)
    except (OSError, RuntimeError, ValueError, cv2.error) as error:
        parser.exit(1, f"{error}\n")
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
