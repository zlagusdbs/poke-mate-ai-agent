using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace PokeMate.Core;

/// 사이드바의 칸. 맥의 `SidebarItem` (`rawValue` 는 `Raw()`).
public enum SidebarItem { Chat, Alarms, Work, Notes, Collection, Connections, Settings }

/// 맥의 `SidebarItem` 의 정적 멤버. C# 의 enum 에는 정적 멤버를 못 붙여서 여기 둔다.
public static class SidebarItemExtensions
{
    public static IReadOnlyList<SidebarItem> AllCases { get; } = Enum.GetValues<SidebarItem>();

    public static IReadOnlyList<SidebarItem> Tabs { get; } = new[] { SidebarItem.Chat, SidebarItem.Alarms, SidebarItem.Work, SidebarItem.Notes, SidebarItem.Collection };
    public static IReadOnlyList<SidebarItem> Tools { get; } = new[] { SidebarItem.Connections, SidebarItem.Settings };
    public static SidebarItem WorkSessionsTab => SidebarItem.Work;

    /// 알림·메뉴가 "열어 달라"고 한 곳 (`open` 값)에 맞는 칸
    public static SidebarItem Target(string? open) => open == "workSessions" ? WorkSessionsTab : SidebarItem.Chat;

    public static string Raw(this SidebarItem item) => item switch
    {
        SidebarItem.Chat => "chat",
        SidebarItem.Alarms => "alarms",
        SidebarItem.Work => "work",
        SidebarItem.Notes => "notes",
        SidebarItem.Collection => "collection",
        SidebarItem.Connections => "connections",
        _ => "settings",
    };

    /// 맥의 SF Symbol 이름. Windows 화면은 이 이름을 자기 아이콘에 맞춘다.
    public static string Symbol(this SidebarItem item) => item switch
    {
        SidebarItem.Chat => "house",
        SidebarItem.Notes => "note.text",
        SidebarItem.Connections => "powerplug",
        SidebarItem.Alarms => "bell",
        SidebarItem.Work => "rectangle.stack",
        SidebarItem.Collection => "square.grid.3x3",
        _ => "gearshape",
    };

    public static string Title(this SidebarItem item) => item switch
    {
        SidebarItem.Chat => "홈",
        SidebarItem.Notes => "메모",
        SidebarItem.Connections => "연결",
        SidebarItem.Alarms => "알람",
        SidebarItem.Work => "작업",
        SidebarItem.Collection => "컬렉션",
        _ => "설정",
    };
}

/// 홈 대화의 보낼 곳. 레포를 고르면 그 레포의 작업 세션으로, 없으면 메이트에게. 저장 키는 repo·mateNotes (맥과 같음).
public sealed record ChatRouting
{
    [JsonInclude] public string? Repo { get; private set; }
    [JsonInclude] public List<string> MateNotes { get; private set; } = new();

    public ChatRouting() { }

    public ChatRouting(string? repo) => Repo = repo;

    [JsonIgnore] public bool IsMate => Repo == null;

    public void Choose(string? repo)
    {
        var trimmed = repo == null ? null : SwiftText.Trim(repo);
        Repo = string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    public void Reset()
    {
        Repo = null;
        MateNotes = new List<string>();
    }

    /// 첫 줄(비어 있지 않은) 한 줄 요약. `limit` 글자를 넘으면 자르고 …
    public static string Summary(string text, int limit = 60)
    {
        var first = text.Split(new[] { '\n', '\r', '\u000B', '\u000C', '\u0085', (char)0x2028, (char)0x2029 }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        var line = first == null ? "" : SwiftText.TrimSpaces(first);
        return SwiftText.Count(line) > limit ? SwiftText.Prefix(line, limit) + "…" : line;
    }

    public void NoteSent(string repo, string text) => MateNotes.Add($"작업 세션 {repo} 로 보냄: {Summary(text)}");

    /// 다음 메이트 메시지 앞에 붙일 [앱 기록]. 한 번 꺼내면 비운다.
    public string TakeMatePrefix()
    {
        if (MateNotes.Count == 0) return "";
        var prefix = "[앱 기록] 아래는 사용자가 이 대화에서 작업 세션으로 직접 보낸 것이다. 너에게 온 말이 아니고, 답은 그 작업 세션이 했다.\n"
                     + string.Join("\n", MateNotes.Select(n => $"- {n}")) + "\n\n";
        MateNotes = new List<string>();
        return prefix;
    }

    public bool Equals(ChatRouting? o) => o is not null && Repo == o.Repo && MateNotes.SequenceEqual(o.MateNotes);

    public override int GetHashCode() => HashCode.Combine(Repo, MateNotes.Count);
}

/// 메이트 답 끝의 "이건 이 레포 작업 세션에 물어보세요" 제안 블록.
public static class RouteSuggestion
{
    public const string Tag = "pokemate-route-suggest";

    static readonly Regex Block = new(@"\n?```" + Tag + @"[ \t]*\r?\n(.*?)```[ \t]*", RegexOptions.Singleline);

    /// 블록을 본문에서 지우고 레포 이름을 읽는다. 하위 폴더 레포는 `kb/product-kb` 처럼 `/` 로 잇는다 (WorkspaceRepos 이름).
    /// 역슬래시·드라이브(`:`)·절대 경로·`.`/`..` 칸·빈 칸·빈 이름·JSON 아님은 버린다. `운영`(레포 없는 운영 세션)도 받는다.
    public static (string Text, string? Repo) Extract(string text)
    {
        var m = Block.Match(text);
        if (!m.Success) return (text, null);
        var repo = Json.Str(Json.ParseObject(m.Groups[1].Value)?["repo"]);
        repo = repo == null ? null : SwiftText.Trim(repo);
        var clean = SwiftText.Trim(text.Remove(m.Index, m.Length));
        return (clean, IsSafeName(repo) ? repo : null);
    }

    public static bool IsSafeName(string? repo) =>
        !string.IsNullOrEmpty(repo) && !repo.Contains('\\') && !repo.Contains(':') && !repo.StartsWith('/')
        && repo.Split('/').All(part => part.Length > 0 && part != "." && part != "..");
}

/// 작업 폴더(`%USERPROFILE%\Workspace`) 아래의 git 레포.
public static class WorkspaceRepos
{
    public static string Root => Path.Combine(Paths.Home, "Workspace");

    /// 레포를 찾는 깊이. `kb/product-kb`(2), `product/org-gmarket/repo`(3) 까지.
    public const int MaxDepth = 3;

    /// `.git` 이 있는 폴더(worktree 는 `.git` 이 파일)를 MaxDepth 단계 아래까지 찾는다. 레포 안으로는 더 들어가지 않는다.
    /// 이름은 Workspace 기준 경로를 `/` 로 이은 것 (`kb/product-kb`), 이름순(숫자는 크기순). 숨김·`.` 폴더, 연결(심볼릭 링크·정션) 폴더는 뺀다. 폴더가 없으면 빈 목록.
    public static List<string> List(string? root = null, int maxDepth = MaxDepth)
    {
        var repos = new List<string>();
        Walk(new DirectoryInfo(root ?? Root), "", 1, maxDepth, repos);
        repos.Sort(NaturalCompare);
        return repos;
    }

    static void Walk(DirectoryInfo dir, string prefix, int depth, int maxDepth, List<string> repos)
    {
        IEnumerable<DirectoryInfo> children;
        try { children = dir.EnumerateDirectories().ToList(); }
        catch { return; }
        foreach (var d in children)
        {
            if (d.Name.StartsWith('.') || (d.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue;
            var name = prefix + d.Name;
            if (Directory.Exists(Path.Combine(d.FullName, ".git")) || System.IO.File.Exists(Path.Combine(d.FullName, ".git"))) repos.Add(name);
            else if (depth < maxDepth) Walk(d, name + "/", depth + 1, maxDepth, repos);
        }
    }

    /// 메뉴용 묶음: 바로 아래 레포는 Folder "" 로 맨 앞, 나머지는 상위 폴더(`kb`, `product/org-gmarket`)마다 하나. 폴더 이름순.
    public static List<(string Folder, List<string> Repos)> Group(IEnumerable<string> repos)
    {
        var groups = repos.GroupBy(r => r.Contains('/') ? r[..r.LastIndexOf('/')] : "")
            .Select(g => (Folder: g.Key, Repos: g.ToList()))
            .ToList();
        groups.Sort((a, b) => a.Folder.Length == 0 ? (b.Folder.Length == 0 ? 0 : -1) : b.Folder.Length == 0 ? 1 : NaturalCompare(a.Folder, b.Folder));
        return groups;
    }

    /// 작업 세션을 만들 수 있는 이름인지: `운영` 이거나 Workspace 아래 그 경로에 `.git` 이 있다 (메이트가 지어낸 이름 막기).
    public static bool Exists(string repo, string? root = null)
    {
        if (repo == WorkSessionBook.Operations) return true;
        if (!RouteSuggestion.IsSafeName(repo)) return false;
        var path = Path.Combine(root ?? Root, repo.Replace('/', Path.DirectorySeparatorChar));
        return Directory.Exists(Path.Combine(path, ".git")) || System.IO.File.Exists(Path.Combine(path, ".git"));
    }

    /// 레포 이름의 마지막 칸 (`kb/product-kb` → `product-kb`)
    public static string ShortName(string repo) => repo.Contains('/') ? repo[(repo.LastIndexOf('/') + 1)..] : repo;

    /// 새 작업 세션의 첫 메시지 앞에 붙이는 지시
    public static string Bootstrap(string repo, string? root = null)
    {
        if (repo == WorkSessionBook.Operations)
            return "이 작업 세션은 레포가 없는 운영 건 전용이다. 이번이 이 세션의 첫 메시지다. 아래 요청을 처리하고, 이후 이 세션에서 이미 읽은 것은 다시 읽지 않는다.\n\n";
        var path = Path.Combine(root ?? Root, repo.Replace('/', Path.DirectorySeparatorChar));
        return $"이 작업 세션은 레포 {repo} ({path}) 전용이다. 이번이 이 세션의 첫 메시지라 먼저 지식을 모은다: 레포 루트 CLAUDE.md 와 그 안에서 가리키는 문서, README, 빌드·테스트 방법, 최근 git log(20개 안팎). 읽은 것을 짧게 요약한 뒤 아래 요청을 처리한다. 이후 이 세션에서는 이미 읽은 것을 다시 읽지 않는다.\n\n";
    }

    /// Swift `localizedStandardCompare` 자리: 대소문자 무시, 숫자 덩어리는 크기로.
    static int NaturalCompare(string a, string b)
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (a[i] is >= '0' and <= '9' && b[j] is >= '0' and <= '9')
            {
                int si = i, sj = j;
                while (i < a.Length && a[i] is >= '0' and <= '9') i++;
                while (j < b.Length && b[j] is >= '0' and <= '9') j++;
                var na = a[si..i].TrimStart('0');
                var nb = b[sj..j].TrimStart('0');
                if (na.Length != nb.Length) return na.Length < nb.Length ? -1 : 1;
                var c = string.CompareOrdinal(na, nb);
                if (c != 0) return c;
            }
            else
            {
                var x = char.ToUpperInvariant(a[i]);
                var y = char.ToUpperInvariant(b[j]);
                if (x != y) return x < y ? -1 : 1;
                i++;
                j++;
            }
        }
        return (a.Length - i).CompareTo(b.Length - j);
    }
}
