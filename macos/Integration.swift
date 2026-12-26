import Cocoa

private var events: [Int32] = []
private var eventPID: pid_t = 0

// Separate process using an actual macOS text view. No user's editor is targeted.
func runFixture() {
    NSApp.setActivationPolicy(.regular)
    let panel = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 580, height: 330),
                         styleMask: [.titled, .closable], backing: .buffered, defer: false)
    panel.title = "KeyFlip integration fixture"
    let (scroll, box) = textPane(280, editable: true)
    panel.contentView = scroll
    box.string = "first\nsghl o,f isjd\nاثممخ\nمتن دخفثس رو پیدا کن\nlast"
    box.setSelectedRange(NSRange(location: 12, length: 0))
    panel.center()
    DispatchQueue.main.async {
        NSApp.activate(ignoringOtherApps: true)
        panel.makeKeyAndOrderFront(nil)
        panel.makeFirstResponder(box)
    }
    DispatchQueue.main.asyncAfter(deadline: .now()+45) { exit(0) }
    withExtendedLifetime(panel) { NSApp.run() }
}

private func waitFor(_ condition: () -> Bool) -> Bool {
    let end = Date().addingTimeInterval(6)
    while Date() < end {
        if condition() { return true }
        if let event = NSApp.nextEvent(matching: .any, until: Date().addingTimeInterval(0.03),
                                      inMode: .default, dequeue: true) { NSApp.sendEvent(event) }
    }
    return condition()
}

private func sendKey(_ key: CGKeyCode, to field: FrontEditor, fn: Bool = false, backup: Bool = false) throws {
    guard field.focused else { throw EditProblem.moved }
    let source = CGEventSource(stateID: .hidSystemState)
    for down in [true, false] {
        guard let event = CGEvent(keyboardEventSource: source, virtualKey: key, keyDown: down)
            else { throw EditProblem.failed }
        event.flags = backup ? [.maskControl, .maskAlternate] : (fn ? .maskSecondaryFn : [])
        event.post(tap: fn ? .cgSessionEventTap : .cghidEventTap)
        if down { Thread.sleep(forTimeInterval: 0.045) }
    }
}

private func pumpHotKey(_ field: FrontEditor, backup: Bool, writing: Bool = false) throws {
    events.removeAll()
    for fn in (backup ? [false] : [true, false]) {
        var sent = false
        let start = Date()
        var failure: Error?
        let timer = Timer.scheduledTimer(withTimeInterval: 0.08, repeats: true) { t in
            if !sent {
                sent = true
                do { try sendKey(writing ? 38 : (backup ? 40 : 109), to: field, fn: fn, backup: backup) } catch { failure = error }
            }
            if failure != nil || (!events.isEmpty && !KFShortcutHeld()) || Date().timeIntervalSince(start) > 2 {
                t.invalidate()
                NSApp.stop(nil)
                if let wake = NSEvent.otherEvent(with: .applicationDefined, location: .zero,
                    modifierFlags: [], timestamp: 0, windowNumber: 0, context: nil,
                    subtype: 0, data1: 0, data2: 0) { NSApp.postEvent(wake, atStart: true) }
            }
        }
        NSApp.run()
        timer.invalidate()
        if let failure = failure { throw failure }
        print("Hotkey system events \(events), Fn flag \(fn), recipient match \(eventPID == field.pid)")
        if !events.isEmpty { break }
    }
    if events.isEmpty {
        print("FAIL macOS did not deliver the simulated shortcut. A Carbon-only test is insufficient.")
        throw EditProblem.failed
    }
    // The test fixture can briefly lose focus during an input source change.
    // Wait for that same process and field before proceeding with any edits.
    guard events == [writing ? 3 : (backup ? 2 : 1)], eventPID == field.pid,
          waitFor({ field.focused && !KFShortcutHeld() }) else {
        print("Unexpected activation: held=\(KFShortcutHeld()) focus=\(field.focused)")
        throw EditProblem.moved
    }
}

private func externalEditing(_ reviewer: Reviewer, writingKey: Bool) throws {
    guard ProcessInfo.processInfo.environment["GITHUB_ACTIONS"] == "true",
          AXIsProcessTrusted() else { print("SKIP external editor without hosted AX trust"); return }
    NSApp.finishLaunching()
    let child = Process()
    child.executableURL = URL(fileURLWithPath: CommandLine.arguments[0])
    child.arguments = ["--fixture"]
    try child.run()
    defer { if child.isRunning { child.terminate() } }
    let pid = child.processIdentifier
    print("Checking focused external text field")
    let middle = "متن دخفثس رو پیدا کن"
    guard waitFor({ (try? FrontEditor(pid: pid).state().0) == "first\nsghl o,f isjd\nاثممخ\n\(middle)\nlast" })
        else { throw EditProblem.field }
    let editor = try FrontEditor(pid: pid)
    guard editor.select(NSRange(location: 13, length: 0)) else { throw EditProblem.failed }
    defer { KFRestoreTestSources() }
    let prepared = KFTestInputSources()
    print("Temporary Persian and English sources available: \(prepared)")
    let first = "first\nسلام خوب هستی\n"
    for (index, toPersian) in [true, false, true].enumerated() {
        if index > 0 {
            let old = try editor.state().0 as NSString
            let range = old.range(of: index == 1 ? "اثممخ" : middle)
            guard range.location != NSNotFound, editor.select(range) else { throw EditProblem.failed }
        }
        try pumpHotKey(editor, backup: index == 1)
        let draft = try Draft(editor, selectionOnly: false)
        print("Shortcut reached registered handler for expected process, selected length \(draft.selection.length)")
        let map = FlipLayout(overrides: KFKeyboardMapping())
        do {
            try convertActive(draft, layout: map, reviewer: reviewer)
        } catch EditProblem.language where !prepared {
            print("SKIP input source not available on host")
        }
        let expected = first + (index == 0 ? "اثممخ" : "hello") + "\n" +
            (index == 2 ? "متن notes رو پیدا کن" : middle) + "\nlast"
        guard try editor.state().0 == expected else { throw EditProblem.verify }
        print("PASS external edit and preserved adjacent lines")
        if prepared {
            guard waitFor({ KFPersianActive() == toPersian }) else { throw EditProblem.language }
            print("PASS input source Persian=\(toPersian)")
            if index == 2 {
                print("PASS mixed Persian F10 selected only the fixture sentence and kept the Persian input source")
                continue
            }
            try sendKey(1, to: editor)
            let typed = expected.replacingOccurrences(of: toPersian ? "هستی" : "hello",
                                                       with: toPersian ? "هستیس" : "hellos")
            guard waitFor({ (try? editor.state().0) == typed }) else {
                print("Unexpected fixture after S: \(try editor.state())")
                throw EditProblem.verify
            }
            print("PASS keyboard switched and physical S typed in \(toPersian ? "Persian" : "English")")
            try sendKey(51, to: editor)
            guard waitFor({ (try? editor.state().0) == expected }) else { throw EditProblem.verify }
        }
    }
    try pumpHotKey(editor, backup: true)
    let before = try editor.state().0
    try convertActive(Draft(editor, selectionOnly: false), layout: FlipLayout(overrides: KFKeyboardMapping()), reviewer: reviewer)
    guard try editor.state().0 == before else { throw EditProblem.verify }
    print("PASS cross-process F10 and Control+Option+K, real selection, real line, repeated correction, adjacent text preserved")
    guard editor.select(NSRange(location: 0, length: 0)) else { throw EditProblem.failed }
    do { _ = try Draft(editor, selectionOnly: true); fatalError("captured without selection") }
    catch EditProblem.empty {}
    guard editor.select(NSRange(location: 0, length: 5)) else { throw EditProblem.failed }
    if writingKey { try pumpHotKey(editor, backup: true, writing: true) }
    let writingDraft = try Draft(editor, selectionOnly: true)
    guard writingDraft.part == "first", writingDraft.current else { throw EditProblem.verify }
    guard editor.select(NSRange(location: 0, length: 4)) else { throw EditProblem.failed }
    do { try writingDraft.replace("wrong"); fatalError("stale selection") } catch EditProblem.moved {}
    guard editor.select(NSRange(location: 0, length: 5)) else { throw EditProblem.failed }
    try Draft(editor, selectionOnly: true).replace("First")
    guard try editor.state().0 == "First" + before.dropFirst(5) else { throw EditProblem.verify }
    print("PASS external writing shortcut, changed selection rejected, selected replacement only")
}

private final class FakeEditor: Editor {
    var focused = true
    var value = "sghl"
    var selection = NSRange(location: 1, length: 0)
    var writes = 0
    var loseFocus = false
    func state() -> (String, NSRange) { (value, selection) }
    func select(_ range: NSRange) -> Bool {
        selection = range
        if loseFocus { focused = false }
        return true
    }
    func insert(_ text: String) -> Bool { writes += 1; return false }
    func paste(_ text: String, verify: () -> Bool) throws {
        guard verify() else { throw EditProblem.moved }
        value = text
    }
}

func integration() throws {
    let data = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
    let fixture = URL(fileURLWithPath: CommandLine.arguments[2])
    try coreTests(data: data, fixture: fixture)
    try modelTests()
    let tab = KFKeyboardMapping()
    print("System Persian mapping count \(tab.count)")
    let layout = FlipLayout(overrides: tab)
    precondition(layout.flip("sghl o,f isjd").0 == "سلام خوب هستی")
    precondition(layout.flip("اثممخ").0 == "hello")
    let (_, box) = textPane(200, editable: true)
    let editor = ManualEditor(box)
    let writer = try Writer()
    box.string = "start\nPlease check teh file.\nfinish"
    box.setSelectedRange(NSRange(location: 10, length: 0))
    do { _ = try Draft(editor, selectionOnly: true); fatalError("unexpected whole draft") }
    catch EditProblem.empty {}
    box.setSelectedRange((box.string as NSString).range(of: "Please check teh file."))
    let selected = try Draft(editor, selectionOnly: true)
    let proposed = writer.suggest(selected.part, style: .polish, email: false)
    MainActor.assumeIsolated {
        WritingPanel(writer: writer, draft: selected).testControls()
    }
    precondition(selected.current && selected.part == "Please check teh file.")
    try selected.replace(proposed.body)
    precondition(box.string == "start\nPlease check the file.\nfinish")
    print("PASS AppKit Control+Option+J draft scope, unmodified preview and selection-only apply")
    box.string = "اول\nsghl o,f isjd\nپایان"
    box.setSelectedRange(NSRange(location: 6, length: 0))
    let line = try Draft(editor, selectionOnly: false)
    try line.replace(layout.flip(line.part).0)
    precondition(box.string == "اول\nسلام خوب هستی\nپایان")
    box.string = "🙂 abc اثممخ keep"
    box.setSelectedRange((box.string as NSString).range(of: "اثممخ"))
    let part = try Draft(editor, selectionOnly: false)
    try part.replace(layout.flip(part.part).0)
    precondition(box.string == "🙂 abc hello keep")
    let words = try Reviewer(data: data)
    let value = "sghl 🙂 sghl"
    precondition(words.direct(value, layout: layout).0 == "سلام 🙂 سلام")
    print("PASS real AppKit NSTextView line, selection, adjacent text, emoji and automatic correction")
    let fake = FakeEditor()
    let stale = try Draft(fake, selectionOnly: false)
    fake.value = "other"
    do { try stale.replace("سلام"); fatalError("accepted stale text") } catch EditProblem.moved {}
    fake.value = "sghl"
    fake.loseFocus = true
    do { try stale.replace("سلام"); fatalError("lost focus") } catch EditProblem.moved {}
    precondition(fake.writes == 0)
    fake.loseFocus = false
    fake.focused = true
    try Draft(fake, selectionOnly: false).replace("سلام")
    precondition(fake.writes == 1 && fake.value == "سلام")
    print("PASS stale text, focus change and verified paste fallback model")
    let mask = KFInstall { key, pid in events.append(key); eventPID = pid }
    defer { KFRemove() }
    print("Carbon registered shortcut mask \(mask) of 7")
    precondition(mask & 3 == 3)
    let commands: [Int32] = mask & 4 == 0 ? [1, 2] : [1, 2, 3]
    if mask & 4 == 0 { print("SKIP Control+Option+J occupied by system or another app, manual writing remains available") }
    for command in commands {
        precondition(KFTestEvent(command, true))
        precondition(KFShortcutHeld())
        precondition(KFTestEvent(command, true))
        precondition(KFTestEvent(command, false))
        precondition(!KFShortcutHeld())
    }
    precondition(events == commands)
    precondition(!KFTestEvent(4, true))
    print("PASS Carbon commands \(commands), release and repeat filtering")
    print("Accessibility trust on this runner: \(AXIsProcessTrusted())")
    try externalEditing(words, writingKey: mask & 4 != 0)
}
