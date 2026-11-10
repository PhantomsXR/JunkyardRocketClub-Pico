#!/usr/bin/env swift
// macOS, no third-party dependencies.
// Run from any directory: swift /path/to/Tools/split_scene_elements.swift
// Edit split_scene_elements.json to adjust the individual crop rectangles.
import AppKit
import Foundation

struct SheetConfig: Decodable {
    let source: String
    let output: String
    let referenceSize: [Int]
    let views: [String]
    let groups: [AssetGroup]
}

struct AssetGroup: Decodable {
    let id: String
    let name: String
    // Pixel edges [left, top, right, bottom]; right/bottom are exclusive.
    let boxes: [[Int]]
}

struct SplitError: LocalizedError {
    let message: String
    var errorDescription: String? { message }
}

func fail(_ message: String) throws -> Never { throw SplitError(message: message) }

let toolsDirectory = URL(fileURLWithPath: #filePath).standardizedFileURL.deletingLastPathComponent()
let projectRoot = toolsDirectory.deletingLastPathComponent()

func projectURL(_ path: String) -> URL {
    if path.hasPrefix("/") { return URL(fileURLWithPath: path).standardizedFileURL }
    return projectRoot.appendingPathComponent(path).standardizedFileURL
}

struct CropJob {
    let group: AssetGroup
    let view: String
    let rect: CGRect
    let output: URL
}

func run() throws {
    var configURL = toolsDirectory.appendingPathComponent("split_scene_elements.json")
    var inputOverride: String?
    var outputOverride: String?
    var overwrite = false
    var checkOnly = false
    let args = Array(CommandLine.arguments.dropFirst())
    var index = 0
    while index < args.count {
        let arg = args[index]
        if ["--config", "--input", "--output"].contains(arg) {
            index += 1
            guard index < args.count else { try fail("Missing value for \(arg)") }
            switch arg {
            case "--config": configURL = projectURL(args[index])
            case "--input": inputOverride = args[index]
            default: outputOverride = args[index]
            }
        } else if arg == "--overwrite" {
            overwrite = true
        } else if arg == "--check-only" {
            checkOnly = true
        } else if arg == "--help" || arg == "-h" {
            print("""
            Usage: swift Tools/split_scene_elements.swift [options]
              --input PATH     Override source image
              --output PATH    Override output folder
              --config PATH    Override crop configuration
              --overwrite      Replace this script's existing output files
              --check-only     Validate configuration and paths without writing
            Relative paths resolve against the project root, not the working directory.
            Defaults produce 12 folders, each with front/back/left/right/top.png,
            plus overview.png and manifest.json. Original image is preserved.
            """)
            return
        } else {
            try fail("Unknown option: \(arg). Use --help.")
        }
        index += 1
    }

    let config = try JSONDecoder().decode(SheetConfig.self, from: Data(contentsOf: configURL))
    let expectedViews = ["front", "back", "left", "right", "top"]
    guard config.views == expectedViews else { try fail("View order must be front/back/left/right/top.") }
    guard config.referenceSize.count == 2, config.referenceSize.allSatisfy({ $0 > 0 }), !config.groups.isEmpty else {
        try fail("Invalid referenceSize or empty groups.")
    }
    let input = projectURL(inputOverride ?? config.source)
    let output = projectURL(outputOverride ?? config.output)
    let sourceData = try Data(contentsOf: input)
    guard let bitmap = NSBitmapImageRep(data: sourceData), let image = bitmap.cgImage else {
        try fail("Cannot decode input image: \(input.path)")
    }
    let sx = Double(image.width) / Double(config.referenceSize[0])
    let sy = Double(image.height) / Double(config.referenceSize[1])
    guard abs(sx / sy - 1) < 0.01 else {
        try fail("Source aspect ratio differs from the configured sheet. Update referenceSize and boxes first.")
    }

    var jobs: [CropJob] = []
    var groupIDs = Set<String>()
    for group in config.groups {
        guard groupIDs.insert(group.id).inserted, !group.id.isEmpty, !group.name.isEmpty,
              !group.id.contains("/"), !group.name.contains("/"),
              group.id != ".", group.id != "..", group.boxes.count == 5 else {
            try fail("Invalid or duplicate group: \(group.id)")
        }
        for (view, edges) in zip(config.views, group.boxes) {
            guard edges.count == 4, edges[0] >= 0, edges[1] >= 0,
                  edges[2] > edges[0], edges[3] > edges[1],
                  edges[2] <= config.referenceSize[0], edges[3] <= config.referenceSize[1] else {
                try fail("Invalid crop: \(group.name)/\(view)")
            }
            let left = Int((Double(edges[0]) * sx).rounded())
            let top = Int((Double(edges[1]) * sy).rounded())
            let right = Int((Double(edges[2]) * sx).rounded())
            let bottom = Int((Double(edges[3]) * sy).rounded())
            let rect = CGRect(x: left, y: top, width: right - left, height: bottom - top)
            guard rect.width >= 1, rect.height >= 1 else { try fail("Crop too small: \(view)") }
            let file = output.appendingPathComponent("\(group.id)_\(group.name)")
                .appendingPathComponent("\(view).png")
            guard file.standardizedFileURL != input else { try fail("Output would overwrite the input image.") }
            jobs.append(CropJob(group: group, view: view, rect: rect, output: file))
        }
    }
    for a in jobs.indices {
        for b in jobs.indices where b > a {
            let intersection = jobs[a].rect.intersection(jobs[b].rect)
            guard intersection.isNull || intersection.width <= 0 || intersection.height <= 0 else {
                try fail("Overlapping crop boxes: \(jobs[a].group.name)/\(jobs[a].view) and \(jobs[b].group.name)/\(jobs[b].view)")
            }
        }
    }
    let overviewURL = output.appendingPathComponent("overview.png")
    let manifestURL = output.appendingPathComponent("manifest.json")
    let destinations = jobs.map(\.output) + [overviewURL, manifestURL]
    if !overwrite, let existing = destinations.first(where: { FileManager.default.fileExists(atPath: $0.path) }) {
        try fail("Output already exists: \(existing.path). Choose --output or explicitly use --overwrite.")
    }
    print("Validated \(config.groups.count) groups × 5 views = \(jobs.count) crops (\(image.width)×\(image.height)).")
    if checkOnly { return }

    var records: [[String: Any]] = []
    var crops: [CGImage] = []
    for job in jobs {
        guard let crop = image.cropping(to: job.rect),
              let png = NSBitmapImageRep(cgImage: crop).representation(using: .png, properties: [:]) else {
            try fail("Failed to crop \(job.group.name)/\(job.view)")
        }
        try FileManager.default.createDirectory(at: job.output.deletingLastPathComponent(), withIntermediateDirectories: true)
        try png.write(to: job.output)
        crops.append(crop)
        records.append([
            "group": job.group.id, "name": job.group.name, "view": job.view,
            "file": "\(job.group.id)_\(job.group.name)/\(job.view).png",
            "sourceBox": [Int(job.rect.minX), Int(job.rect.minY), Int(job.rect.maxX), Int(job.rect.maxY)],
            "size": [crop.width, crop.height]
        ])
    }

    // Labeled review sheet only; the 60 original-resolution crops contain no added text.
    let previewWidth = 1280
    let rowHeight = 160
    let headerHeight = 72
    let previewHeight = headerHeight + config.groups.count * rowHeight
    guard let preview = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: previewWidth,
        pixelsHigh: previewHeight, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true,
        isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0),
        let graphics = NSGraphicsContext(bitmapImageRep: preview) else { try fail("Cannot create overview.") }
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = graphics
    NSColor.white.setFill()
    NSRect(x: 0, y: 0, width: previewWidth, height: previewHeight).fill()
    func label(_ text: String, x: Double, yFromTop: Double, size: Double) {
        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: size), .foregroundColor: NSColor.darkGray
        ]
        (text as NSString).draw(at: NSPoint(x: x, y: Double(previewHeight) - yFromTop - size - 4), withAttributes: attrs)
    }
    let columnWidth = 210.0
    let contentX = 210.0
    for (column, name) in ["前 / front", "后 / back", "左 / left", "右 / right", "顶 / top"].enumerated() {
        label(name, x: contentX + Double(column) * columnWidth + 35, yFromTop: 22, size: 20)
    }
    for (row, group) in config.groups.enumerated() {
        let y = Double(headerHeight + row * rowHeight)
        label("\(group.id)  \(group.name)", x: 18, yFromTop: y + 62, size: 19)
        for column in 0..<5 {
            let crop = crops[row * 5 + column]
            let scale = min(190.0 / Double(crop.width), 140.0 / Double(crop.height))
            let width = Double(crop.width) * scale
            let height = Double(crop.height) * scale
            let rect = NSRect(x: contentX + Double(column) * columnWidth + (columnWidth - width) / 2,
                y: Double(previewHeight) - y - (Double(rowHeight) + height) / 2,
                width: width, height: height)
            NSImage(cgImage: crop, size: NSSize(width: crop.width, height: crop.height)).draw(in: rect)
        }
    }
    NSGraphicsContext.restoreGraphicsState()
    guard let previewPNG = preview.representation(using: .png, properties: [:]) else { try fail("Cannot encode overview.") }
    try previewPNG.write(to: overviewURL)
    let manifest: [String: Any] = [
        "source": input.path, "sourceSize": [image.width, image.height], "config": configURL.path,
        "cropOrigin": "top-left; right and bottom edges exclusive", "views": config.views,
        "groupCount": config.groups.count, "imageCount": jobs.count,
        "background": "Original background preserved; no upscaling or background removal.",
        "note": "Direction names follow the source sheet; this script does not reconstruct or correct 3D geometry.",
        "images": records
    ]
    try JSONSerialization.data(withJSONObject: manifest, options: [.prettyPrinted, .sortedKeys])
        .write(to: manifestURL)
    print("Saved \(jobs.count) PNGs, overview.png and manifest.json to:\n\(output.path)")
}

do { try run() } catch {
    FileHandle.standardError.write(Data("Error: \(error.localizedDescription)\n".utf8))
    exit(1)
}
