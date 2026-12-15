using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

// The GitHub widget's detail sheet and its actions: checks counted per row, each check in the sheet, and the guards on
// approve, merge and re-run (an opt-in widget option, and only pull requests the widget lists).
public sealed class GitHubActionsTests
{
    private const string Node = """
        {"number":7,"title":"Faster uploads","isDraft":false,"reviewDecision":"APPROVED","updatedAt":"2026-12-01T10:00:00Z",
         "mergeable":"CONFLICTING","additions":120,"deletions":8,"author":{"login":"me"},"repository":{"nameWithOwner":"me/app"},
         "commits":{"nodes":[{"commit":{"statusCheckRollup":{"state":"FAILURE","contexts":{"nodes":[
           {"__typename":"CheckRun","status":"COMPLETED","conclusion":"SUCCESS"},
           {"__typename":"CheckRun","status":"COMPLETED","conclusion":"FAILURE"},
           {"__typename":"CheckRun","status":"COMPLETED","conclusion":"SKIPPED"},
           {"__typename":"CheckRun","status":"IN_PROGRESS","conclusion":null},
           {"__typename":"StatusContext","state":"SUCCESS"}]}}}}]}}
        """;

    [Fact]
    public void ARowCountsItsChecks()
    {
        using var doc = JsonDocument.Parse(Node);
        var pr = GitHubMonitor.Pr(doc.RootElement);
        Assert.Equal(("me/app", 7, "me", "APPROVED", "FAILURE"), (pr.Repo, pr.Number, pr.Author, pr.Review, pr.Ci));
        Assert.Equal(("CONFLICTING", 120, 8), (pr.Mergeable, pr.Additions, pr.Deletions));
        Assert.Equal(new GhChecks(2, 1, 1), pr.Checks); // a skipped check counts as neither
    }

    [Fact]
    public void ACommitWithoutChecksHasNoCount()
    {
        using var doc = JsonDocument.Parse("""
            {"number":3,"title":"Docs","isDraft":true,"updatedAt":"2026-12-01T10:00:00Z","repository":{"nameWithOwner":"me/app"},
             "commits":{"nodes":[{"commit":{"statusCheckRollup":null}}]}}
            """);
        var pr = GitHubMonitor.Pr(doc.RootElement);
        Assert.True(pr.Draft);
        Assert.Null(pr.Ci);
        Assert.Null(pr.Checks);
        Assert.Null(pr.Author);
    }

    [Fact]
    public void TheDetailListsEachCheckFailedFirst()
    {
        using var doc = JsonDocument.Parse("""
            {"data":{"repository":{"pullRequest":{"number":7,"title":"Faster uploads","isDraft":false,"state":"OPEN",
              "reviewDecision":null,"mergeable":"MERGEABLE","additions":1,"deletions":2,"changedFiles":3,
              "createdAt":"2026-11-30T10:00:00Z","updatedAt":"2026-12-01T10:00:00Z","headRefName":"fast","baseRefName":"main",
              "viewerDidAuthor":true,"author":{"login":"me"},"repository":{"nameWithOwner":"me/app"},
              "commits":{"nodes":[{"commit":{"statusCheckRollup":{"state":"FAILURE","contexts":{"nodes":[
                {"__typename":"CheckRun","name":"lint","status":"COMPLETED","conclusion":"SUCCESS","startedAt":"2026-12-01T10:00:00Z","completedAt":"2026-12-01T10:01:00Z","checkSuite":{"workflowRun":{"databaseId":11,"workflow":{"name":"CI"}}}},
                {"__typename":"CheckRun","name":"test","status":"COMPLETED","conclusion":"TIMED_OUT","startedAt":"2026-12-01T10:00:00Z","completedAt":"2026-12-01T10:09:00Z","checkSuite":{"workflowRun":{"databaseId":11,"workflow":{"name":"CI"}}}},
                {"__typename":"CheckRun","name":"e2e","status":"COMPLETED","conclusion":"FAILURE","startedAt":null,"completedAt":null,"checkSuite":{"workflowRun":{"databaseId":12,"workflow":{"name":"E2E"}}}},
                {"__typename":"CheckRun","name":"external","status":"QUEUED","conclusion":null,"checkSuite":{"workflowRun":null}},
                {"__typename":"StatusContext","context":"deploy/preview","state":"PENDING","createdAt":"2026-12-01T10:00:00Z"}]}}}}]}}}}}
            """);
        var d = GitHubMonitor.ParseDetail(doc.RootElement)!;
        Assert.Equal(("me/app", 7, "fast", "main", true, 3), (d.Repo, d.Number, d.Head, d.Base, d.Mine, d.Files));
        Assert.Equal(["e2e", "test", "deploy/preview", "external", "lint"], d.Checks.Select(c => c.Name));
        Assert.Equal(["failed", "failed", "pending", "pending", "passed"], d.Checks.Select(c => c.State));
        Assert.Equal("CI", d.Checks[1].Workflow);
        Assert.Null(d.Checks[3].RunId);
        Assert.Equal([12L, 11L], GitHubMonitor.FailedRuns(d)); // each run once
    }

    [Fact]
    public void AMissingPullRequestReadsAsNone()
    {
        using var doc = JsonDocument.Parse("""{"data":{"repository":{"pullRequest":null}}}""");
        Assert.Null(GitHubMonitor.ParseDetail(doc.RootElement));
        Assert.Empty(GitHubMonitor.FailedRuns(null));
    }

    [Fact]
    public void OnlyListedPullRequestsAreFound()
    {
        var snap = new GhSnapshot("me", 0, [new GhPr("org/lib", 5, "Fix", "you", false, null, null, 0)],
            [new GhPr("me/app", 7, "Faster", "me", false, null, null, 0)], 0, null);
        Assert.Equal("Fix", GitHubMonitor.Find(snap, "ORG/lib", 5)?.Title);
        Assert.Equal("Faster", GitHubMonitor.Find(snap, "me/app", 7)?.Title);
        Assert.Null(GitHubMonitor.Find(snap, "me/app", 5));
        Assert.Null(GitHubMonitor.Find(snap, "other/app", 7));
        Assert.Null(GitHubMonitor.Find(snap, null, 7));
        Assert.Null(GitHubMonitor.Find(null, "me/app", 7));
    }

    [Theory]
    [InlineData(null, null, false, "squash")]
    [InlineData(false, "merge", false, "squash")]
    [InlineData(true, null, true, "squash")]
    [InlineData(true, "rebase", true, "rebase")]
    [InlineData(true, "merge", true, "merge")]
    [InlineData(true, "fast-forward", true, "squash")]
    public void ActionsAreTheWidgetsChoice(bool? actions, string? method, bool allowed, string expected)
    {
        var options = new Dictionary<string, object>();
        if (actions is { } on) options["actions"] = on;
        if (method is not null) options["mergeMethod"] = method;
        var cfg = Config(options, enabled: true).Get();
        Assert.Equal(allowed, GitHubMonitor.ActionsAllowedBy(cfg));
        Assert.Equal(expected, GitHubMonitor.MergeMethodOf(cfg));
    }

    [Fact]
    public void AWidgetOnADisabledPageAllowsNothing()
    {
        var cfg = Config(new Dictionary<string, object> { ["actions"] = true }, enabled: false).Get();
        Assert.False(GitHubMonitor.ActionsAllowedBy(cfg));
    }

    [Fact]
    public async Task ActingNeedsTheOption()
    {
        var gh = new GitHubMonitor(Microsoft.Extensions.Logging.Abstractions.NullLogger<GitHubMonitor>.Instance,
            Config(new Dictionary<string, object>(), enabled: true));
        Assert.Equal(403, (await gh.Act("me/app", 7, "merge", CancellationToken.None)).Status);
        var on = new GitHubMonitor(Microsoft.Extensions.Logging.Abstractions.NullLogger<GitHubMonitor>.Instance,
            Config(new Dictionary<string, object> { ["actions"] = true }, enabled: true));
        Assert.Equal(400, (await on.Act("me/app", 7, "delete", CancellationToken.None)).Status);
        Assert.Equal(404, (await on.Act("me/app", 7, "merge", CancellationToken.None)).Status); // nothing listed yet
        Assert.Equal(404, (await on.Detail("me/app", 7, CancellationToken.None)).Status);
    }

    private static ConfigStore Config(Dictionary<string, object> options, bool enabled)
    {
        var dir = Directory.CreateTempSubdirectory("pb-ghactions-").FullName;
        var path = Path.Combine(dir, "config.json");
        // a second, enabled page without the widget: a config with no enabled page at all gets its first one turned on
        File.WriteAllText(path, JsonSerializer.Serialize(new { pages = new object[] {
            new { id = "p", title = "p", enabled, widgets = new[] { new { id = "g", type = "github", x = 0, y = 0, w = 5, h = 6, options } } },
            new { id = "q", title = "q", enabled = true, widgets = Array.Empty<object>() } } }));
        return new ConfigStore(path);
    }
}
