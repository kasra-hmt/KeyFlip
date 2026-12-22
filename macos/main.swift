import Cocoa

let app = NSApplication.shared
app.setActivationPolicy(.accessory)
#if KEYFLIP_TESTS
if CommandLine.arguments.contains("--fixture") {
    runFixture()
    exit(0)
}
if MacRestart.requested {
    MacRestart.reportReady(3)
    Thread.sleep(forTimeInterval: 0.6)
    exit(0)
}
do {
    if CommandLine.arguments.count == 3 && CommandLine.arguments[1] == "--verify-update" {
        app.finishLaunching()
        try updateTests(archive: URL(fileURLWithPath: CommandLine.arguments[2]))
    } else {
        try integration()
    }
} catch {
    fputs("FAIL \(error)\n", stderr)
    exit(1)
}
#else
let checking = CommandLine.arguments.contains("--self-check")
if checking || MacRestart.requested {
    do {
        let map = FlipLayout()
        let words = try Reviewer(data: dataDirectory())
        let writer = try Writer(data: dataDirectory())
        guard writer.suggest("Please check teh file.", style: .polish, email: false).body == "Please check the file.",
              map.flip("sghl o,f isjd").0 == "سلام خوب هستی",
              words.direct("سلام دخفثس رو پیدا کن", layout: map).0 == "سلام notes رو پیدا کن",
              words.scan("sghl", layout: map).first?.replacement == "سلام" else { exit(1) }
        if checking { print("PASS bundled layout and offline dictionaries") }
    } catch { exit(1) }
}
if !checking {
    app.delegate = KeyFlipApp.shared
    app.run()
}
#endif
