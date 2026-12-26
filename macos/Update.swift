import Foundation
import CryptoKit
import Darwin

enum UpdateProblem: LocalizedError {
    case unavailable, invalid, permissions, restart
    case recovery(URL)

    var errorDescription: String? {
        switch self {
        case .unavailable: return "بررسی نسخه در GitHub کامل نشد. اتصال اینترنت را بررسی کن و دوباره تلاش کن."
        case .invalid: return "فایل یا مشخصات نسخهٔ تازه تأیید نشد. نصب متوقف شد."
        case .permissions: return "مک اجازهٔ جایگزینی برنامه را در این مسیر نداد. نسخهٔ تازه را از GitHub بگیر و پس از خروج از KeyFlip، آن را در پوشهٔ Applications حساب خودت قرار بده."
        case .restart: return "نسخهٔ جدید راه‌اندازی نشد. نسخهٔ قبلی برگشت."
        case .recovery(let url): return "بازگردانی خودکار کامل نشد. نسخهٔ قبلی در این مسیر محفوظ است.\n\(url.path)"
        }
    }
}

/// Only the process created here inherits the anonymous readiness pipe.
/// The previous application keeps running until its successor has loaded the
/// dictionaries, built the menu and registered the previous shortcut set.
enum MacRestart {
    static var requested: Bool { CommandLine.arguments.dropFirst().first == "--keyflip-restart" }

    // 1.4.x launchers expect bit 0 for F10 and bits 1–2 for the two retired
    // review commands. Their automatic replacement must actually be usable.
    static func readiness(_ mask: Int32, legacy: Bool, priorLauncher: Bool = false) -> Int32 {
        let active = mask & 3
        guard active != 0 else { return 0 }
        if legacy { return (active & 1) | 6 }
        // 1.5–1.6 use --two-shortcuts. 1.6 also requires a third bit when the
        // retired assistant was active. Acknowledge retirement on that pipe
        // only, preserving both real correction bits and the actual menu mask.
        return priorLauncher ? (active | 4) : active
    }

    static func reportReady(_ mask: Int32) {
        let legacy = !CommandLine.arguments.contains("--two-shortcuts")
        let prior = !legacy && !CommandLine.arguments.contains("--layout-only")
        var byte = UInt8(0x40 | readiness(mask, legacy: legacy, priorLauncher: prior))
        if Darwin.write(STDOUT_FILENO, &byte, 1) != 1 { exit(1) }
    }

    static func launch(_ executable: URL, preserving oldMask: Int32, legacy: Bool = false,
                       priorLauncher: Bool = false) -> Process? {
        let next = Process()
        next.executableURL = executable
        next.arguments = legacy ? ["--keyflip-restart"] : ["--keyflip-restart", "--two-shortcuts"]
        if !legacy && !priorLauncher { next.arguments?.append("--layout-only") }
        let channel = Pipe()
        next.standardOutput = channel
        next.standardInput = FileHandle.nullDevice
        next.standardError = FileHandle.nullDevice
        do { try next.run() } catch { return nil }
        let fd = channel.fileHandleForReading.fileDescriptor
        var event = pollfd(fd: fd, events: Int16(POLLIN), revents: 0)
        var byte: UInt8 = 0
        let ready = Darwin.poll(&event, 1, 12000) > 0 &&
            (event.revents & Int16(POLLIN)) != 0 && Darwin.read(fd, &byte, 1) == 1
        if ready && (byte & 0xf8) == 0x40 && (Int32(byte) & oldMask) == oldMask {
            Thread.sleep(forTimeInterval: 0.15)
            if next.isRunning { return next }
        }
        if next.isRunning {
            next.terminate()
            for _ in 0..<20 where next.isRunning { Thread.sleep(forTimeInterval: 0.025) }
        }
        return nil
    }
}

private final class GitHubRedirect: NSObject, URLSessionTaskDelegate {
    func urlSession(_ session: URLSession, task: URLSessionTask,
                    willPerformHTTPRedirection response: HTTPURLResponse,
                    newRequest request: URLRequest,
                    completionHandler: @escaping (URLRequest?) -> Void) {
        completionHandler(request.url.map(MacUpdate.permit) == true ? request : nil)
    }
}

struct MacUpdate {
    private struct Release: Decodable {
        let tag_name: String
        let draft: Bool
        let prerelease: Bool
        let assets: [Asset]
    }

    private struct Asset: Decodable {
        let name: String
        let size: Int
        let state: String
        let digest: String?
    }

    static let releases = URL(string: "https://github.com/kasra-hmt/KeyFlip/releases")!
    private static let api = URL(string: "https://api.github.com/repos/kasra-hmt/KeyFlip/releases?per_page=100")!
    let version: String
    private let size: Int
    private let digest: String

    var address: URL {
        Self.releases.appendingPathComponent("download/v\(version)/KeyFlip-macOS-\(version).zip")
    }

    static func permit(_ url: URL) -> Bool {
        let allowed = ["api.github.com", "github.com", "release-assets.githubusercontent.com",
                       "objects.githubusercontent.com", "github-releases.githubusercontent.com"]
        guard let host = url.host, allowed.contains(host.lowercased()) else { return false }
        return url.scheme?.lowercased() == "https" && url.user == nil && url.password == nil &&
            (url.port == nil || url.port == 443)
    }

    private static func parts(_ value: String) -> [Int]? {
        let parts = value.split(separator: ".", omittingEmptySubsequences: false)
        guard parts.count == 3 else { return nil }
        var result = [Int]()
        for part in parts {
            guard (1...5).contains(part.count), let n = Int(part), String(n) == String(part), n >= 0
            else { return nil }
            result.append(n)
        }
        return result
    }

    func isNewer(than installed: String) -> Bool {
        guard let current = Self.parts(installed), let next = Self.parts(version) else { return false }
        return current.lexicographicallyPrecedes(next)
    }

    static func latest(in bytes: Data) throws -> MacUpdate {
        guard let records = try? JSONDecoder().decode([Release].self, from: bytes) else {
            throw UpdateProblem.unavailable
        }
        var best: (String, [Int], Asset)?
        for item in records where !item.draft && !item.prerelease && item.tag_name.hasPrefix("v") {
            let number = String(item.tag_name.dropFirst())
            guard let numeric = parts(number),
                  let asset = item.assets.first(where: { $0.name == "KeyFlip-macOS-\(number).zip" && $0.state == "uploaded" })
            else { continue }
            if let previous = best, !previous.1.lexicographicallyPrecedes(numeric) { continue }
            best = (number, numeric, asset)
        }
        guard let (version, _, asset) = best else { throw UpdateProblem.unavailable }
        guard (1...(32 * 1024 * 1024)).contains(asset.size),
              let hash = asset.digest?.lowercased(), hash.hasPrefix("sha256:"),
              hash.utf8.count == 71, hash.dropFirst(7).allSatisfy({ $0.isHexDigit })
        else { throw UpdateProblem.invalid }
        return MacUpdate(version: version, size: asset.size, digest: hash)
    }

    func verify(_ data: Data) throws {
        guard data.count == size,
              "sha256:" + SHA256.hash(data: data).map({ String(format: "%02x", $0) }).joined() == digest
        else { throw UpdateProblem.invalid }
    }

    private static func fetch(_ url: URL, limit: Int) async throws -> Data {
        guard permit(url) else { throw UpdateProblem.invalid }
        let config = URLSessionConfiguration.ephemeral
        config.urlCredentialStorage = nil
        config.httpCookieStorage = nil
        config.timeoutIntervalForRequest = 20
        config.timeoutIntervalForResource = 90
        let session = URLSession(configuration: config, delegate: GitHubRedirect(), delegateQueue: nil)
        defer { session.invalidateAndCancel() }
        var request = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData)
        request.setValue("KeyFlip-Mac", forHTTPHeaderField: "User-Agent")
        let (stream, response) = try await session.bytes(for: request)
        guard let http = response as? HTTPURLResponse, http.statusCode == 200,
              let finalURL = http.url, permit(finalURL), http.expectedContentLength <= Int64(limit)
        else { throw UpdateProblem.unavailable }
        var data = Data()
        for try await byte in stream {
            guard data.count < limit else { throw UpdateProblem.invalid }
            data.append(byte)
        }
        return data
    }

    static func check() async throws -> MacUpdate {
        let data = try await fetch(api, limit: 4 * 1024 * 1024)
        return try latest(in: data)
    }

    func download() async throws -> Data {
        try await Self.fetch(address, limit: size)
    }
}

/// A private sibling on the same volume lets us atomically exchange bundles.
/// No archive path is used as a destination and no command passes through a shell.
final class MacStage {
    private static let files = [
        "Contents/Info.plist", "Contents/MacOS/KeyFlip", "Contents/_CodeSignature/CodeResources",
        "Contents/Resources/KeyFlip.icns", "Contents/Resources/data/ATTRIBUTION.txt",
        "Contents/Resources/data/en.txt", "Contents/Resources/data/fa.txt",
        "Contents/Resources/data/extra-en.txt", "Contents/Resources/data/extra-fa.txt"
    ]
    private let current: URL
    private let scratch: URL
    private let incoming: URL
    private let identity: NSNumber
    private var keepBackup = false
    private let fm = FileManager.default

    init(current: URL) throws {
        let fm = FileManager.default
        self.current = current
        let parent = current.deletingLastPathComponent()
        guard current.pathExtension == "app", !current.path.contains("/AppTranslocation/"),
              fm.isWritableFile(atPath: parent.path), fm.isWritableFile(atPath: current.path),
              let attrs = try? fm.attributesOfItem(atPath: current.path),
              attrs[.type] as? FileAttributeType == .typeDirectory,
              (attrs[.ownerAccountID] as? NSNumber)?.uint32Value == getuid(),
              let inode = attrs[.systemFileNumber] as? NSNumber else { throw UpdateProblem.permissions }
        identity = inode
        scratch = parent.appendingPathComponent(".keyflip-" + UUID().uuidString, isDirectory: true)
        incoming = scratch.appendingPathComponent("KeyFlip.app", isDirectory: true)
        do {
            try fm.createDirectory(at: scratch, withIntermediateDirectories: false,
                                   attributes: [.posixPermissions: 0o700])
        } catch { throw UpdateProblem.permissions }
    }

    func cleanUp() {
        if !keepBackup { try? fm.removeItem(at: scratch) }
    }

    private static func command(_ tool: String, _ arguments: [String], limit: Int) throws -> Data {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: tool)
        process.arguments = arguments
        process.environment = ["PATH": "/usr/bin:/bin", "LANG": "C"]
        let pipe = Pipe()
        process.standardOutput = pipe
        process.standardError = FileHandle.nullDevice
        process.standardInput = FileHandle.nullDevice
        do {
            try process.run()
            defer { if process.isRunning { process.terminate() } }
            var output = Data()
            while let part = try pipe.fileHandleForReading.read(upToCount: 65536), !part.isEmpty {
                guard output.count + part.count <= limit else { throw UpdateProblem.invalid }
                output.append(part)
            }
            process.waitUntilExit()
            guard process.terminationStatus == 0 else { throw UpdateProblem.invalid }
            return output
        } catch { throw UpdateProblem.invalid }
    }

    func prepare(_ release: MacUpdate, bytes: Data) throws {
        try release.verify(bytes)
        let archive = scratch.appendingPathComponent("update.zip")
        try bytes.write(to: archive, options: .withoutOverwriting)
        let listing = try Self.command("/usr/bin/unzip", ["-Z1", archive.path], limit: 8192)
        let members = String(decoding: listing, as: UTF8.self).split(separator: "\n")
            .filter { !$0.hasSuffix("/") }.map { String($0) }
        guard members.sorted() == Self.files.map({ "KeyFlip.app/" + $0 }).sorted() else {
            throw UpdateProblem.invalid
        }
        var remaining = 64 * 1024 * 1024
        for file in Self.files {
            let destination = incoming.appendingPathComponent(file)
            let data = try Self.command("/usr/bin/unzip", ["-p", archive.path, "KeyFlip.app/" + file],
                                        limit: remaining)
            remaining -= data.count
            try fm.createDirectory(at: destination.deletingLastPathComponent(), withIntermediateDirectories: true)
            try data.write(to: destination, options: .withoutOverwriting)
            let mode = (file == "Contents/MacOS/KeyFlip") ? 0o755 : 0o644
            try fm.setAttributes([.posixPermissions: mode], ofItemAtPath: destination.path)
        }
        try validate(version: release.version)
    }

    static func validate(bundle: URL, version: String) throws {
        let plist = bundle.appendingPathComponent("Contents/Info.plist")
        guard let bytes = try? Data(contentsOf: plist),
              let info = (try? PropertyListSerialization.propertyList(from: bytes, options: [], format: nil)) as? [String: Any],
              info["CFBundleIdentifier"] as? String == "io.github.kasra-hmt.KeyFlip",
              info["CFBundlePackageType"] as? String == "APPL",
              info["CFBundleExecutable"] as? String == "KeyFlip",
              info["CFBundleShortVersionString"] as? String == version,
              info["KeyFlipUpdateProtocol"] as? Int == 1,
              FileManager.default.isExecutableFile(atPath: bundle.appendingPathComponent("Contents/MacOS/KeyFlip").path)
        else { throw UpdateProblem.invalid }
        _ = try command("/usr/bin/codesign", ["--verify", "--strict", "--all-architectures", bundle.path],
                        limit: 4096)
    }

    func validate(version: String) throws { try Self.validate(bundle: incoming, version: version) }

    func replace(version: String, restart: (URL) -> Bool) throws {
        try validate(version: version)
        guard let attributes = try? fm.attributesOfItem(atPath: current.path),
              attributes[.systemFileNumber] as? NSNumber == identity,
              KFSwapAppBundles(current.path, incoming.path) else { throw UpdateProblem.permissions }
        keepBackup = true
        do {
            try Self.validate(bundle: current, version: version)
            guard restart(current.appendingPathComponent("Contents/MacOS/KeyFlip"))
            else { throw UpdateProblem.restart }
            keepBackup = false
        } catch {
            guard KFSwapAppBundles(current.path, incoming.path) else { throw UpdateProblem.recovery(incoming) }
            keepBackup = false
            throw error
        }
    }
}
