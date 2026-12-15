using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PhoneBox.Agent;

/// <summary>
/// One issue as the phone gets it. Category: Jira's status category ("new", "indeterminate" or "done"), which says
/// whether it is to do, in progress or done whatever the workflow names its statuses. PriorityRank: 1 is the highest.
/// </summary>
public sealed record JiraIssue(string Site, string Key, string Summary, string Status, string Category, string? Priority,
    int PriorityRank, string? Type, string? Project, long Updated);

/// <summary>A configured site as the phone gets it: its name and colour, and how its last poll went (no address or email).</summary>
public sealed record JiraSiteState(string Id, string Name, string Color, string? Error, long? Updated);

/// <summary>Checked: when the last poll attempt of any site ended (ms since the epoch); the refresh button waits for it to change.</summary>
public sealed record JiraSnapshot(IReadOnlyList<JiraSiteState> Sites, IReadOnlyList<JiraIssue> Issues, long? Checked);

internal sealed class JiraErrorException(string message, HttpStatusCode? status = null, TimeSpan? retryAfter = null) : Exception(message)
{
    public HttpStatusCode? Status { get; } = status;
    public TimeSpan? RetryAfter { get; } = retryAfter;
    public bool Auth => Status is HttpStatusCode.Unauthorized;
}

/// <summary>
/// Reads the user's Jira Cloud issues on each configured site (Settings › Jira) with the account's email and API token,
/// while Jira is on and an enabled page has a Jira tasks widget: one search per site every two minutes. The phone reads
/// the last list through /api/jira and never talks to Jira itself. The only write is a status change the phone asks for
/// through /api/jira/transition, for an issue in that list: to in progress when a Pomodoro starts on it, or to done.
/// Tokens stay on this computer and go only to their own site (no redirects).
/// </summary>
public sealed class JiraMonitor : BackgroundService
{
    internal const string DefaultJql = "assignee = currentUser() AND statusCategory != Done ORDER BY priority ASC, updated DESC";
    internal const int MaxIssuesPerSite = 50;
    internal const int MaxSummary = 200;
    internal static readonly string[] Palette = ["#4f8cff", "#ff8a3d", "#2ec27e", "#c061cb", "#f6d32d", "#e01b24", "#33c7de", "#a0a0a0"];
    private static readonly TimeSpan PollEvery = TimeSpan.FromMinutes(2);
    internal static readonly TimeSpan MinGap = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(30);

    /// <summary>A site's last list. Sig: the address, email, token and JQL it was read with; a change starts it over.</summary>
    private sealed class SiteData
    {
        public string Sig = "";
        public List<JiraIssue> Issues = [];
        public string? Error;
        public long? Updated;
        public DateTimeOffset NextPoll = DateTimeOffset.MinValue;
        public int Failures;
        public bool Rejected; // Jira refused the email or token: no call until they change
        public string? AccountId; // the account the email and token sign in as, once /myself has said so
    }

    private readonly ConfigStore _config;
    private readonly ILogger<JiraMonitor> _log;
    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, SiteData> _sites = new(StringComparer.Ordinal);
    private long? _checked;
    private long _floor; // UTC ticks: no tap polls before it
    private int _asked;
    private TaskCompletionSource _wake = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public JiraMonitor(ConfigStore config, ILogger<JiraMonitor> log) : this(config, log, CreateHandler(), TimeProvider.System) { }

    internal JiraMonitor(ConfigStore config, ILogger<JiraMonitor> log, HttpMessageHandler handler, TimeProvider time)
    {
        _config = config;
        _log = log;
        _time = time;
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 4 * 1024 * 1024 };
    }

    /// <summary>No redirects: each token goes to its own site and nowhere else.</summary>
    internal static HttpClientHandler CreateHandler() => new() { AllowAutoRedirect = false };

    internal static bool WidgetWanted(AgentConfig cfg) => cfg.Widgets(enabledPagesOnly: true).Any(w => w.Type == "jira");

    private static bool Active(AgentConfig cfg) => cfg.Jira.Enabled && WidgetWanted(cfg);

    internal static string Sig(JiraSite s) => string.Join('\n', JiraSite.NormalizeUrl(s.Url) ?? "", s.Email.Trim().ToLowerInvariant(),
        s.Token ?? "", s.Jql ?? "");

    internal static string ColorOf(JiraSite s, int index) => s.Color ?? Palette[index % Palette.Length];

    /// <summary>The cached list for the phone; never calls Jira. Only sites that are still configured as they were read.</summary>
    public JiraSnapshot Snapshot()
    {
        var cfg = _config.Get();
        if (!Active(cfg)) return new([], [], null);
        lock (_lock)
        {
            var states = new List<JiraSiteState>();
            var issues = new List<JiraIssue>();
            for (var i = 0; i < cfg.Jira.Sites.Count; i++)
            {
                var site = cfg.Jira.Sites[i];
                var data = _sites.GetValueOrDefault(site.Id) is { } d && d.Sig == Sig(site) ? d : null;
                states.Add(new(site.Id, site.Name, ColorOf(site, i), data?.Error ?? SetupError(site), data?.Updated));
                if (data is not null) issues.AddRange(data.Issues);
            }
            return new(states, Order(issues), _checked);
        }
    }

    /// <summary>In progress first, then to do, then done; within each, the highest priority, then the most recently updated.</summary>
    internal static List<JiraIssue> Order(IEnumerable<JiraIssue> issues) => issues
        .OrderBy(i => i.Category switch { "indeterminate" => 0, "new" => 1, "done" => 3, _ => 2 })
        .ThenBy(i => i.PriorityRank).ThenByDescending(i => i.Updated).ThenBy(i => i.Key, StringComparer.Ordinal).ToList();

    /// <summary>What keeps a site from being read before any call, or null.</summary>
    internal static string? SetupError(JiraSite s)
    {
        if (JiraSite.NormalizeUrl(s.Url) is null) return "Set the site's address (https://your-site.atlassian.net) in Settings › Jira.";
        if (s.Email.Length == 0 || !s.Email.Contains('@')) return "Set the account's email in Settings › Jira.";
        if (string.IsNullOrEmpty(s.Token)) return "Paste an Atlassian API token in Settings › Jira.";
        return null;
    }

    private DateTimeOffset Floor
    {
        get => new(Volatile.Read(ref _floor), TimeSpan.Zero);
        set => Volatile.Write(ref _floor, value.UtcTicks);
    }

    /// <summary>The widget's refresh button: wakes the loop. RetryIn: seconds until a tap may poll again.</summary>
    public (bool Accepted, int RetryIn, long? Checked) Refresh()
    {
        if (!Active(_config.Get())) return (false, 0, null);
        long? baseline;
        lock (_lock) baseline = _checked;
        var left = Floor - _time.GetUtcNow();
        if (left > TimeSpan.Zero) return (false, (int)Math.Ceiling(left.TotalSeconds), null);
        Interlocked.Exchange(ref _asked, 1);
        Interlocked.Exchange(ref _wake, new(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();
        return (true, 0, baseline);
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var wake = Volatile.Read(ref _wake).Task;
            try { await Tick(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex) { _log.LogWarning(ex, "jira: tick failed"); }
            await Wake.Delay(TimeSpan.FromSeconds(5), ct, wake);
        }
    }

    /// <summary>One turn of the loop: forget removed sites, and poll each site that is due (or all of them after a tap).</summary>
    internal async Task Tick(CancellationToken ct)
    {
        var asked = Interlocked.Exchange(ref _asked, 0) == 1;
        var cfg = _config.Get();
        if (!Active(cfg))
        {
            lock (_lock) { _sites.Clear(); _checked = null; }
            return;
        }
        lock (_lock)
            foreach (var id in _sites.Keys.Where(id => cfg.Jira.Sites.All(s => s.Id != id)).ToList()) _sites.Remove(id);
        var now = _time.GetUtcNow();
        var tapped = asked && now >= Floor;
        if (tapped) Floor = now + MinGap;
        foreach (var site in cfg.Jira.Sites)
        {
            if (SetupError(site) is not null) continue;
            SiteData data;
            var sig = Sig(site);
            lock (_lock)
            {
                if (!_sites.TryGetValue(site.Id, out data!) || data.Sig != sig) _sites[site.Id] = data = new() { Sig = sig };
            }
            if (data.Rejected || (now < data.NextPoll && !tapped)) continue;
            await PollSite(site, data, sig, ct);
        }
    }

    private async Task PollSite(JiraSite site, SiteData data, string sig, CancellationToken ct)
    {
        try
        {
            // Jira Cloud answers a search with a wrong email or token as an anonymous user instead of refusing it, and
            // then lists what anonymous users may see: /myself refuses it, so it is asked first, once per credentials
            data.AccountId ??= await Myself(site, ct);
            var issues = await Search(site, ct);
            lock (_lock)
            {
                data.Issues = issues;
                data.Error = null;
                data.Updated = _time.GetUtcNow().ToUnixTimeMilliseconds();
                data.Failures = 0;
                data.NextPoll = _time.GetUtcNow() + PollEvery;
                _checked = data.Updated;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            var message = Redact(UserError(ex), site.Token);
            lock (_lock)
            {
                if (data.Sig != sig) return;
                data.Error = message;
                data.Failures++;
                if (ex is JiraErrorException { Auth: true })
                {
                    data.Rejected = true;
                    data.Issues = [];
                }
                var wait = TimeSpan.FromSeconds(Math.Min(MaxBackoff.TotalSeconds, PollEvery.TotalSeconds * Math.Pow(2, data.Failures - 1)));
                if ((ex as JiraErrorException)?.RetryAfter is { } after && after > wait) wait = after < MaxBackoff ? after : MaxBackoff;
                data.NextPoll = _time.GetUtcNow() + wait;
                _checked = _time.GetUtcNow().ToUnixTimeMilliseconds();
            }
            _log.LogInformation("jira {Site}: {Msg}", site.Name, message);
        }
    }

    internal static string UserError(Exception ex) => ex switch
    {
        JiraErrorException j => j.Message,
        TaskCanceledException => "Jira did not answer in time.",
        HttpRequestException => "Could not reach the Jira site; check the address and the network.",
        JsonException => "Jira sent an answer that could not be read.",
        _ => "Reading Jira failed.",
    };

    internal static string Redact(string message, string? token) =>
        string.IsNullOrEmpty(token) ? message : message.Replace(token, "…", StringComparison.Ordinal);

    private HttpRequestMessage Request(HttpMethod method, JiraSite site, string pathAndQuery, JsonNode? body = null)
    {
        var req = new HttpRequestMessage(method, JiraSite.NormalizeUrl(site.Url) + pathAndQuery);
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{site.Email}:{site.Token}")));
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (body is not null) req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return req;
    }

    private async Task<JsonNode?> Send(HttpRequestMessage req, CancellationToken ct)
    {
        using var res = await _http.SendAsync(req, ct);
        var text = await res.Content.ReadAsStringAsync(ct);
        if (res.IsSuccessStatusCode) return text.Length == 0 ? null : JsonNode.Parse(text);
        var detail = "";
        try
        {
            var node = JsonNode.Parse(text);
            detail = node?["errorMessages"]?.AsArray().Select(m => m?.GetValue<string>()).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                ?? node?["errors"]?.AsObject().Select(kv => kv.Value?.GetValue<string>()).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)) ?? "";
        }
        catch (Exception) { }
        if (detail.Length > 200) detail = detail[..200] + "…";
        var retry = res.Headers.RetryAfter?.Delta;
        throw res.StatusCode switch
        {
            HttpStatusCode.Unauthorized => new JiraErrorException("Jira refused the email or API token: check them in Settings › Jira.", res.StatusCode),
            HttpStatusCode.Forbidden => new JiraErrorException("Jira says this account may not do that." + (detail.Length > 0 ? " " + detail : ""), res.StatusCode),
            HttpStatusCode.NotFound => new JiraErrorException("Jira could not find that (check the site address)." + (detail.Length > 0 ? " " + detail : ""), res.StatusCode),
            HttpStatusCode.BadRequest => new JiraErrorException("Jira refused the request" + (detail.Length > 0 ? ": " + detail : "."), res.StatusCode),
            HttpStatusCode.TooManyRequests => new JiraErrorException("Jira asked to slow down; trying again later.", res.StatusCode, retry),
            >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest => new JiraErrorException("The Jira site answered with a redirect: use its https://….atlassian.net address.", res.StatusCode),
            _ => new JiraErrorException($"Jira answered {(int)res.StatusCode}.", res.StatusCode, retry),
        };
    }

    /// <summary>The account id the email and token sign in as; refused (401) when Jira takes them for an anonymous user.</summary>
    internal async Task<string> Myself(JiraSite site, CancellationToken ct)
    {
        var root = await Send(Request(HttpMethod.Get, site, "/rest/api/3/myself"), ct);
        return Str(root?["accountId"]) is { Length: > 0 } id ? id
            : throw new JiraErrorException("Jira refused the email or API token: check them in Settings › Jira.", HttpStatusCode.Unauthorized);
    }

    /// <summary>The site's issues for its JQL (the user's open issues by default), at most <see cref="MaxIssuesPerSite"/>.</summary>
    internal async Task<List<JiraIssue>> Search(JiraSite site, CancellationToken ct)
    {
        var jql = site.Jql ?? DefaultJql;
        var query = "/rest/api/3/search/jql?jql=" + Uri.EscapeDataString(jql)
            + "&maxResults=" + MaxIssuesPerSite.ToString(CultureInfo.InvariantCulture)
            + "&fields=" + Uri.EscapeDataString("summary,status,priority,issuetype,project,updated");
        var root = await Send(Request(HttpMethod.Get, site, query), ct);
        var list = new List<JiraIssue>();
        foreach (var node in root?["issues"]?.AsArray() ?? [])
            if (Parse(site.Id, node) is { } issue) list.Add(issue);
        return list;
    }

    internal static JiraIssue? Parse(string siteId, JsonNode? node)
    {
        var key = Str(node?["key"]);
        var f = node?["fields"];
        if (string.IsNullOrEmpty(key) || f is null) return null;
        var summary = Str(f["summary"]) ?? "";
        if (summary.Length > MaxSummary) summary = summary[..MaxSummary] + "…";
        var category = Str(f["status"]?["statusCategory"]?["key"]) ?? "undefined";
        var rank = int.TryParse(Str(f["priority"]?["id"]), NumberStyles.None, CultureInfo.InvariantCulture, out var r) ? Math.Clamp(r, 1, 99) : 3;
        var updated = DateTimeOffset.TryParse(Str(f["updated"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out var u) ? u.ToUnixTimeMilliseconds() : 0;
        return new(siteId, key, summary, Str(f["status"]?["name"]) ?? "", category, Str(f["priority"]?["name"]), rank,
            Str(f["issuetype"]?["name"]), Str(f["project"]?["name"]), updated);
    }

    private static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>
    /// Moves an issue of the last list to in progress ("progress") or done ("done") with the first transition of its
    /// workflow that leads to that status category. Returns null when done, or the reason it was not.
    /// </summary>
    public async Task<(int Status, string? Error, JiraIssue? Issue)> Transition(string? siteId, string? key, string? target, CancellationToken ct)
    {
        var category = target switch { "progress" => "indeterminate", "done" => "done", _ => null };
        if (category is null) return (400, "to must be progress or done", null);
        var cfg = _config.Get();
        if (!Active(cfg)) return (409, "Jira is off", null);
        var site = cfg.Jira.Sites.FirstOrDefault(s => s.Id == siteId);
        if (site is null || SetupError(site) is not null) return (404, "unknown site", null);
        JiraIssue? issue;
        lock (_lock)
            issue = _sites.GetValueOrDefault(site.Id) is { } d && d.Sig == Sig(site) ? d.Issues.FirstOrDefault(i => i.Key == key) : null;
        // only issues the agent listed for this site: the phone cannot change any other
        if (issue is null) return (404, "not in the list", null);
        if (issue.Category == category) return (200, null, issue);
        try
        {
            var root = await Send(Request(HttpMethod.Get, site, $"/rest/api/3/issue/{Uri.EscapeDataString(issue.Key)}/transitions"), ct);
            var options = (root?["transitions"]?.AsArray() ?? []).Where(t => Str(t?["to"]?["statusCategory"]?["key"]) == category).ToList();
            // a transition whose own name says it ("In Progress", "Done") before the others that lead there
            var want = target == "done" ? "done" : "progress";
            var pick = options.FirstOrDefault(t => (Str(t?["name"]) ?? "").Contains(want, StringComparison.OrdinalIgnoreCase)) ?? options.FirstOrDefault();
            if (Str(pick?["id"]) is not { } id)
                return (409, target == "done" ? "No transition to done from this status in Jira." : "No transition to in progress from this status in Jira.", issue);
            await Send(Request(HttpMethod.Post, site, $"/rest/api/3/issue/{Uri.EscapeDataString(issue.Key)}/transitions",
                new JsonObject { ["transition"] = new JsonObject { ["id"] = id } }), ct);
            var moved = issue with { Category = category, Status = Str(pick!["to"]?["name"]) ?? issue.Status, Updated = _time.GetUtcNow().ToUnixTimeMilliseconds() };
            lock (_lock)
                if (_sites.GetValueOrDefault(site.Id) is { } d && d.Sig == Sig(site))
                {
                    var i = d.Issues.FindIndex(x => x.Key == issue.Key);
                    if (i >= 0) d.Issues[i] = moved;
                    d.NextPoll = _time.GetUtcNow() + TimeSpan.FromSeconds(20); // read it again soon: a done issue leaves the default list
                }
            return (200, null, moved);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            var message = Redact(UserError(ex), site.Token);
            _log.LogInformation("jira {Site}: transition {Key} failed: {Msg}", site.Name, issue.Key, message);
            return (502, message, issue);
        }
    }
}
