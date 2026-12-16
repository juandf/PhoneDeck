using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace PhoneBox.Agent;

public sealed record GhPr(string Repo, int Number, string Title, string? Author, bool Draft, string? Review, string? Ci, long Updated)
{
    /// <summary>MERGEABLE, CONFLICTING or UNKNOWN (GitHub has not worked it out yet); null from an older snapshot.</summary>
    public string? Mergeable { get; init; }
    public int Additions { get; init; }
    public int Deletions { get; init; }
    /// <summary>The latest commit's checks, counted: passed, failed and still running (or waiting).</summary>
    public GhChecks? Checks { get; init; }
}

/// <summary>How many of a commit's checks passed, failed or are still running.</summary>
public sealed record GhChecks(int Passed, int Failed, int Pending)
{
    public int Total => Passed + Failed + Pending;
}

/// <summary>One check of a pull request's latest commit, for the widget's detail sheet.</summary>
/// <param name="State">passed, failed, pending or skipped.</param>
/// <param name="RunId">The GitHub Actions run behind it (re-run target); null for other checks and commit statuses.</param>
public sealed record GhCheck(string Name, string State, string? Workflow, long? RunId, long Started, long Finished);

/// <summary>A pull request as the detail sheet shows it, read when the sheet opens.</summary>
public sealed record GhPrDetail(string Repo, int Number, string Title, string? Author, bool Draft, string State, string? Review,
    string? Mergeable, string? Ci, int Additions, int Deletions, int Files, string? Head, string? Base, bool Mine, long Created,
    long Updated, IReadOnlyList<GhCheck> Checks);

/// <summary>An unread GitHub notification: what it is about (PullRequest, Issue, Release, ...), why it came and when.</summary>
public sealed record GhNote(string Repo, string Title, string Type, string? Reason, int Number, long Updated);

public sealed record GhSnapshot(string? User, int Notifications, IReadOnlyList<GhPr> ReviewRequests, IReadOnlyList<GhPr> MyPrs,
    long? UpdatedAt, string? Error)
{
    /// <summary>
    /// The newest unread notifications themselves (the bell shows how many there are). Empty unless a GitHub widget on an
    /// enabled page has "List the unread notifications" on (off by default): the titles can come from private repositories.
    /// </summary>
    public IReadOnlyList<GhNote> NotificationItems { get; init; } = [];
}

/// <summary>Collects a pull request and notification summary through the GitHub CLI (gh) every 3 minutes.</summary>
public sealed class GitHubMonitor(ILogger<GitHubMonitor> log, ConfigStore? config = null) : BackgroundService
{
    // The fields each row shows, for both lists. The checks are only counted here; their names come with the detail sheet.
    private const string PrFields = """
        number title isDraft reviewDecision updatedAt mergeable additions deletions
        author { login }
        repository { nameWithOwner }
        commits(last: 1) { nodes { commit { statusCheckRollup { state
          contexts(first: 100) { nodes { __typename ... on CheckRun { status conclusion } ... on StatusContext { state } } } } } } }
        """;

    private const string Query = """
        query {
          viewer {
            login
            pullRequests(states: OPEN, first: 8, orderBy: {field: UPDATED_AT, direction: DESC}) {
              nodes { ...P }
            }
          }
          search(query: "is:pr is:open archived:false review-requested:@me", type: ISSUE, first: 8) {
            nodes { ... on PullRequest { ...P } }
          }
        }
        fragment P on PullRequest {
        """ + PrFields + "}";

    /// <summary>One pull request with each check of its latest commit, for the detail sheet.</summary>
    internal const string DetailQuery = """
        query($owner: String!, $name: String!, $number: Int!) {
          repository(owner: $owner, name: $name) {
            pullRequest(number: $number) {
              number title isDraft state reviewDecision mergeable additions deletions changedFiles createdAt updatedAt
              headRefName baseRefName viewerDidAuthor
              author { login }
              repository { nameWithOwner }
              commits(last: 1) { nodes { commit { statusCheckRollup { state
                contexts(first: 100) { nodes {
                  __typename
                  ... on CheckRun { name status conclusion startedAt completedAt
                    checkSuite { workflowRun { databaseId workflow { name } } } }
                  ... on StatusContext { context state createdAt }
                } } } } } }
            }
          }
        }
        """;

    private volatile GhSnapshot? _snap;
    /// <summary>The last summary; without the notification titles while no widget asks for them.</summary>
    public GhSnapshot? Snapshot() => _snap is { NotificationItems.Count: > 0 } s && !NotesWanted ? s with { NotificationItems = [] } : _snap;

    /// <summary>Whether a GitHub widget on an enabled page lists the unread notifications (its "notifications" option).</summary>
    internal bool NotesWanted => NotesWantedBy(config?.Get());

    internal static bool NotesWantedBy(AgentConfig? c) =>
        c?.Widgets(enabledPagesOnly: true).Any(w => w.Type == "github" && w.Bool("notifications") == true) == true;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(3000, ct);
        while (!ct.IsCancellationRequested)
        {
            try { _snap = await Fetch(NotesWanted, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                log.LogDebug("github: {Msg}", ex.Message);
                _snap = (_snap ?? new GhSnapshot(null, 0, [], [], null, null)) with { Error = ex.Message };
            }
            await Wake.Delay(TimeSpan.FromMinutes(3), ct, Task.WhenAny(Wake.Pending, _kick.Task));
            _kick = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    private TaskCompletionSource _kick = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Reads GitHub again now (after an action from the phone), not at the next 3-minute round.</summary>
    public void Kick() => _kick.TrySetResult();

    /// <summary>Whether a GitHub widget on an enabled page lets the phone approve, merge and re-run checks (its "actions"
    /// option, off by default): they act on GitHub as the computer's GitHub CLI account.</summary>
    internal bool ActionsAllowed => ActionsAllowedBy(config?.Get());

    internal static bool ActionsAllowedBy(AgentConfig? c) =>
        c?.Widgets(enabledPagesOnly: true).Any(w => w.Type == "github" && w.Bool("actions") == true) == true;

    /// <summary>How a merge from the phone merges: the first such widget's "mergeMethod" (squash unless it says otherwise).</summary>
    internal static string MergeMethodOf(AgentConfig? c) =>
        c?.Widgets(enabledPagesOnly: true).Where(w => w.Type == "github" && w.Bool("actions") == true)
            .Select(w => w.Str("mergeMethod")).FirstOrDefault() switch { "merge" => "merge", "rebase" => "rebase", _ => "squash" };

    /// <summary>Only the pull requests the widget lists can be opened or acted on: the phone never names another one.</summary>
    internal GhPr? Listed(string? repo, int number) => Find(_snap, repo, number);

    internal static GhPr? Find(GhSnapshot? snap, string? repo, int number) =>
        snap is null || string.IsNullOrEmpty(repo) || number <= 0 ? null
            : snap.ReviewRequests.Concat(snap.MyPrs).FirstOrDefault(p => p.Number == number && string.Equals(p.Repo, repo, StringComparison.OrdinalIgnoreCase));

    /// <summary>The detail sheet's pull request: (status, error, detail).</summary>
    public async Task<(int Status, string? Error, GhPrDetail? Detail)> Detail(string? repo, int number, CancellationToken ct)
    {
        if (Listed(repo, number) is not { } pr) return (404, "not listed", null);
        try { return (200, null, await ReadDetail(pr.Repo, pr.Number, ct)); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { return (502, ex.Message, null); }
    }

    private static async Task<GhPrDetail?> ReadDetail(string repo, int number, CancellationToken ct)
    {
        var slash = repo.IndexOf('/');
        using var doc = JsonDocument.Parse(await Gh(["api", "graphql", "-f", "query=" + DetailQuery,
            "-f", "owner=" + repo[..slash], "-f", "name=" + repo[(slash + 1)..], "-F", "number=" + number], ct));
        return ParseDetail(doc.RootElement);
    }

    /// <summary>
    /// Approves, merges or re-runs the failed checks of a listed pull request (what = approve|merge|rerun), through the
    /// computer's GitHub CLI. Only with a GitHub widget that allows it. Returns (status, error, ran): ran counts the runs a
    /// re-run started.
    /// </summary>
    public async Task<(int Status, string? Error, int Ran)> Act(string? repo, int number, string? what, CancellationToken ct)
    {
        if (!ActionsAllowed) return (403, "off", 0);
        if (what is not ("approve" or "merge" or "rerun")) return (400, "unknown action", 0);
        if (Listed(repo, number) is not { } pr) return (404, "not listed", 0);
        try
        {
            var ran = 0;
            switch (what)
            {
                case "approve":
                    await Gh(["pr", "review", pr.Number.ToString(), "--repo", pr.Repo, "--approve"], ct);
                    break;
                case "merge":
                    await Gh(["pr", "merge", pr.Number.ToString(), "--repo", pr.Repo, "--" + MergeMethodOf(config?.Get())], ct);
                    break;
                default:
                    var detail = await ReadDetail(pr.Repo, pr.Number, ct);
                    var runs = FailedRuns(detail);
                    if (runs.Count == 0) return (409, "no failed runs", 0);
                    foreach (var id in runs)
                    {
                        await Gh(["run", "rerun", id.ToString(), "--failed", "--repo", pr.Repo], ct);
                        ran++;
                    }
                    break;
            }
            log.LogInformation("github: {What} {Repo}#{Number} from the phone", what, pr.Repo, pr.Number);
            Kick();
            return (200, null, ran);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { return (502, ex.Message, 0); }
    }

    /// <summary>The GitHub Actions runs with a failed check, each once (a few at most).</summary>
    internal static List<long> FailedRuns(GhPrDetail? d) =>
        d is null ? [] : d.Checks.Where(c => c.State == "failed" && c.RunId is > 0).Select(c => c.RunId!.Value).Distinct().Take(5).ToList();

    private static async Task<GhSnapshot> Fetch(bool withNotes, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(await Gh(["api", "graphql", "-f", "query=" + Query], ct));
        var data = doc.RootElement.GetProperty("data");
        var viewer = data.GetProperty("viewer");

        var mine = viewer.GetProperty("pullRequests").GetProperty("nodes").EnumerateArray().Select(Pr).ToList();
        var reviews = data.GetProperty("search").GetProperty("nodes").EnumerateArray()
            .Where(n => n.TryGetProperty("number", out _)).Select(Pr).ToList();

        var notifications = 0;
        IReadOnlyList<GhNote> notes = [];
        try
        {
            using var nd = JsonDocument.Parse(await Gh(["api", "notifications?per_page=50"], ct));
            notifications = nd.RootElement.GetArrayLength();
            if (withNotes) notes = ParseNotifications(nd.RootElement, 12); // only the count otherwise
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { }

        return new GhSnapshot(Str(viewer, "login"), notifications, reviews, mine, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), null)
            { NotificationItems = notes };
    }

    /// <summary>The REST notifications list (newest first) as widget rows; the number comes from the subject's API url.</summary>
    internal static List<GhNote> ParseNotifications(JsonElement list, int max)
    {
        var notes = new List<GhNote>();
        if (list.ValueKind != JsonValueKind.Array) return notes;
        foreach (var n in list.EnumerateArray())
        {
            if (notes.Count >= max) break;
            if (!n.TryGetProperty("subject", out var s) || s.ValueKind != JsonValueKind.Object) continue;
            var repo = n.TryGetProperty("repository", out var r) && r.ValueKind == JsonValueKind.Object ? Str(r, "full_name") ?? "" : "";
            var url = Str(s, "url") ?? "";
            var tail = url[(url.LastIndexOf('/') + 1)..];
            var number = (Str(s, "type") is "PullRequest" or "Issue") && int.TryParse(tail, out var num) ? num : 0;
            notes.Add(new GhNote(repo, Str(s, "title") ?? "", Str(s, "type") ?? "", Str(n, "reason"), number,
                DateTimeOffset.TryParse(Str(n, "updated_at"), out var u) ? u.ToUnixTimeMilliseconds() : 0));
        }
        return notes;
    }

    /// <summary>A pull request node of the summary query as a widget row.</summary>
    internal static GhPr Pr(JsonElement n)
    {
        var (ci, checks) = Rollup(n);
        return new GhPr(
            n.GetProperty("repository").GetProperty("nameWithOwner").GetString() ?? "",
            n.GetProperty("number").GetInt32(),
            Str(n, "title") ?? "",
            n.TryGetProperty("author", out var a) && a.ValueKind == JsonValueKind.Object ? Str(a, "login") : null,
            n.TryGetProperty("isDraft", out var d) && d.ValueKind == JsonValueKind.True,
            Str(n, "reviewDecision"), ci, Time(n, "updatedAt"))
        {
            Mergeable = Str(n, "mergeable"),
            Additions = Int(n, "additions"),
            Deletions = Int(n, "deletions"),
            Checks = checks,
        };
    }

    /// <summary>The detail query's answer; null when GitHub has no such pull request.</summary>
    internal static GhPrDetail? ParseDetail(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data) || !data.TryGetProperty("repository", out var repo)
            || repo.ValueKind != JsonValueKind.Object || !repo.TryGetProperty("pullRequest", out var n) || n.ValueKind != JsonValueKind.Object)
            return null;
        var (ci, _) = Rollup(n);
        var checks = new List<GhCheck>();
        foreach (var c in Contexts(n))
        {
            if (Str(c, "__typename") == "CheckRun")
            {
                long? run = null;
                string? workflow = null;
                if (c.TryGetProperty("checkSuite", out var suite) && suite.ValueKind == JsonValueKind.Object
                    && suite.TryGetProperty("workflowRun", out var wr) && wr.ValueKind == JsonValueKind.Object)
                {
                    if (wr.TryGetProperty("databaseId", out var id) && id.ValueKind == JsonValueKind.Number) run = id.GetInt64();
                    if (wr.TryGetProperty("workflow", out var wf) && wf.ValueKind == JsonValueKind.Object) workflow = Str(wf, "name");
                }
                checks.Add(new GhCheck(Str(c, "name") ?? "", CheckState(c), workflow, run, Time(c, "startedAt"), Time(c, "completedAt")));
            }
            else if (Str(c, "__typename") == "StatusContext")
                checks.Add(new GhCheck(Str(c, "context") ?? "", CheckState(c), null, null, Time(c, "createdAt"), 0));
        }
        // the failed ones first, then the running ones: what the sheet is opened for
        var order = new Dictionary<string, int> { ["failed"] = 0, ["pending"] = 1, ["passed"] = 2, ["skipped"] = 3 };
        checks = checks.OrderBy(c => order.GetValueOrDefault(c.State, 4)).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return new GhPrDetail(
            n.GetProperty("repository").GetProperty("nameWithOwner").GetString() ?? "",
            n.GetProperty("number").GetInt32(), Str(n, "title") ?? "",
            n.TryGetProperty("author", out var a) && a.ValueKind == JsonValueKind.Object ? Str(a, "login") : null,
            n.TryGetProperty("isDraft", out var d) && d.ValueKind == JsonValueKind.True,
            Str(n, "state") ?? "OPEN", Str(n, "reviewDecision"), Str(n, "mergeable"), ci,
            Int(n, "additions"), Int(n, "deletions"), Int(n, "changedFiles"), Str(n, "headRefName"), Str(n, "baseRefName"),
            n.TryGetProperty("viewerDidAuthor", out var m) && m.ValueKind == JsonValueKind.True,
            Time(n, "createdAt"), Time(n, "updatedAt"), checks);
    }

    /// <summary>passed, failed, pending or skipped, for a check run or a commit status.</summary>
    internal static string CheckState(JsonElement c)
    {
        if (Str(c, "__typename") == "StatusContext")
            return Str(c, "state") switch { "SUCCESS" => "passed", "FAILURE" or "ERROR" => "failed", _ => "pending" };
        if (Str(c, "status") != "COMPLETED") return "pending";
        return Str(c, "conclusion") switch
        {
            "SUCCESS" or "NEUTRAL" => "passed",
            "SKIPPED" or "STALE" => "skipped",
            _ => "failed", // FAILURE, TIMED_OUT, CANCELLED, ACTION_REQUIRED, STARTUP_FAILURE
        };
    }

    private static IEnumerable<JsonElement> Contexts(JsonElement n)
    {
        if (RollupOf(n) is not { } r || !r.TryGetProperty("contexts", out var cx) || cx.ValueKind != JsonValueKind.Object
            || !cx.TryGetProperty("nodes", out var nodes) || nodes.ValueKind != JsonValueKind.Array)
            yield break;
        foreach (var c in nodes.EnumerateArray()) if (c.ValueKind == JsonValueKind.Object) yield return c;
    }

    private static JsonElement? RollupOf(JsonElement n) =>
        n.TryGetProperty("commits", out var cm) && cm.ValueKind == JsonValueKind.Object && cm.TryGetProperty("nodes", out var nodes)
        && nodes.ValueKind == JsonValueKind.Array && nodes.GetArrayLength() > 0
        && nodes[0].TryGetProperty("commit", out var commit) && commit.ValueKind == JsonValueKind.Object
        && commit.TryGetProperty("statusCheckRollup", out var r) && r.ValueKind == JsonValueKind.Object ? r : null;

    /// <summary>The latest commit's overall CI state and its checks counted; (null, null) for a commit without checks.</summary>
    private static (string? Ci, GhChecks? Checks) Rollup(JsonElement n)
    {
        if (RollupOf(n) is not { } r) return (null, null);
        int passed = 0, failed = 0, pending = 0;
        foreach (var c in Contexts(n))
            switch (CheckState(c))
            {
                case "passed": passed++; break;
                case "failed": failed++; break;
                case "pending": pending++; break;
            }
        return (Str(r, "state"), passed + failed + pending > 0 ? new GhChecks(passed, failed, pending) : null);
    }

    private static int Int(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : 0;

    private static long Time(JsonElement e, string p) => DateTimeOffset.TryParse(Str(e, p), out var u) ? u.ToUnixTimeMilliseconds() : 0;

    internal static Task<string> Gh(string[] args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("gh");
        foreach (var a in args) psi.ArgumentList.Add(a);
        return RunGh(psi, ct);
    }

    // gh writes UTF-8 whatever the console's code page. Left unset, the Windows agent decodes it with a legacy code page,
    // so "relatório" in a pull request title showed as "relatÃ³rio" (#1203). Only gh is pinned here: other tools run
    // through ToolProcess, such as netstat, can write the system code page.
    private static readonly UTF8Encoding GhEncoding = new(encoderShouldEmitUTF8Identifier: false);

    internal static async Task<string> RunGh(ProcessStartInfo psi, CancellationToken ct)
    {
        psi.StandardOutputEncoding ??= GhEncoding;
        psi.StandardErrorEncoding ??= GhEncoding;
        var result = await ToolProcess.RunAsync(psi, TimeSpan.FromSeconds(20), ct);
        if (result.ExitCode != 0) throw new InvalidOperationException("gh: " + result.Error.Trim().Split('\n')[0]);
        return result.Output;
    }

    private static string? Str(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
