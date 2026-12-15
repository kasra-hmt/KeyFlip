import AppKit

let dir = URL(fileURLWithPath: CommandLine.arguments[1])
for size in [16, 32, 128, 256, 512] {
    for scale in [1, 2] {
        let n = size * scale
        let image = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: n, pixelsHigh: n,
            bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
            colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        let context = NSGraphicsContext(bitmapImageRep: image)!
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = context
        context.cgContext.scaleBy(x: CGFloat(n)/1024, y: CGFloat(n)/1024)
        let rect = NSRect(x: 96, y: 96, width: 832, height: 832)
        let shape = NSBezierPath(roundedRect: rect, xRadius: 185, yRadius: 185)
        NSGradient(starting: NSColor(srgbRed: 0.035, green: 0.12, blue: 0.22, alpha: 1),
                   ending: NSColor(srgbRed: 0.06, green: 0.26, blue: 0.42, alpha: 1))!.draw(in: shape, angle: 90)
        for i in [0,1] {
            let arrow = NSBezierPath()
            arrow.lineWidth = 72
            arrow.lineJoinStyle = .round
            arrow.lineCapStyle = .round
            arrow.move(to: NSPoint(x: 286, y: 640))
            arrow.line(to: NSPoint(x: 738, y: 640))
            arrow.move(to: NSPoint(x: 638, y: 742))
            arrow.line(to: NSPoint(x: 742, y: 640))
            arrow.line(to: NSPoint(x: 638, y: 538))
            (i == 0 ? NSColor(srgbRed: 0.25, green: 0.88, blue: 0.94, alpha: 1) : .white).setStroke()
            arrow.stroke()
            context.cgContext.translateBy(x: 1024, y: 1024)
            context.cgContext.rotate(by: .pi)
        }
        NSGraphicsContext.restoreGraphicsState()
        let name = "icon_\(size)x\(size)" + (scale == 2 ? "@2x" : "") + ".png"
        try image.representation(using: .png, properties: [:])!.write(to: dir.appendingPathComponent(name))
    }
}
