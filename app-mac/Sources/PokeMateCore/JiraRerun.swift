import Foundation

/// 메이트 답 끝의 "이 Jira 이슈들을 자동 처리로 다시 돌릴까요" 제안 블록. Windows `RerunSuggestion`
public enum RerunSuggestion {
    public static let tag = "pokemate-rerun"
    /// 한 번에 다시 돌릴 수 있는 이슈 수
    public static let limit = 20

    /// 블록을 본문에서 지우고 이슈 키를 읽는다. 대문자로 맞추고, 키 모양이 아닌 것·중복은 버리고, limit 개까지.
    public static func extract(from text: String) -> (text: String, keys: [String]) {
        guard let regex = try? NSRegularExpression(pattern: "\\n?```\(tag)[ \\t]*\\r?\\n(.*?)```[ \\t]*", options: [.dotMatchesLineSeparators]),
              let m = regex.firstMatch(in: text, range: NSRange(text.startIndex..., in: text)),
              let whole = Range(m.range, in: text), let body = Range(m.range(at: 1), in: text) else { return (text, []) }
        let object = try? JSONSerialization.jsonObject(with: Data(text[body].utf8)) as? [String: Any]
        var clean = text
        clean.removeSubrange(whole)
        clean = clean.trimmingCharacters(in: .whitespacesAndNewlines)
        var keys: [String] = []
        for raw in (object?["keys"] as? [Any]) ?? [] {
            guard let s = raw as? String else { continue }
            let key = s.trimmingCharacters(in: .whitespacesAndNewlines).uppercased()
            if key.range(of: "^[A-Z][A-Z0-9_]*-[0-9]+$", options: .regularExpression) != nil, !keys.contains(key), keys.count < limit {
                keys.append(key)
            }
        }
        return (clean, keys)
    }

    /// [다시 처리] 결과 한 줄
    public static func summary(started: [String], busy: [String], missing: [String]) -> String {
        var parts: [String] = []
        if !started.isEmpty { parts.append("다시 처리 시작 \(started.count)건") }
        if !busy.isEmpty { parts.append("처리 중이라 건너뜀 \(busy.count)건 (\(busy.joined(separator: ", ")))") }
        if !missing.isEmpty { parts.append("내 미해결 이슈에 없음 \(missing.count)건 (\(missing.joined(separator: ", ")))") }
        return parts.isEmpty ? "다시 처리할 이슈가 없어요" : parts.joined(separator: " · ")
    }
}

extension PipelineState {
    /// 다시 처리하기 전에 끝난 상태 파일을 `{key}.{시각}.prev` 로 옮겨 처음부터 잡히게 한다. 처리 중이면 그대로 두고 false.
    public static func archive(key: String, now: Date = Date(), in dir: URL = dir()) -> Bool {
        if load(key: key, in: dir)?.isActive == true { return false }
        let source = file(key: key, in: dir)
        let fm = FileManager.default
        guard fm.fileExists(atPath: source.path) else { return true }
        let format = DateFormatter()
        format.locale = Locale(identifier: "en_US_POSIX")
        format.dateFormat = "yyyyMMdd-HHmmss"
        let target = dir.appendingPathComponent("\(key).\(format.string(from: now)).prev")
        try? fm.removeItem(at: target)
        return (try? fm.moveItem(at: source, to: target)) != nil
    }
}
