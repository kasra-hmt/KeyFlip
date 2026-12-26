import Foundation
import CryptoKit

private struct UpdateTestFailure: Error, CustomStringConvertible {
    let description: String
}

/// These fixtures run on both Macs against the finished ZIP, without a network
/// connection, an installed copy or any changes to the user's Applications folder.
func updateTests(archive: URL) throws {
    func expect(_ success: Bool, _ label: String) throws {
        if !success { throw UpdateTestFailure(description: label) }
    }
    func reject(_ label: String, _ operation: () throws -> Void) throws {
        do { try operation() }
        catch is UpdateProblem { return }
        throw UpdateTestFailure(description: "Unexpected acceptance of \(label)")
    }
    let bytes = try Data(contentsOf: archive)
    let digest = "sha256:" + SHA256.hash(data: bytes).map { String(format: "%02x", $0) }.joined()
    let version = archive.deletingPathExtension().lastPathComponent.replacingOccurrences(of: "KeyFlip-macOS-", with: "")
    func record(_ number: String, draft: Bool = false, beta: Bool = false,
                asset: String? = nil, sha: String? = nil, size: Int? = nil) -> [String: Any] {
        let file: [String: Any] = ["name": asset ?? "KeyFlip-macOS-\(number).zip",
                                   "state": "uploaded", "digest": sha ?? digest, "size": size ?? bytes.count]
        return ["tag_name": "v" + number, "draft": draft, "prerelease": beta, "assets": [file]]
    }
    func parse(_ records: [[String: Any]]) throws -> MacUpdate {
        try MacUpdate.latest(in: JSONSerialization.data(withJSONObject: records))
    }
    let sorted = try parse([record("1.9.7"), record("1.10.0"), record("1.10.1", beta: true),
                            record("2.0.0", draft: true), record("2.1.0", asset: "KeyFlip.exe"),
                            record("3.0.0-beta.3"), record("1.9.8")])
    try expect(sorted.version == "1.10.0", "stable numeric version with a Mac asset")
    try expect(sorted.address.absoluteString ==
               "https://github.com/kasra-hmt/KeyFlip/releases/download/v1.10.0/KeyFlip-macOS-1.10.0.zip",
               "release pinned to the correct repository")
    try expect(sorted.isNewer(than: "1.9.9") && !sorted.isNewer(than: "1.10.0") &&
               !sorted.isNewer(than: "1.10.1"), "newer versions only")
    for address in ["http://github.com/a", "https://github.com.example.org/a",
                    "https://user@github.com/a", "https://github.com:1234/a", "file:///tmp/archive.zip"] {
        try expect(!MacUpdate.permit(URL(string: address)!), "reject unsafe redirect")
    }
    try expect(MacUpdate.permit(URL(string: "https://release-assets.githubusercontent.com/github-production-release-asset/a")!),
               "GitHub release redirect")
    try reject("invalid version") { _ = try parse([record("../4.0.0")]) }
    try reject("unknown digest") { _ = try parse([record(version, sha: "")]) }
    try reject("missing Mac artifact") { _ = try parse([record(version, asset: "KeyFlip.exe")]) }
    try reject("excessive asset size") { _ = try parse([record(version, size: 90_000_000)]) }
    let release = try parse([record(version)])
    var altered = bytes
    altered[0] ^= 1
    try reject("corrupt bytes") { try release.verify(altered) }
    try reject("short download") { try release.verify(Data(bytes.dropLast())) }
    print("PASS stable Mac update selection, redirect policy, SHA-256 and length checks")
    let fixture = URL(fileURLWithPath: CommandLine.arguments[0])
    try expect(MacRestart.launch(fixture, preserving: 3) != nil, "ready child must confirm shortcuts")
    try expect(MacRestart.launch(fixture, preserving: 7) == nil, "missing shortcut must stop replacement")
    try expect(MacRestart.readiness(0, legacy: true) == 0, "no working command must not be acknowledged")
    try expect(MacRestart.readiness(2, legacy: true) == 6, "missing F10 must trigger legacy rollback")
    try expect(MacRestart.readiness(1, legacy: true) == 7, "F10 includes automatic review")
    try expect(MacRestart.readiness(1, legacy: false) == 1, "missing backup reported to modern clients")
    try expect(MacRestart.readiness(7, legacy: false) == 3, "current launcher gets only correction bits")
    try expect(MacRestart.readiness(4, legacy: true) == 0, "no active correction shortcut")
    for active: Int32 in 0...3 {
        let old = MacRestart.readiness(active, legacy: false, priorLauncher: true)
        try expect(old & 3 == active, "1.6 must check actual correction bindings")
        try expect((old == 7) == (active == 3), "1.6 must detect loss of either correction binding")
        try expect((old == 0) == (active == 0), "retirement cannot signal success without correction")
    }
    try expect(MacRestart.launch(fixture, preserving: 7, priorLauncher: true) != nil, "1.6 parent readiness")
    try expect(MacRestart.launch(fixture, preserving: 7, legacy: true) != nil, "1.4.9 parent readiness")
    print("PASS restart readiness pipe and lost shortcut rejection")

    let fm = FileManager.default
    let scratch = fm.temporaryDirectory.appendingPathComponent(UUID().uuidString, isDirectory: true)
    try fm.createDirectory(at: scratch, withIntermediateDirectories: false)
    defer { try? fm.removeItem(at: scratch) }
    let current = scratch.appendingPathComponent("KeyFlip.app", isDirectory: true)
    let marker = current.appendingPathComponent("previous")
    try fm.createDirectory(at: current, withIntermediateDirectories: false)
    try Data("previous".utf8).write(to: marker)
    let stage = try MacStage(current: current)
    defer { stage.cleanUp() }
    try stage.prepare(release, bytes: bytes)
    try reject("wrong bundle version") { try stage.validate(version: "0.0.1") }
    try stage.validate(version: version)
    try reject("failed restart") {
        try stage.replace(version: version) { _ in false }
    }
    let recovered = try Data(contentsOf: marker)
    try expect(recovered == Data("previous".utf8), "previous bundle restored after failed restart")
    try stage.validate(version: version)
    var started: Process?
    try stage.replace(version: version) { executable in
        if ProcessInfo.processInfo.environment["GITHUB_ACTIONS"] == "true" {
            guard let previous = MacRestart.launch(executable, preserving: 7, legacy: true) else { return false }
            previous.terminate()
            previous.waitUntilExit()
            print("PASS installed app passed 1.4.9 restart with legacy mask 7")
            guard let prior = MacRestart.launch(executable, preserving: 7, priorLauncher: true) else { return false }
            prior.terminate()
            prior.waitUntilExit()
            print("PASS 1.6 updater migration from three registered shortcuts to two")
            started = MacRestart.launch(executable, preserving: 3)
            return started != nil
        }
        let child = Process()
        child.executableURL = executable
        child.arguments = ["--self-check"]
        do { try child.run() } catch { return false }
        child.waitUntilExit()
        return child.terminationStatus == 0
    }
    if let child = started {
        try expect(child.isRunning, "live replacement should stay open")
        child.terminate()
        child.waitUntilExit()
        print("PASS signed replacement app launched and confirmed F10 and Control+Option+K via readiness pipe")
    }
    try expect(!fm.fileExists(atPath: marker.path), "new bundle at original path")
    let tampered = current.appendingPathComponent("Contents/Resources/data/en.txt")
    try Data("bad".utf8).write(to: tampered)
    try reject("modified sealed resource") { try MacStage.validate(bundle: current, version: version) }
    print("PASS signed bundle verification, rollback, restart at original path and tamper rejection")
}
