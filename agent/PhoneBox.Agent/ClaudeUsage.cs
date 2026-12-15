using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>Tokens of a set of API calls, as Anthropic bills them: fresh input, output, cache reads and cache writes.</summary>
public sealed record TokenTotals(long Input, long Output, long CacheRead, long CacheWrite)
{
    public static readonly TokenTotals Zero = new(0, 0, 0, 0);
    public long Total => Input + Output + CacheRead + CacheWrite;
    public TokenTotals Add(TokenTotals o) => new(Input + o.Input, Output + o.Output, CacheRead + o.CacheRead, CacheWrite + o.CacheWrite);
}

/// <param name="Kind">system | memory | reminders | user | assistant | thinking | toolCalls | toolResults | summary | images | free</param>
/// <param name="Name">The tool, for <c>toolResults</c>: one entry per tool that fills the context the most.</param>
public sealed record ContextPart(string Kind, string? Name, long Tokens);

/// <param name="Type">The sub-agent type (general-purpose, Explore, a custom agent's name).</param>
/// <param name="Description">The short task Claude gave it: only while the session titles are shared.</param>
public sealed record SubAgentUsage(string Id, string Type, string? Description, string? Model, TokenTotals Tokens,
    long? Context, int Tools, bool Running, long? DurationMs);

/// <param name="Main">The session's own calls; <paramref name="Agents"/> the sum of its sub-agents.</param>
/// <param name="Context">What the last call of the main chat sent (input + cache), so what fills the context window now.</param>
/// <param name="Parts">The context split by what fills it. The sum is exact (it is <paramref name="Context"/>); the split
/// between the parts is an estimate from the size of the text in the transcript.</param>
public sealed record ClaudeUsageView(string? Model, TokenTotals Main, TokenTotals Agents, int Requests, long? Context,
    long ContextWindow, IReadOnlyList<ContextPart> Parts, IReadOnlyList<SubAgentUsage> SubAgents, int Compactions)
{
    public long Total => Main.Total + Agents.Total;
}

/// <summary>
/// Counts what a Claude Code session spends, from its transcript (~/.claude/projects/&lt;folder&gt;/&lt;id&gt;.jsonl) and its
/// sub-agents' (…/&lt;id&gt;/subagents/agent-*.jsonl): the tokens of every API call, what fills the context window now and
/// what each sub-agent used. Only numbers, tool names and sub-agent types are kept: no message text. Files are read
/// incrementally, so a pass over a long chat only reads what was added since the last one.
/// </summary>
public static partial class ClaudeUsage
{
    internal const int CharsPerToken = 4; // an estimate, only used to split a measured total between its parts
    internal const int ImageTokens = 1600;
    internal const long DefaultWindow = 200_000;
    internal const long LargeWindow = 1_000_000;
    internal const int MaxToolParts = 6;
    internal const int MaxSubAgents = 20;
    private const long MaxReadBytes = 128L * 1024 * 1024;
    private const int MaxLineChars = 8 * 1024 * 1024;
    private const int CacheIdleMinutes = 15;

    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    [GeneratedRegex("<system-reminder>.*?</system-reminder>", RegexOptions.Singleline)]
    private static partial Regex SystemReminder();
    [GeneratedRegex("^[A-Za-z0-9-]{8,64}$")]
    private static partial Regex SessionIdPattern();

    internal sealed record TaskInfo(string Type, string? Description, int PromptKey)
    {
        public string? AgentId { get; set; }
        public bool Done { get; set; }
        public long? TotalTokens { get; set; }
        public TokenTotals? Usage { get; set; }
        public int? Tools { get; set; }
        public long? DurationMs { get; set; }
    }

    /// <summary>What one transcript has added up to so far, and where reading stopped.</summary>
    internal sealed class FileState
    {
        public long Offset;
        public DateTime Used = DateTime.UtcNow;
        public string? Model;
        public long Input, Output, CacheRead, CacheWrite;
        public string? LastMessageId;
        public TokenTotals LastUsage = TokenTotals.Zero;
        public int Requests;
        public long? Context;
        public long MaxContext;
        public long? Overhead; // the system prompt, the tools and what Claude Code sends before the first message
        public readonly Dictionary<string, long> Chars = new(StringComparer.Ordinal);
        public int Images;
        public int Compactions;
        public int ToolCalls;
        public int? FirstPromptKey;
        public bool SawMemory;
        public readonly Dictionary<string, string> ToolNames = new(StringComparer.Ordinal); // tool_use id -> tool
        public readonly Dictionary<string, TaskInfo> Tasks = new(StringComparer.Ordinal); // tool_use id -> sub-agent task
        public readonly HashSet<string> Pending = new(StringComparer.Ordinal);
        public TokenTotals Totals => new(Input, Output, CacheRead, CacheWrite);
        public long CharsTotal => Chars.Values.Sum();
    }

    private static readonly ConcurrentDictionary<string, FileState> Cache = new();

    /// <summary>The transcript of a chat, from the folder Claude Code makes out of its working directory; null when there is none.</summary>
    public static string? TranscriptPath(string claudeDir, string cwd, string sessionId)
    {
        if (!SessionIdPattern().IsMatch(sessionId)) return null;
        var folder = Regex.Replace(cwd, "[^A-Za-z0-9]", "-");
        var path = Path.Combine(claudeDir, "projects", folder, sessionId + ".jsonl");
        return File.Exists(path) ? path : ClaudeTranscript.FindFile(sessionId, claudeDir: claudeDir);
    }

    /// <summary>The usage of one chat, read from its transcript and its sub-agents' (null when the file cannot be read).</summary>
    public static ClaudeUsageView? Read(string transcript, string? cwd = null, bool descriptions = false, string? homeDir = null)
    {
        var main = Update(transcript, sidechain: false);
        if (main is null) return null;
        lock (main)
        {
            var subs = SubAgents(transcript, main, descriptions);
            var agents = subs.Aggregate(TokenTotals.Zero, (sum, a) => sum.Add(a.Tokens));
            var window = Window(main.Model, main.MaxContext);
            var memory = main.SawMemory ? 0 : MemoryChars(cwd, homeDir);
            return new ClaudeUsageView(main.Model, main.Totals, agents, main.Requests, main.Context, window,
                Parts(main, window, memory), subs, main.Compactions);
        }
    }

    /// <summary>The window a model has: 1M when its name says so or when a call already sent more than 200k.</summary>
    internal static long Window(string? model, long maxContext) =>
        model?.Contains("[1m]", StringComparison.OrdinalIgnoreCase) == true || maxContext > DefaultWindow ? LargeWindow : DefaultWindow;

    /// <summary>Drops what was read for chats nobody asked about for a while.</summary>
    public static void Trim(DateTime? now = null)
    {
        var t = now ?? DateTime.UtcNow;
        foreach (var (key, s) in Cache)
            if ((t - s.Used).TotalMinutes > CacheIdleMinutes) Cache.TryRemove(key, out _);
    }

    internal static FileState? Update(string path, bool sidechain)
    {
        FileInfo info;
        try { info = new FileInfo(path); if (!info.Exists) return null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        var state = Cache.GetOrAdd(path, _ => new FileState());
        if (info.Length < state.Offset) // replaced or cut: start again
        {
            state = new FileState();
            Cache[path] = state;
        }
        lock (state)
        {
            state.Used = DateTime.UtcNow;
            if (info.Length == state.Offset) return state;
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var start = state.Offset;
                var skipFirst = false;
                if (fs.Length - start > MaxReadBytes) { start = fs.Length - MaxReadBytes; skipFirst = true; }
                fs.Seek(start, SeekOrigin.Begin);
                var buf = new byte[fs.Length - start];
                var read = 0;
                while (read < buf.Length) { var n = fs.Read(buf, read, buf.Length - read); if (n <= 0) break; read += n; }
                var end = Array.LastIndexOf(buf, (byte)'\n', Math.Max(0, read - 1));
                if (end < 0) return state; // no whole line yet
                var lineStart = 0;
                for (var i = 0; i <= end; i++)
                {
                    if (buf[i] != '\n') continue;
                    if (skipFirst) skipFirst = false;
                    else if (i - lineStart is > 0 and <= MaxLineChars) Line(state, Encoding.UTF8.GetString(buf, lineStart, i - lineStart), sidechain);
                    lineStart = i + 1;
                }
                state.Offset = start + end + 1;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return state;
        }
    }

    internal static FileState Parse(IEnumerable<string> lines, bool sidechain = false)
    {
        var s = new FileState();
        foreach (var line in lines) if (line.Length > 0) Line(s, line, sidechain);
        return s;
    }

    private static void Line(FileState s, string line, bool sidechainFile)
    {
        if (!line.Contains("\"type\"", StringComparison.Ordinal)) return;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var rec = doc.RootElement;
            if (rec.ValueKind != JsonValueKind.Object) return;
            var type = Str(rec, "type");
            // a sub-agent written into the main file (older Claude Code): its calls are counted with the sub-agents
            var side = rec.TryGetProperty("isSidechain", out var sc) && sc.ValueKind == JsonValueKind.True;
            if (side && !sidechainFile) return;
            switch (type)
            {
                case "system" when Str(rec, "subtype") == "compact_boundary":
                    s.Compactions++;
                    s.Chars.Clear();
                    s.Images = 0;
                    s.SawMemory = false;
                    break;
                case "attachment":
                    var kind = rec.TryGetProperty("attachment", out var att) ? Str(att, "type") ?? "" : "";
                    var memory = kind.Contains("memory", StringComparison.OrdinalIgnoreCase) || kind.Contains("claude_md", StringComparison.OrdinalIgnoreCase);
                    if (memory) s.SawMemory = true;
                    AddChars(s, memory ? "memory" : "reminders", att.ValueKind == JsonValueKind.Undefined ? 0 : att.GetRawText().Length);
                    break;
                case "user":
                    User(s, rec);
                    break;
                case "assistant":
                    Assistant(s, rec);
                    break;
            }
        }
        catch (JsonException) { /* a line still being written */ }
        catch (InvalidOperationException) { /* an unexpected shape */ }
    }

    private static void User(FileState s, JsonElement rec)
    {
        if (!rec.TryGetProperty("message", out var msg) || !msg.TryGetProperty("content", out var content)) return;
        var summary = rec.TryGetProperty("isCompactSummary", out var cs) && cs.ValueKind == JsonValueKind.True;
        if (content.ValueKind == JsonValueKind.String)
        {
            var text = content.GetString() ?? "";
            s.FirstPromptKey ??= PromptKey(text);
            UserText(s, text, summary);
            return;
        }
        if (content.ValueKind != JsonValueKind.Array) return;
        foreach (var block in content.EnumerateArray())
        {
            switch (Str(block, "type"))
            {
                case "text":
                    var text = Str(block, "text") ?? "";
                    s.FirstPromptKey ??= PromptKey(text);
                    UserText(s, text, summary);
                    break;
                case "image":
                    s.Images++;
                    break;
                case "tool_result":
                    var id = Str(block, "tool_use_id") ?? "";
                    var tool = s.ToolNames.GetValueOrDefault(id) ?? "?";
                    s.Pending.Remove(id);
                    var size = 0;
                    if (block.TryGetProperty("content", out var c))
                    {
                        if (c.ValueKind == JsonValueKind.String) size = c.GetString()!.Length;
                        else if (c.ValueKind == JsonValueKind.Array)
                            foreach (var part in c.EnumerateArray())
                                if (Str(part, "type") == "image") s.Images++;
                                else size += Str(part, "text")?.Length ?? part.GetRawText().Length;
                    }
                    AddChars(s, "tool:" + tool, size);
                    if (s.Tasks.TryGetValue(id, out var task)) TaskDone(task, rec);
                    break;
            }
        }
    }

    // what Claude Code adds around a message (CLAUDE.md, skills, notices) counts apart from what was typed
    private static void UserText(FileState s, string text, bool summary)
    {
        if (summary) { AddChars(s, "summary", text.Length); return; }
        var reminders = 0;
        foreach (Match m in SystemReminder().Matches(text))
        {
            if (m.Value.Contains("claudeMd", StringComparison.Ordinal) || m.Value.Contains("CLAUDE.md", StringComparison.Ordinal))
            {
                AddChars(s, "memory", m.Length);
                s.SawMemory = true;
            }
            else AddChars(s, "reminders", m.Length);
            reminders += m.Length;
        }
        AddChars(s, "user", text.Length - reminders);
    }

    private static void TaskDone(TaskInfo task, JsonElement rec)
    {
        task.Done = true;
        if (!rec.TryGetProperty("toolUseResult", out var r) || r.ValueKind != JsonValueKind.Object) return;
        task.AgentId = Str(r, "agentId") ?? task.AgentId;
        task.TotalTokens = Long(r, "totalTokens");
        task.Tools = (int?)Long(r, "totalToolUseCount");
        task.DurationMs = Long(r, "totalDurationMs");
        if (r.TryGetProperty("usage", out var u) && u.ValueKind == JsonValueKind.Object) task.Usage = Usage(u);
    }

    private static void Assistant(FileState s, JsonElement rec)
    {
        if (!rec.TryGetProperty("message", out var msg) || msg.ValueKind != JsonValueKind.Object) return;
        var model = Str(msg, "model");
        if (model == "<synthetic>") return; // an error Claude Code wrote itself: no API call behind it
        if (model is { Length: > 0 }) s.Model = model;
        if (msg.TryGetProperty("usage", out var u) && u.ValueKind == JsonValueKind.Object)
        {
            var usage = Usage(u);
            var id = Str(msg, "id");
            // Claude Code writes each block of a reply as its own record with the same usage: count a reply once
            if (id is not null && id == s.LastMessageId)
            {
                Sub(s, s.LastUsage);
            }
            else
            {
                s.Requests++;
                var ctx = usage.Input + usage.CacheRead + usage.CacheWrite;
                // the first call holds the system prompt and the tools plus what was typed so far
                s.Overhead ??= Math.Max(0, ctx - EstimateTokens(s));
            }
            Plus(s, usage);
            s.LastMessageId = id;
            s.LastUsage = usage;
            s.Context = usage.Input + usage.CacheRead + usage.CacheWrite;
            s.MaxContext = Math.Max(s.MaxContext, s.Context.Value);
        }
        if (!msg.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) return;
        foreach (var block in content.EnumerateArray())
        {
            switch (Str(block, "type"))
            {
                case "text": AddChars(s, "assistant", Str(block, "text")?.Length ?? 0); break;
                case "thinking": AddChars(s, "thinking", Str(block, "thinking")?.Length ?? 0); break;
                case "redacted_thinking": AddChars(s, "thinking", Str(block, "data")?.Length ?? 0); break;
                case "tool_use":
                    var name = Str(block, "name") ?? "?";
                    var id = Str(block, "id") ?? "";
                    var input = block.TryGetProperty("input", out var i) ? i : default;
                    AddChars(s, "toolCalls", input.ValueKind == JsonValueKind.Undefined ? 0 : input.GetRawText().Length);
                    s.ToolCalls++;
                    s.ToolNames[id] = name;
                    s.Pending.Add(id);
                    if (name is "Task" or "Agent" && input.ValueKind == JsonValueKind.Object)
                        s.Tasks[id] = new TaskInfo(Str(input, "subagent_type") ?? "general-purpose",
                            Clip(Str(input, "description")), PromptKey(Str(input, "prompt") ?? ""));
                    break;
            }
        }
    }

    private static TokenTotals Usage(JsonElement u) =>
        new(Long(u, "input_tokens") ?? 0, Long(u, "output_tokens") ?? 0, Long(u, "cache_read_input_tokens") ?? 0, Long(u, "cache_creation_input_tokens") ?? 0);

    private static void Plus(FileState s, TokenTotals u) { s.Input += u.Input; s.Output += u.Output; s.CacheRead += u.CacheRead; s.CacheWrite += u.CacheWrite; }
    private static void Sub(FileState s, TokenTotals u) { s.Input -= u.Input; s.Output -= u.Output; s.CacheRead -= u.CacheRead; s.CacheWrite -= u.CacheWrite; }
    private static void AddChars(FileState s, string key, long n) { if (n > 0) s.Chars[key] = s.Chars.GetValueOrDefault(key) + n; }
    private static long EstimateTokens(FileState s) => s.CharsTotal / CharsPerToken + s.Images * ImageTokens;

    // a sub-agent's file starts with the prompt it was given: a hash of its start ties the file to the call that started it
    private static int PromptKey(string text)
    {
        var t = text.Trim();
        return t.Length == 0 ? 0 : string.GetHashCode(t.AsSpan(0, Math.Min(200, t.Length)), StringComparison.Ordinal) | 1;
    }

    private static string? Clip(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim() is { Length: > 80 } t ? t[..80] + "…" : text.Trim();

    /// <summary>
    /// The context split by what fills it. The total is the last call's measured input; the system part is what the first
    /// call sent beyond the messages, and the rest is shared out in proportion to the text of each kind since the last
    /// compaction.
    /// </summary>
    internal static List<ContextPart> Parts(FileState s, long window, long memoryFileChars)
    {
        var parts = new List<ContextPart>();
        if (s.Context is not { } ctx) return parts;
        var overhead = Math.Min(s.Overhead ?? 0, ctx);
        var est = s.Chars.ToDictionary(kv => kv.Key, kv => (double)kv.Value / CharsPerToken);
        if (s.Images > 0) est["images"] = (double)s.Images * ImageTokens;
        var estTotal = est.Values.Sum();
        var rest = ctx - overhead;
        var scale = estTotal > 0 ? rest / estTotal : 0;
        var scaled = est.ToDictionary(kv => kv.Key, kv => (long)Math.Round(kv.Value * scale));

        // CLAUDE.md that Claude Code put in the system prompt (no trace of it in the transcript): carved out of that part
        var memoryFromFiles = Math.Min(memoryFileChars / CharsPerToken, overhead);
        if (memoryFromFiles > 0) scaled["memory"] = scaled.GetValueOrDefault("memory") + memoryFromFiles;
        parts.Add(new ContextPart("system", null, overhead - memoryFromFiles));

        foreach (var kind in new[] { "memory", "reminders", "summary", "user", "assistant", "thinking", "toolCalls", "images" })
            if (scaled.GetValueOrDefault(kind) is > 0 and var n) parts.Add(new ContextPart(kind, null, n));
        var tools = scaled.Where(kv => kv.Key.StartsWith("tool:", StringComparison.Ordinal) && kv.Value > 0)
            .OrderByDescending(kv => kv.Value).ToList();
        foreach (var (key, n) in tools.Take(MaxToolParts)) parts.Add(new ContextPart("toolResults", key[5..], n));
        var others = tools.Skip(MaxToolParts).Sum(kv => kv.Value);
        if (others > 0) parts.Add(new ContextPart("toolResults", null, others));

        // rounding: the parts add up to the measured total
        var diff = ctx - parts.Sum(p => p.Tokens);
        if (diff != 0)
        {
            var biggest = parts.Select((p, i) => (p, i)).MaxBy(x => x.p.Tokens);
            parts[biggest.i] = biggest.p with { Tokens = Math.Max(0, biggest.p.Tokens + diff) };
        }
        parts.Add(new ContextPart("free", null, Math.Max(0, window - ctx)));
        return parts;
    }

    /// <summary>The size of the CLAUDE.md files Claude Code loads for a folder: the user's own, then each folder up to the root.</summary>
    internal static long MemoryChars(string? cwd, string? homeDir = null)
    {
        long total = 0;
        void Add(string path) { try { var f = new FileInfo(path); if (f.Exists && f.Length < 4 * 1024 * 1024) total += f.Length; } catch { } }
        var home = homeDir ?? Home;
        Add(Path.Combine(home, ".claude", "CLAUDE.md"));
        if (string.IsNullOrEmpty(cwd)) return total;
        try
        {
            for (var dir = new DirectoryInfo(cwd); dir is not null; dir = dir.Parent)
            {
                if (string.Equals(dir.FullName.TrimEnd('/', '\\'), home.TrimEnd('/', '\\'), StringComparison.Ordinal) && dir.FullName != cwd) break;
                Add(Path.Combine(dir.FullName, "CLAUDE.md"));
                Add(Path.Combine(dir.FullName, "CLAUDE.local.md"));
                Add(Path.Combine(dir.FullName, ".claude", "CLAUDE.md"));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        return total;
    }

    /// <summary>
    /// The sub-agents of a chat: one per file under &lt;id&gt;/subagents, tied to the call that started it by its id or its
    /// prompt, plus finished calls whose file is gone (or that an older Claude Code wrote into the main file).
    /// </summary>
    private static List<SubAgentUsage> SubAgents(string transcript, FileState main, bool descriptions)
    {
        var list = new List<SubAgentUsage>();
        var used = new HashSet<TaskInfo>();
        var dir = Path.Combine(Path.GetDirectoryName(transcript) ?? "", Path.GetFileNameWithoutExtension(transcript), "subagents");
        try
        {
            if (Directory.Exists(dir))
                foreach (var file in Directory.EnumerateFiles(dir, "*.jsonl"))
                {
                    var sub = Update(file, sidechain: true);
                    if (sub is null) continue;
                    lock (sub)
                    {
                        var id = Path.GetFileNameWithoutExtension(file);
                        var agentId = id.StartsWith("agent-", StringComparison.Ordinal) ? id[6..] : id;
                        var match = main.Tasks.FirstOrDefault(kv => !used.Contains(kv.Value) && kv.Value.AgentId == agentId)
                            is { Value: not null } byId ? byId
                            : main.Tasks.FirstOrDefault(kv => !used.Contains(kv.Value) && kv.Value.AgentId is null && sub.FirstPromptKey is not null && kv.Value.PromptKey == sub.FirstPromptKey);
                        var task = match.Value;
                        if (task is not null) used.Add(task);
                        var running = task is not null ? !task.Done && main.Pending.Contains(match.Key)
                            : (DateTime.UtcNow - File.GetLastWriteTimeUtc(file)).TotalSeconds < 30;
                        list.Add(new SubAgentUsage(agentId, task?.Type ?? "agent", descriptions ? task?.Description : null, sub.Model,
                            sub.Totals, sub.Context, sub.ToolCalls, running, task?.DurationMs));
                    }
                }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        foreach (var (key, task) in main.Tasks)
        {
            if (used.Contains(task)) continue;
            var running = !task.Done && main.Pending.Contains(key);
            if (!running && task.Usage is null && task.TotalTokens is null) continue;
            var tokens = task.Usage ?? new TokenTotals(0, 0, 0, 0);
            // a finished call that only reports its total: the total is what its last call sent and wrote
            if (task.Usage is null && task.TotalTokens is { } t) tokens = new TokenTotals(t, 0, 0, 0);
            list.Add(new SubAgentUsage(task.AgentId ?? key, task.Type, descriptions ? task.Description : null, null,
                tokens, null, task.Tools ?? 0, running, task.DurationMs));
        }
        return list.OrderByDescending(a => a.Running).ThenByDescending(a => a.Tokens.Total).Take(MaxSubAgents).ToList();
    }

    /// <summary>
    /// The answer to the phone's request for one session's usage: only a Claude Code session the monitor sees running is
    /// read, so an id cannot be used to open some other file.
    /// </summary>
    public static object ForPhone(IReadOnlyList<AgentSession> running, string id, bool descriptions, string? homeDir = null, string? claudeDir = null)
    {
        var live = running.FirstOrDefault(s => s.Id == id && s.Tool == "claude");
        var file = live is null ? null : ClaudeTranscript.FindFile(id["claude:".Length..], homeDir, claudeDir);
        var view = file is null ? null : Read(file, live!.Cwd, descriptions, homeDir);
        return view is null ? new { found = false } : new { found = true, usage = view };
    }

    private static string? Str(JsonElement e, string p) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static long? Long(JsonElement e, string p) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var l) ? l : null;
}
