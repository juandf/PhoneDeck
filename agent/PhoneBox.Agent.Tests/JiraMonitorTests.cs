using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PhoneBox.Agent;
using Xunit;

public sealed class JiraMonitorTests : IDisposable
{
    private const string TokenA = "ATATT-affinity-token";
    private const string TokenB = "ATATT-armi-token";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pb-jira-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTime _time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000));
    private readonly FakeJira _jira = new();
    private readonly ListLogger<JiraMonitor> _log = new();

    public JiraMonitorTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private static object Site(string id, string name, string url, string email, string? token, string? jql = null) =>
        new { id, name, url, email, token, jql };

    private static string Json(bool enabled = true, bool widget = true, object[]? sites = null) =>
        JsonSerializer.Serialize(new
        {
            jira = new
            {
                enabled,
                sites = sites ??
                [
                    Site("affinity", "Affinity", "affinity.atlassian.net", "juan@affinity.example", TokenA),
                    Site("armi", "Armi", "https://armi.atlassian.net/jira/your-work", "juan@armi.example", TokenB),
                ],
            },
            pages = new[]
            {
                new { id = "home", title = "Home", enabled = true, widgets = Array.Empty<object>() },
                new { id = "p", title = "P", enabled = true, widgets = widget ? new object[] { new { id = "j", type = "jira", x = 0, y = 0, w = 4, h = 4 } } : [] },
            },
        });

    private (ConfigStore Store, JiraMonitor Monitor) Start(string json)
    {
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, json);
        var store = new ConfigStore(path);
        return (store, new JiraMonitor(store, _log, _jira, _time));
    }

    private static JsonObject Issue(string key, string summary, string category, string status, string priorityId = "3", string updated = "2027-01-15T10:00:00.000+0100") => new()
    {
        ["key"] = key,
        ["fields"] = new JsonObject
        {
            ["summary"] = summary,
            ["status"] = new JsonObject { ["name"] = status, ["statusCategory"] = new JsonObject { ["key"] = category } },
            ["priority"] = new JsonObject { ["id"] = priorityId, ["name"] = "P" + priorityId },
            ["issuetype"] = new JsonObject { ["name"] = "Task" },
            ["project"] = new JsonObject { ["name"] = "Proj" },
            ["updated"] = updated,
        },
    };

    [Fact]
    public async Task ReadsBothSitesWithTheirOwnCredentialsAndOrdersTheIssues()
    {
        _jira.Issues["affinity.atlassian.net"] = [Issue("AF-1", "Low prio", "new", "To Do", "5"), Issue("AF-2", "Urgent", "new", "To Do", "1")];
        _jira.Issues["armi.atlassian.net"] = [Issue("AR-7", "Doing it", "indeterminate", "In Progress", "4")];
        var (_, monitor) = Start(Json());

        await monitor.Tick(CancellationToken.None);

        var searches = _jira.Calls.Where(c => c.Uri.AbsolutePath == "/rest/api/3/search/jql").ToList();
        Assert.Equal(2, _jira.Calls.Count(c => c.Uri.AbsolutePath == "/rest/api/3/myself"));
        Assert.Equal(2, searches.Count);
        var a = searches.Single(c => c.Uri.Host == "affinity.atlassian.net");
        var b = searches.Single(c => c.Uri.Host == "armi.atlassian.net");
        Assert.Equal("https", a.Uri.Scheme);
        Assert.Equal(Basic("juan@affinity.example", TokenA), a.Auth);
        Assert.Equal(Basic("juan@armi.example", TokenB), b.Auth);
        Assert.Contains(Uri.EscapeDataString(JiraMonitor.DefaultJql), a.Uri.Query);

        var snap = monitor.Snapshot();
        Assert.Equal(["AR-7", "AF-2", "AF-1"], snap.Issues.Select(i => i.Key));
        Assert.Equal("armi", snap.Issues[0].Site);
        Assert.Equal(["affinity", "armi"], snap.Sites.Select(s => s.Id));
        Assert.All(snap.Sites, s => Assert.Null(s.Error));
        // nothing that identifies the account or carries the token goes to the phone
        var json = JsonSerializer.Serialize(snap);
        Assert.DoesNotContain(TokenA, json);
        Assert.DoesNotContain("@", json);
        Assert.DoesNotContain("atlassian.net", json);
    }

    [Fact]
    public async Task CredentialsJiraTakesForAnAnonymousUserListNothing()
    {
        // Jira Cloud answers a search with a wrong token as anonymous: other people's public issues must not show
        _jira.Anonymous.Add("affinity.atlassian.net");
        _jira.Issues["affinity.atlassian.net"] = [Issue("AF-1", "Someone else's", "new", "To Do")];
        _jira.Issues["armi.atlassian.net"] = [Issue("AR-1", "Mine", "new", "To Do")];
        var (_, monitor) = Start(Json());
        await monitor.Tick(CancellationToken.None);
        var snap = monitor.Snapshot();
        Assert.Equal(["AR-1"], snap.Issues.Select(i => i.Key));
        Assert.Contains("refused", snap.Sites.Single(s => s.Id == "affinity").Error);
        Assert.DoesNotContain(_jira.Calls, c => c.Uri.Host == "affinity.atlassian.net" && c.Uri.AbsolutePath.EndsWith("/search/jql"));

        // asked once per credentials, not on every poll
        _time.Now += TimeSpan.FromMinutes(3);
        _jira.Calls.Clear();
        await monitor.Tick(CancellationToken.None);
        Assert.DoesNotContain(_jira.Calls, c => c.Uri.Host == "armi.atlassian.net" && c.Uri.AbsolutePath == "/rest/api/3/myself");
    }

    [Fact]
    public async Task NoCallsWithoutTheWidgetOrWithJiraOff()
    {
        foreach (var json in new[] { Json(enabled: false), Json(widget: false) })
        {
            var (_, monitor) = Start(json);
            await monitor.Tick(CancellationToken.None);
            Assert.Empty(monitor.Snapshot().Issues);
        }
        Assert.Empty(_jira.Calls);
    }

    [Fact]
    public async Task AnAddressThatIsNotHttpsIsNeverCalled()
    {
        var (_, monitor) = Start(Json(sites: [Site("x", "X", "http://plain.example", "a@b.c", TokenA)]));
        await monitor.Tick(CancellationToken.None);
        Assert.Empty(_jira.Calls);
        Assert.NotNull(monitor.Snapshot().Sites.Single().Error);
    }

    [Fact]
    public async Task ARefusedTokenStopsCallsForThatSiteOnly()
    {
        _jira.Unauthorized.Add("affinity.atlassian.net");
        _jira.Issues["armi.atlassian.net"] = [Issue("AR-1", "x", "new", "To Do")];
        var (_, monitor) = Start(Json());
        await monitor.Tick(CancellationToken.None);
        var snap = monitor.Snapshot();
        Assert.Contains("refused", snap.Sites.Single(s => s.Id == "affinity").Error);
        Assert.Equal(["AR-1"], snap.Issues.Select(i => i.Key));

        _time.Now += TimeSpan.FromHours(1);
        _jira.Calls.Clear();
        await monitor.Tick(CancellationToken.None);
        Assert.DoesNotContain(_jira.Calls, c => c.Uri.Host == "affinity.atlassian.net");
        Assert.Contains(_jira.Calls, c => c.Uri.Host == "armi.atlassian.net");
    }

    [Fact]
    public async Task TransitionPicksTheWorkflowStepToInProgressAndOnlyForListedIssues()
    {
        _jira.Issues["affinity.atlassian.net"] = [Issue("AF-1", "x", "new", "To Do")];
        _jira.Issues["armi.atlassian.net"] = [];
        _jira.Transitions = new JsonArray
        {
            new JsonObject { ["id"] = "11", ["name"] = "Close", ["to"] = new JsonObject { ["name"] = "Closed", ["statusCategory"] = new JsonObject { ["key"] = "done" } } },
            new JsonObject { ["id"] = "21", ["name"] = "Start", ["to"] = new JsonObject { ["name"] = "Doing", ["statusCategory"] = new JsonObject { ["key"] = "indeterminate" } } },
            new JsonObject { ["id"] = "31", ["name"] = "In Progress", ["to"] = new JsonObject { ["name"] = "In Progress", ["statusCategory"] = new JsonObject { ["key"] = "indeterminate" } } },
        };
        var (_, monitor) = Start(Json());
        await monitor.Tick(CancellationToken.None);

        var (status, error, issue) = await monitor.Transition("affinity", "AF-1", "progress", CancellationToken.None);
        Assert.Equal(200, status);
        Assert.Null(error);
        Assert.Equal("In Progress", issue!.Status);
        Assert.Equal("{\"transition\":{\"id\":\"31\"}}", _jira.Posted.Single().Body);
        Assert.Equal("/rest/api/3/issue/AF-1/transitions", _jira.Posted.Single().Uri.AbsolutePath);
        Assert.Equal("indeterminate", monitor.Snapshot().Issues.Single(i => i.Key == "AF-1").Category);

        // an issue the agent did not list, a site that is not there, or a key listed for the other site: never sent
        Assert.Equal(404, (await monitor.Transition("affinity", "OTHER-9", "done", CancellationToken.None)).Status);
        Assert.Equal(404, (await monitor.Transition("nope", "AF-1", "done", CancellationToken.None)).Status);
        Assert.Equal(404, (await monitor.Transition("armi", "AF-1", "done", CancellationToken.None)).Status);
        Assert.Equal(400, (await monitor.Transition("affinity", "AF-1", "delete", CancellationToken.None)).Status);
        Assert.Single(_jira.Posted);
    }

    [Fact]
    public void SettingsPageNeverGetsTheTokensAndASaveWithoutThemKeepsThemOnlyForTheSameAddress()
    {
        var (store, _) = Start(Json());
        var node = JsonSerializer.SerializeToNode(store.Get(), ConfigStore.WriteOpts)!.AsObject();
        JiraConfig.Redact(node);
        var text = node.ToJsonString();
        Assert.DoesNotContain(TokenA, text);
        Assert.DoesNotContain(TokenB, text);
        Assert.True(node["jira"]!["sites"]![0]!["tokenSet"]!.GetValue<bool>());

        var proposed = JsonSerializer.Deserialize<AgentConfig>(text, ConfigStore.ReadOpts)!;
        proposed.Jira.Sites[1].Url = "https://evil.example"; // the second site moved: its token must not follow it
        Assert.True(ConfigStore.KeepWriteOnly(proposed, store.Get()));
        Assert.Equal(TokenA, proposed.Jira.Sites[0].Token);
        Assert.Null(proposed.Jira.Sites[1].Token);
    }

    [Fact]
    public void NormalizeCleansTheSites()
    {
        var (store, _) = Start(Json(sites:
        [
            Site("", "  A  ", "a.atlassian.net/", "a@a.a", " t "),
            Site("dup", "B", "https://user:pw@b.atlassian.net", "b@b.b", null),
            Site("dup", "C", "c.atlassian.net", "c@c.c", ""),
        ]));
        var sites = store.Get().Jira.Sites;
        Assert.Equal("site1", sites[0].Id);
        Assert.Equal("A", sites[0].Name);
        Assert.Equal("https://a.atlassian.net", sites[0].Url);
        Assert.Equal("t", sites[0].Token);
        Assert.Null(JiraSite.NormalizeUrl(sites[1].Url)); // user info in the address: never used
        Assert.Equal("dup", sites[1].Id);
        Assert.NotEqual("dup", sites[2].Id);
        Assert.Null(sites[2].Token);
    }

    private static string Basic(string email, string token) => "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{email}:{token}"));

    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Jira Cloud's REST API v3, as far as the monitor uses it.</summary>
    private sealed class FakeJira : HttpMessageHandler
    {
        public readonly List<(string Method, Uri Uri, string? Auth)> Calls = [];
        public readonly List<(Uri Uri, string Body)> Posted = [];
        public readonly Dictionary<string, JsonObject[]> Issues = [];
        public readonly HashSet<string> Unauthorized = [];
        /// <summary>Sites that take the credentials for an anonymous user: searches answer, /myself refuses.</summary>
        public readonly HashSet<string> Anonymous = [];
        public JsonArray Transitions = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var uri = request.RequestUri!;
            Calls.Add((request.Method.Method, uri, request.Headers.Authorization?.ToString()));
            if (Unauthorized.Contains(uri.Host)) return new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("{}") };
            if (uri.AbsolutePath == "/rest/api/3/myself")
                return Anonymous.Contains(uri.Host) ? new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("{}") }
                    : Ok(new JsonObject { ["accountId"] = "acc-" + uri.Host });
            if (uri.AbsolutePath == "/rest/api/3/search/jql")
            {
                var issues = new JsonArray(Issues.GetValueOrDefault(uri.Host, []).Select(i => (JsonNode)i.DeepClone()).ToArray());
                return Ok(new JsonObject { ["issues"] = issues });
            }
            if (uri.AbsolutePath.EndsWith("/transitions", StringComparison.Ordinal))
            {
                if (request.Method == HttpMethod.Get) return Ok(new JsonObject { ["transitions"] = Transitions.DeepClone() });
                Posted.Add((uri, await request.Content!.ReadAsStringAsync(ct)));
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"errorMessages\":[\"nope\"]}") };
        }

        private static HttpResponseMessage Ok(JsonNode body) =>
            new(HttpStatusCode.OK) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
    }
}
