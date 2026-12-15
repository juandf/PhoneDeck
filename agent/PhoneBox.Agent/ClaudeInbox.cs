namespace PhoneBox.Agent;

/// <summary>
/// Messages typed on the phone for a running Claude Code session, kept until that session's next Stop hook. The hook
/// then hands them to Claude Code as {"decision":"block","reason":…}, so the session goes on with them as its next
/// instruction, exactly like a reply from the phone. Nothing is typed into the terminal and nothing is written to disk:
/// the queue lives in memory and is lost when the agent restarts. Off until Settings › Claude Code › "Control running
/// sessions from the phone" is on (<see cref="ClaudeConfig.SessionActions"/>).
/// </summary>
public static class ClaudeInbox
{
    /// <summary>The longest message the phone may queue; longer text is refused rather than cut.</summary>
    public const int MaxLength = 1500; // the text travels in the query string (see POST /api/work/message)
    /// <summary>How many messages one session may hold at a time.</summary>
    public const int MaxPerSession = 5;
    /// <summary>A message nobody picked up in this long is dropped: the session it was meant for has long moved on.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

    private sealed record Item(string Text, long At);

    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, List<Item>> Queues = new(StringComparer.Ordinal);

    /// <summary>The clock, replaceable in tests.</summary>
    internal static Func<long> Now = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>Queues <paramref name="text"/> for the Claude Code session <paramref name="sessionId"/> (the hook's own
    /// id, without the "claude:" prefix). Returns null when queued, or the reason it was refused.</summary>
    public static string? Add(string sessionId, string? text)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return "No session";
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return "The message is empty";
        if (text.Length > MaxLength) return $"The message is longer than {MaxLength} characters";
        lock (Gate)
        {
            var list = Live(sessionId, create: true)!;
            if (list.Count >= MaxPerSession) return $"This session already has {MaxPerSession} messages waiting";
            list.Add(new Item(text, Now()));
        }
        return null;
    }

    /// <summary>The messages waiting for a session, oldest first, without taking them.</summary>
    public static IReadOnlyList<(string Text, long At)> Peek(string sessionId)
    {
        lock (Gate) return Live(sessionId, create: false) is { } list ? list.Select(i => (i.Text, i.At)).ToList() : [];
    }

    /// <summary>Takes every message waiting for a session, joined into one instruction, or null when none is waiting.</summary>
    public static string? Take(string sessionId)
    {
        lock (Gate)
        {
            if (Live(sessionId, create: false) is not { Count: > 0 } list) return null;
            Queues.Remove(sessionId);
            return string.Join("\n\n", list.Select(i => i.Text));
        }
    }

    /// <summary>Drops the messages waiting for a session; returns how many there were.</summary>
    public static int Clear(string sessionId)
    {
        lock (Gate)
        {
            var n = Live(sessionId, create: false)?.Count ?? 0;
            Queues.Remove(sessionId);
            return n;
        }
    }

    /// <summary>Drops everything (tests, and turning the switch off).</summary>
    public static void ClearAll()
    {
        lock (Gate) Queues.Clear();
    }

    // must be called under Gate: prunes expired messages and returns the session's list
    private static List<Item>? Live(string sessionId, bool create)
    {
        var cutoff = Now() - (long)Lifetime.TotalMilliseconds;
        if (Queues.TryGetValue(sessionId, out var list))
        {
            list.RemoveAll(i => i.At < cutoff);
            if (list.Count > 0 || create) return list;
            Queues.Remove(sessionId);
            return null;
        }
        if (!create) return null;
        // expired queues of other sessions are dropped on the way, so the dictionary cannot grow without bound
        foreach (var key in Queues.Where(q => q.Value.All(i => i.At < cutoff)).Select(q => q.Key).ToList()) Queues.Remove(key);
        return Queues[sessionId] = [];
    }
}
