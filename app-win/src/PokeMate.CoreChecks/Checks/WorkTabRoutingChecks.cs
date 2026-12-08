using System.Text;
using System.Text.Json;
using PokeMate.Core;

namespace PokeMate.CoreChecks;

// MARK: 작업 탭·보낼 곳
public static class WorkTabRoutingChecks
{
    public static void Run()
    {
        var tabs = SidebarItemExtensions.Tabs;
        Check.That(tabs.SequenceEqual(new[] { SidebarItem.Chat, SidebarItem.Alarms, SidebarItem.Work, SidebarItem.Notes, SidebarItem.Collection })
                   && tabs.Select(t => t.Title()).SequenceEqual(new[] { "홈", "알람", "작업", "메모", "컬렉션" }), "tab: 홈 | 알람 | 작업 | 메모 | 컬렉션");
        Check.That(SidebarItemExtensions.Target("workSessions") == SidebarItem.Work && SidebarItemExtensions.WorkSessionsTab == SidebarItem.Work && SidebarItemExtensions.Target(null) == SidebarItem.Chat,
                   "tab: 문맥 알림·새 세션으로 바꾸기는 작업 탭으로");
        Check.That(SidebarItemExtensions.Tools.SequenceEqual(new[] { SidebarItem.Connections, SidebarItem.Settings }) && SidebarItem.Connections.Title() == "연결" && SidebarItem.Settings.Title() == "설정"
                   && SidebarItemExtensions.AllCases.Count == 7, "tab: 연결·설정은 도구 칸");

        var routing = new ChatRouting();
        Check.That(routing.IsMate && routing.Repo == null, "route: 기본은 메이트");
        routing.Choose(" sample-shop-price-service ");
        routing.NoteSent("sample-shop-price-service", "가격 API 타임아웃 설정 어디 있어?\n둘째 줄");
        var saved = Json.Serialize(routing);
        var restored = Json.Deserialize<ChatRouting>(saved);
        Check.That(restored?.Repo == "sample-shop-price-service" && restored.MateNotes.SequenceEqual(new[] { "작업 세션 sample-shop-price-service 로 보냄: 가격 API 타임아웃 설정 어디 있어?" }),
                   "route: 고른 보낼 곳·메이트 기록 줄은 저장 뒤에도 유지");
        Check.That(saved.Contains("\"repo\"") && saved.Contains("\"mateNotes\"") && Json.Deserialize<ChatRouting>("""{"repo":"r","mateNotes":["a"]}""") is { Repo: "r" } r && r.MateNotes.Count == 1,
                   "route: 저장 키는 repo·mateNotes (맥과 같음)");
        var taken = restored!;
        var prefix = taken.TakeMatePrefix();
        Check.That(prefix.Contains("[앱 기록]") && prefix.Contains("작업 세션 sample-shop-price-service 로 보냄") && taken.MateNotes.Count == 0 && taken.Repo == "sample-shop-price-service",
                   "route: 메이트 기록 줄은 다음 메이트 메시지 앞에 한 번만, 보낼 곳은 그대로");
        Check.That(taken.TakeMatePrefix().Length == 0, "route: 두 번째엔 붙이지 않음");
        routing.Reset();
        Check.That(routing.IsMate && routing.MateNotes.Count == 0, "route: 새 대화면 메이트로");
        routing.Choose("  ");
        Check.That(routing.IsMate, "route: 빈 이름은 메이트");
        Check.That(new System.Globalization.StringInfo(ChatRouting.Summary(new string((char)0xAC00, 70))).LengthInTextElements == 61, "route: 요약은 60자 + …");
        Check.That(ChatRouting.Summary("\r\n  첫 줄  \r\n둘째") == "첫 줄", "route: 요약은 CRLF 도 줄바꿈으로, 첫 글 줄만");

        var message = new ChatMessage(ChatMessage.RoleKind.Assistant, "답") { Session = "r", RouteSuggest = "r" };
        var decoded = Json.Deserialize<ChatMessage>(Json.Serialize(message));
        Check.That(decoded?.Session == "r" && decoded.RouteSuggest == "r" && decoded.RouteSent == false, "route: 말풍선 세션 라벨·제안 저장");
        var old = Json.Deserialize<ChatMessage>("""{"id":"6F9619FF-8B86-D011-B42D-00C04FC964FF","role":"user","text":"a","date":0}""");
        Check.That(old != null && old.Session == null && old.RouteSuggest == null, "route: 예전 대화 기록도 읽음");

        var suggested = RouteSuggestion.Extract("타임아웃은 설정 파일에 있어요.\n\n```pokemate-route-suggest\n{\"repo\": \"sample-shop-price-service\"}\n```\n");
        Check.That(suggested.Repo == "sample-shop-price-service" && suggested.Text == "타임아웃은 설정 파일에 있어요.", "suggest: 블록 읽고 본문에서 지움");
        Check.That(RouteSuggestion.Extract("그냥 답").Repo == null && RouteSuggestion.Extract("그냥 답").Text == "그냥 답", "suggest: 블록 없으면 그대로");
        var bad = RouteSuggestion.Extract("답\n```pokemate-route-suggest\n{\"repo\": \"../etc\"}\n```");
        Check.That(bad.Repo == null && bad.Text == "답", "suggest: 경로가 섞인 이름은 버림");
        Check.That(RouteSuggestion.Extract("답\n```pokemate-route-suggest\n{\"repo\": \"..\\\\etc\"}\n```").Repo == null, "suggest: 역슬래시가 섞인 이름도 버림 (Windows 경로)");
        Check.That(RouteSuggestion.Extract("답\n```pokemate-route-suggest\nnot json\n```").Repo == null, "suggest: JSON 아니면 버림");
        string? Suggest(string name) => RouteSuggestion.Extract("답\n```pokemate-route-suggest\n{\"repo\": \"" + name + "\"}\n```").Repo;
        Check.That(Suggest("product/org-gmarket/item-oc-batch") == "product/org-gmarket/item-oc-batch" && Suggest("운영") == "운영", "suggest: 하위 폴더 레포 이름·운영 세션은 받음");
        Check.That(new[] { "/etc", "a//b", "kb/../x", "kb/./x", "product:pm", "C:/w", "kb/" }.All(n => Suggest(n) == null), "suggest: 절대 경로·빈 칸·./..·역할 세션 키·드라이브는 버림");
        Check.That(WorkRoute.Extract("```pokemate-route-suggest\n{\"repo\":\"x\"}\n```") == null, "suggest: 자동 처리 레포 정하기 블록과 섞이지 않음");
        Check.That(RouteSuggestion.Extract("타임아웃은 설정 파일에 있어요.\r\n\r\n```pokemate-route-suggest\r\n{\"repo\": \"sample-shop-price-service\"}\r\n```\r\n").Repo == "sample-shop-price-service",
                   "suggest: CRLF 줄 끝의 블록도 읽음");

        var rerun = RerunSuggestion.Extract("다시 돌릴게요.\r\n\r\n```pokemate-rerun\r\n{\"keys\": [\" esmdev-12697 \", \"ESMDEV-12503\", \"ESMDEV-12697\", \"../x\", 7, \"ESMDEV\"]}\r\n```\r\n");
        Check.That(rerun.Text == "다시 돌릴게요." && rerun.Keys.SequenceEqual(new[] { "ESMDEV-12697", "ESMDEV-12503" }), "rerun: 블록 읽고 본문에서 지움, 키는 대문자·중복·키 모양 아님 버림");
        Check.That(RerunSuggestion.Extract("답").Keys.Count == 0 && RerunSuggestion.Extract("답\n```pokemate-rerun\nnot json\n```").Keys.Count == 0, "rerun: 블록 없거나 JSON 아니면 키 없음");
        var many = "{\"keys\": [" + string.Join(",", Enumerable.Range(1, 30).Select(i => $"\"A-{i}\"")) + "]}";
        Check.That(RerunSuggestion.Extract("답\n```pokemate-rerun\n" + many + "\n```").Keys.Count == RerunSuggestion.Limit, "rerun: 한 번에 20개까지");
        Check.That(RouteSuggestion.Extract("답\n```pokemate-rerun\n{\"keys\":[\"A-1\"]}\n```").Repo == null, "rerun: 보낼 곳 제안 블록과 섞이지 않음");
        Check.That(RerunSuggestion.Summary(new[] { "A-1", "A-2" }, new[] { "A-3" }, new[] { "A-4" }) == "다시 처리 시작 2건 · 처리 중이라 건너뜀 1건 (A-3) · 내 미해결 이슈에 없음 1건 (A-4)"
                   && RerunSuggestion.Summary(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>()) == "다시 처리할 이슈가 없어요", "rerun: 결과 한 줄");
        var rerunMessage = Json.Deserialize<ChatMessage>(Json.Serialize(new ChatMessage(ChatMessage.RoleKind.Assistant, "답") { Rerun = new() { "A-1" }, RerunResult = "다시 처리 시작 1건" }));
        Check.That(rerunMessage?.Rerun.SequenceEqual(new[] { "A-1" }) == true && rerunMessage.RerunResult == "다시 처리 시작 1건", "rerun: 말풍선 제안·결과 저장");

        var pipeDir = Check.TempDir("pm-rerun");
        var at = DateTimeOffset.Parse("2026-12-01T09:30:00+09:00");
        var done = new PipelineState("A-1", "t", "e", "d", "r", 30, at) { Stage = PipelineState.StageKind.Done };
        File.WriteAllText(PipelineState.File("A-1", pipeDir), JsonSerializer.Serialize(done, Json.Iso8601));
        var busyState = new PipelineState("A-2", "t", "e", "d", "r", 30, at) { Stage = PipelineState.StageKind.Dev };
        File.WriteAllText(PipelineState.File("A-2", pipeDir), JsonSerializer.Serialize(busyState, Json.Iso8601));
        Check.That(PipelineState.Load("A-1", pipeDir) != null && PipelineState.Archive("A-1", at, pipeDir) && PipelineState.Load("A-1", pipeDir) == null
                   && File.Exists(Path.Combine(pipeDir, "A-1.20261201-093000.prev")) && PipelineState.ArrivalOf(PipelineState.Load("A-1", pipeDir)) is PipelineState.Arrival.Start,
                   "rerun: 끝난 처리 기록은 .prev 로 옮겨 처음부터 잡힘");
        Check.That(!PipelineState.Archive("A-2", at, pipeDir) && PipelineState.Load("A-2", pipeDir) != null, "rerun: 처리 중인 티켓은 그대로 둠");
        Check.That(PipelineState.Archive("A-9", at, pipeDir) && PipelineState.LoadAll(pipeDir).Count == 1, "rerun: 기록 없으면 그냥 진행, .prev 는 목록에 안 나옴");
        Check.Remove(pipeDir);

        var t0 = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var book = new WorkSessionBook();
        Check.That(book.AddEmpty("r", t0) && !book.AddEmpty("r", t0) && book.ResumeId("r") == null, "new: 빈 세션 만들기, 같은 레포는 한 번만, resume 없음");
        book.Record("r", "s1", null, null, t0);
        Check.That(book.Sessions["r"].Id == "s1" && book.Archived.Count == 0 && book.ResumeId("r") == "s1", "new: 첫 실행 세션 id 를 그대로 이어받음 (보관 안 함)");
        var deleting = new WorkSessionBook();
        deleting.Record("d", "s1", null, null, t0);
        deleting.Replace("d", "s2", "s1", t0);
        deleting.Record("keep", "k1", null, null, t0);
        deleting.Archive("keep");
        Check.That(deleting.Delete("d") && !deleting.Sessions.ContainsKey("d") && deleting.Archived.All(a => a.Repo == "keep") && deleting.Archived.Count == 1
                   && deleting.ResumeId("d") == null && !deleting.Delete("d") && !deleting.Delete("없음"), "delete: 세션과 보관 기록을 함께 지우고 다른 레포는 그대로");
        Check.That(deleting.Delete("keep") && deleting.Archived.Count == 0, "delete: 보관만 남은 세션도 지움");
        Check.That(WorkspaceRepos.Bootstrap("r", @"C:\w").Contains(@"C:\w\r") && WorkspaceRepos.Bootstrap("r").Contains("CLAUDE.md"), "new: 첫 메시지에 지식 모으기 지시");
        Check.That(WorkspaceRepos.Bootstrap(WorkSessionBook.Operations).Contains("레포가 없는 운영 건 전용") && !WorkspaceRepos.Bootstrap(WorkSessionBook.Operations).Contains("CLAUDE.md"), "new: 운영 세션은 레포 지식 모으기 없음");
        Check.That(WorkspaceRepos.Root == Path.Combine(Paths.Home, "Workspace"), "new: 작업 폴더는 홈의 Workspace");

        var tmp = Check.TempDir("pm-repos");
        foreach (var name in new[] { "b-repo", "a-repo", "plain", "repo10", "repo2" }) Directory.CreateDirectory(Path.Combine(tmp, name));
        foreach (var name in new[] { "b-repo", "a-repo" }) Directory.CreateDirectory(Path.Combine(tmp, name, ".git"));
        Check.That(WorkspaceRepos.List(tmp).SequenceEqual(new[] { "a-repo", "b-repo" }), "new: ~/Workspace 아래 git 레포만 이름순");
        foreach (var name in new[] { "repo10", "repo2" }) File.WriteAllText(Path.Combine(tmp, name, ".git"), "gitdir: ../elsewhere");   // worktree 는 .git 이 파일
        Check.That(WorkspaceRepos.List(tmp).SequenceEqual(new[] { "a-repo", "b-repo", "repo2", "repo10" }), "new: .git 이 파일인 worktree 도 레포, 숫자는 크기순 (repo2 < repo10)");
        Check.That(WorkspaceRepos.List(Path.Combine(tmp, "없음")).Count == 0, "new: 폴더가 없으면 빈 목록");
        Directory.CreateDirectory(Path.Combine(tmp, "kb", "product-kb", ".git"));
        Directory.CreateDirectory(Path.Combine(tmp, "product", "org-b", "item-api", ".git"));
        Directory.CreateDirectory(Path.Combine(tmp, "product", "org-a", "deal-api", ".git"));
        Directory.CreateDirectory(Path.Combine(tmp, "a-repo", "inner", ".git"));
        Directory.CreateDirectory(Path.Combine(tmp, "deep", "x", "y", "z", ".git"));
        Directory.CreateDirectory(Path.Combine(tmp, ".hidden", "r", ".git"));
        var nested = WorkspaceRepos.List(tmp);
        Check.That(nested.SequenceEqual(new[] { "a-repo", "b-repo", "kb/product-kb", "product/org-a/deal-api", "product/org-b/item-api", "repo2", "repo10" }),
                   "new: 하위 폴더 레포는 3단계까지 경로 이름, 레포 안·4단계·숨김 폴더는 안 봄");
        var groups = WorkspaceRepos.Group(nested);
        Check.That(groups.Select(g => g.Folder).SequenceEqual(new[] { "", "kb", "product/org-a", "product/org-b" }) && groups[0].Repos.Count == 4,
                   "new: 메뉴 묶음은 바로 아래 레포 먼저, 그다음 상위 폴더 이름순");
        Check.That(WorkspaceRepos.Exists("kb/product-kb", tmp) && WorkspaceRepos.Exists(WorkSessionBook.Operations, tmp) && !WorkspaceRepos.Exists("kb/없음", tmp)
                   && !WorkspaceRepos.Exists("kb", tmp) && !WorkspaceRepos.Exists("../x", tmp), "new: 보낼 수 있는 레포는 .git 이 있는 경로나 운영만");
        Check.That(WorkspaceRepos.ShortName("product/org-a/deal-api") == "deal-api" && WorkspaceRepos.ShortName("a-repo") == "a-repo", "new: 메뉴에는 레포 이름 마지막 칸");
        Check.That(WorkspaceRepos.Bootstrap("kb/product-kb", @"C:\w").Contains(@"C:\w\kb\product-kb"), "new: 하위 폴더 레포 경로는 역슬래시로 이어 알려 줌");
        Check.Remove(tmp);

        var lines = string.Join("\n",
            """{"type":"assistant","timestamp":"2026-10-31T23:00:00.000Z","message":{"id":"m1","model":"x","usage":{"input_tokens":100,"output_tokens":0}}}""",
            """{"type":"assistant","timestamp":"2026-11-02T01:00:00.000Z","message":{"id":"m2","model":"x","usage":{"input_tokens":7,"output_tokens":3}}}""");
        var since = DateTimeOffset.Parse("2026-11-01T00:00:00Z");
        Check.That(TranscriptUsage.Total(lines, since).Usage.Total == 10 && TranscriptUsage.Total(lines).Usage.Total == 110, "month: 이번 달 토큰은 기록 시각으로 거름");
    }
}
