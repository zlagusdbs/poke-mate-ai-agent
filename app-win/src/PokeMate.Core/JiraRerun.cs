using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace PokeMate.Core;

/// 메이트 답 끝의 "이 Jira 이슈들을 자동 처리로 다시 돌릴까요" 제안 블록. 맥 `RerunSuggestion`
public static class RerunSuggestion
{
    public const string Tag = "pokemate-rerun";
    /// 한 번에 다시 돌릴 수 있는 이슈 수
    public const int Limit = 20;

    static readonly Regex Block = new(@"\n?```" + Tag + @"[ \t]*\r?\n(.*?)```[ \t]*", RegexOptions.Singleline);
    static readonly Regex IssueKey = new(@"^[A-Z][A-Z0-9_]*-[0-9]+$");

    /// 블록을 본문에서 지우고 이슈 키를 읽는다. 대문자로 맞추고, 키 모양이 아닌 것·중복은 버리고, Limit 개까지.
    public static (string Text, List<string> Keys) Extract(string text)
    {
        var m = Block.Match(text);
        if (!m.Success) return (text, new List<string>());
        var clean = SwiftText.Trim(text.Remove(m.Index, m.Length));
        var keys = new List<string>();
        if (Json.ParseObject(m.Groups[1].Value)?["keys"] is JsonArray array)
            foreach (var node in array)
            {
                var key = SwiftText.Trim(Json.Str(node) ?? "").ToUpperInvariant();
                if (IssueKey.IsMatch(key) && !keys.Contains(key) && keys.Count < Limit) keys.Add(key);
            }
        return (clean, keys);
    }

    /// [다시 처리] 결과 한 줄
    public static string Summary(IReadOnlyList<string> started, IReadOnlyList<string> busy, IReadOnlyList<string> missing)
    {
        var parts = new List<string>();
        if (started.Count > 0) parts.Add($"다시 처리 시작 {started.Count}건");
        if (busy.Count > 0) parts.Add($"처리 중이라 건너뜀 {busy.Count}건 ({string.Join(", ", busy)})");
        if (missing.Count > 0) parts.Add($"내 미해결 이슈에 없음 {missing.Count}건 ({string.Join(", ", missing)})");
        return parts.Count == 0 ? "다시 처리할 이슈가 없어요" : string.Join(" · ", parts);
    }
}
