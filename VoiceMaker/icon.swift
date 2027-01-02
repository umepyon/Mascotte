import AppKit
let s = 1024.0, img = NSImage(size: NSSize(width: s, height: s))
img.lockFocus()
let p = NSBezierPath(roundedRect: NSRect(x: 90, y: 90, width: 844, height: 844), xRadius: 190, yRadius: 190)
NSGradient(colors: [.systemPink, .systemOrange, .systemYellow])!.draw(in: p, angle: 60)
let t = NSAttributedString(string: "声", attributes: [.font: NSFont.systemFont(ofSize: 600, weight: .heavy), .foregroundColor: NSColor.white])
let z = t.size(); t.draw(at: NSPoint(x: (s - z.width) / 2, y: (s - z.height) / 2)); img.unlockFocus()
let r = NSBitmapImageRep(data: img.tiffRepresentation!)!
try! r.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: CommandLine.arguments[1]))
