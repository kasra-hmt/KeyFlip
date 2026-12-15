import Cocoa

private var events: [Int32] = []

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
    let tab = KFKeyboardMapping()
    print("System Persian mapping count \(tab.count)")
    let layout = FlipLayout(overrides: tab)
    precondition(layout.flip("sghl o,f isjd").0 == "سلام خوب هستی")
    precondition(layout.flip("اثممخ").0 == "hello")
    let (_, box) = textPane(200, editable: true)
    let editor = ManualEditor(box)
    box.string = "اول\nsghl o,f isjd\nپایان"
    box.setSelectedRange(NSRange(location: 6, length: 0))
    let line = try Draft(editor, smart: false)
    try line.replace(layout.flip(line.part).0)
    precondition(box.string == "اول\nسلام خوب هستی\nپایان")
    box.string = "🙂 abc اثممخ keep"
    box.setSelectedRange((box.string as NSString).range(of: "اثممخ"))
    let part = try Draft(editor, smart: false)
    try part.replace(layout.flip(part.part).0)
    precondition(box.string == "🙂 abc hello keep")
    let words = try Reviewer(data: data)
    let value = "sghl 🙂 sghl"
    let changes = words.scan(value, layout: layout)
    let dialog = ReviewPanel(value, changes)
    precondition(dialog.result == "سلام 🙂 سلام")
    print("PASS real AppKit NSTextView line, selection, adjacent text, emoji and review panel")
    let fake = FakeEditor()
    let stale = try Draft(fake, smart: false)
    fake.value = "other"
    do { try stale.replace("سلام"); fatalError("accepted stale text") } catch EditProblem.moved {}
    fake.value = "sghl"
    fake.loseFocus = true
    do { try stale.replace("سلام"); fatalError("lost focus") } catch EditProblem.moved {}
    precondition(fake.writes == 0)
    fake.loseFocus = false
    fake.focused = true
    try Draft(fake, smart: false).replace("سلام")
    precondition(fake.writes == 1 && fake.value == "سلام")
    print("PASS stale text, focus change and verified paste fallback model")
    let mask = KFInstall { key, _ in events.append(key) }
    defer { KFRemove() }
    print("Carbon registered shortcut mask \(mask) of 7")
    precondition(mask & 1 == 1)
    for command in Int32(1)...3 { precondition(KFTestEvent(command)) }
    precondition(events == [1,2,3])
    print("PASS Carbon F10 registration and dispatch of three hotkey events")
    print("Accessibility trust on this runner: \(AXIsProcessTrusted())")
}
