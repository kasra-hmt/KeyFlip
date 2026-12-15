import Cocoa

let app = NSApplication.shared
app.setActivationPolicy(.accessory)
#if KEYFLIP_TESTS
if CommandLine.arguments.contains("--fixture") {
    runFixture()
    exit(0)
}
do {
    try integration()
} catch {
    fputs("FAIL \(error)\n", stderr)
    exit(1)
}
#else
if CommandLine.arguments.contains("--self-check") {
    do {
        let map = FlipLayout()
        let words = try Reviewer(data: dataDirectory())
        guard map.flip("sghl o,f isjd").0 == "سلام خوب هستی",
              words.scan("sghl", layout: map).first?.replacement == "سلام" else { exit(1) }
        print("PASS bundled layout and offline dictionaries")
    } catch { exit(1) }
} else {
    app.delegate = KeyFlipApp.shared
    app.run()
}
#endif
