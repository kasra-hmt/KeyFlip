import Foundation

// Every model session uses this fixture in test builds, including the native modal test.
final class ModelFixture: URLProtocol {
    static let local = #"{"done":true,"done_reason":"stop","message":{"content":" لطفاً فایل را بررسی کن. "}}"#
    static let online = #"{"choices":[{"finish_reason":"stop","message":{"content":"Can you check the file?"}}]}"#

    override class func canInit(with request: URLRequest) -> Bool { true }
    override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }
    override func stopLoading() {}
    override func startLoading() {
        let local = request.url?.host == "127.0.0.1"
        let key = request.value(forHTTPHeaderField: "Authorization")
        precondition(local ? key == nil : key == "Bearer " + "synthetic")
        let response = HTTPURLResponse(url: request.url!, statusCode: 200, httpVersion: nil,
                                       headerFields: ["Content-Type": "application/json"])!
        client?.urlProtocol(self, didReceive: response, cacheStoragePolicy: .notAllowed)
        client?.urlProtocol(self, didLoad: Data((local ? Self.local : Self.online).utf8))
        client?.urlProtocolDidFinishLoading(self)
    }
}

func modelTests() throws {
    let source = " \nPlease check the file. \r\n"
    func make(_ provider: WritingProvider, _ text: String = source, _ key: String = "synthetic",
              _ language: WritingTarget = .automatic) throws -> ModelRequest {
        try ModelRequest(source: text, style: .friendly, email: true, translate: provider == .local,
                         target: language, provider: provider, key: key)
    }
    let local = try make(.local)
    let online = try make(.openAI)
    precondition(local.request.url?.absoluteString == "http://127.0.0.1:11434/api/chat")
    precondition(online.request.url?.absoluteString == "https://api.openai.com/v1/chat/completions")
    precondition(local.request.value(forHTTPHeaderField: "Authorization") == nil)
    precondition(online.request.value(forHTTPHeaderField: "Authorization") == "Bearer " + "synthetic")
    for item in [local, online, try make(.local, source, "", .english), try make(.local, source, "", .persian)] {
        let data = item.request.httpBody!
        let json = try JSONSerialization.jsonObject(with: data) as! [String: Any]
        let messages = json["messages"] as! [[String: String]]
        precondition(messages.count == 2 && messages[0]["role"] == "system" && messages[1]["role"] == "user")
        precondition(messages[1]["content"] == "Please check the file.")
        let prompt = messages[0]["content"]!
        precondition(prompt.contains("friendly") && prompt.contains("email"))
        precondition(!String(decoding: data, as: UTF8.self).contains("synthetic"))
        if item.provider == .local {
            precondition(prompt.contains("Translate") && json["model"] as? String == "gemma3:4b")
        } else {
            precondition(prompt.contains("original language") && json["store"] as? Bool == false)
        }
    }
    for text in [" \n", String(repeating: "🙂", count: 1501), "hello\0"] {
        precondition((try? make(.local, text)) == nil)
    }
    for key in ["", "one\ntwo", "two words"] { precondition((try? make(.openAI, source, key)) == nil) }
    let response = try local.decode(Data(ModelFixture.local.utf8))
    precondition(response == " \nلطفاً فایل را بررسی کن. \r\n")
    for raw in ["{}", "error", ModelFixture.online,
                ModelFixture.local.replacingOccurrences(of: "true", with: "false"),
                ModelFixture.local.replacingOccurrences(of: "stop", with: "length"),
                ModelFixture.local.replacingOccurrences(of: "لطفاً فایل را بررسی کن.", with: ""),
                ModelFixture.local.replacingOccurrences(of: "لطفاً", with: String(repeating: "x", count: 12000)),
                ModelFixture.local + String(repeating: " ", count: 256 * 1024)] {
        precondition((try? local.decode(Data(raw.utf8))) == nil)
    }
    let incomplete = ModelFixture.online.replacingOccurrences(of: "stop", with: "length")
    precondition((try? online.decode(Data(incomplete.utf8))) == nil)
    print("PASS model requests, language and tone, key isolation, whitespace, limits and incomplete replies")
}
