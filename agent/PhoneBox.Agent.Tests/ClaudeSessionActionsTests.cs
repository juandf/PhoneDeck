using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// Session controls from the phone: a message queued for a running Claude Code session reaches it through its next
/// Stop hook ({"decision":"block","reason":…}), only while the switch is on; the other controls go through
/// <see cref="ClaudeSessionControl"/>, which never acts without a known process.
/// </summary>
[Collection("Approval request expiry")] // shares the static PhoneLastSeen with ApprovalExpiryTests
public sealed class ClaudeSessionActionsTests : IDisposable
{
    private readonly long _phone = Interlocked.Read(ref ApprovalStore.PhoneLastSeen);
    private readonly string _dir = Directory.CreateTempSubdirectory("pb-claude-actions-").FullName;
    private readonly PushStore _events;
    private readonly ApprovalStore _store;

    public ClaudeSessionActionsTests()
    {
        _events = new PushStore(NullLogger<PushStore>.Instance, Path.Combine(_dir, "events.json"));
        _store = new ApprovalStore(_events, NullLogger<ApprovalStore>.Instance);
        Interlocked.Exchange(ref ApprovalStore.PhoneLastSeen, long.MaxValue);
        ClaudeInbox.ClearAll();
    }

    public void Dispose()
    {
        ClaudeInbox.ClearAll();
        ClaudeInbox.Now = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Interlocked.Exchange(ref ApprovalStore.PhoneLastSeen, _phone);
        _events.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private static readonly JsonElement StopInput = JsonDocument.Parse("""
        {"hook_event_name":"Stop","session_id":"s1","cwd":"/work/shop","stop_hook_active":false}
        """).RootElement.Clone();

    private ConfigStore Config(bool actions, bool replyOnStop = false)
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{\"claude\":{\"sessionActions\":" + (actions ? "true" : "false")
            + ",\"replyOnStop\":" + (replyOnStop ? "true" : "false") + ",\"timeoutSec\":30}}");
        return new ConfigStore(path);
    }

    [Fact]
    public async Task AQueuedMessageBlocksTheNextStopWithIt()
    {
        Assert.Null(ClaudeInbox.Add("s1", "  run the tests  "));
        Assert.Null(ClaudeInbox.Add("s1", "then commit"));

        var output = JsonSerializer.SerializeToElement(await ClaudeHook.HandleStopAsync(StopInput, Config(true), _store, null, CancellationToken.None));

        Assert.Equal("block", output.GetProperty("decision").GetString());
        Assert.Equal("run the tests\n\nthen commit", output.GetProperty("reason").GetString());
        Assert.Empty(ClaudeInbox.Peek("s1")); // handed over once
        Assert.Empty(_store.Snapshot()); // no card for it
    }

    [Fact]
    public async Task WithTheSwitchOffTheQueueIsNotRead()
    {
        Assert.Null(ClaudeInbox.Add("s1", "run the tests"));
        Assert.Null(await ClaudeHook.HandleStopAsync(StopInput, Config(false), _store, null, CancellationToken.None));
        Assert.Single(ClaudeInbox.Peek("s1"));
    }

    [Fact]
    public async Task AMessageQueuedWhileTheReplyCardIsUpIsHandedOver()
    {
        var hook = ClaudeHook.HandleStopAsync(StopInput, Config(true, replyOnStop: true), _store, null, CancellationToken.None);
        Approval? card = null;
        for (var i = 0; i < 100 && card is null; i++) { card = _store.Snapshot().FirstOrDefault(); if (card is null) await Task.Delay(20); }
        Assert.NotNull(card);

        // what POST /api/work/message does for a session waiting on its card
        Assert.Null(ClaudeInbox.Add("s1", "also update the changelog"));
        Assert.True(_store.Decide(card!.Id, "skip"));

        var output = JsonSerializer.SerializeToElement(await hook.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal("also update the changelog", output.GetProperty("reason").GetString());
    }

    [Fact]
    public void TheInboxRefusesEmptyLongAndTooManyMessages()
    {
        Assert.NotNull(ClaudeInbox.Add("s1", "   "));
        Assert.NotNull(ClaudeInbox.Add("s1", new string('a', ClaudeInbox.MaxLength + 1)));
        for (var i = 0; i < ClaudeInbox.MaxPerSession; i++) Assert.Null(ClaudeInbox.Add("s1", "m" + i));
        Assert.NotNull(ClaudeInbox.Add("s1", "one too many"));
        Assert.Null(ClaudeInbox.Add("s2", "another session has its own queue"));
        Assert.Equal(ClaudeInbox.MaxPerSession, ClaudeInbox.Clear("s1"));
        Assert.Null(ClaudeInbox.Take("s1"));
    }

    [Fact]
    public void OldMessagesExpire()
    {
        var now = 1_000_000_000_000L;
        ClaudeInbox.Now = () => now;
        Assert.Null(ClaudeInbox.Add("s1", "stale"));
        now += (long)ClaudeInbox.Lifetime.TotalMilliseconds + 1;
        Assert.Empty(ClaudeInbox.Peek("s1"));
        Assert.Null(ClaudeInbox.Take("s1"));
    }

    [Fact]
    public void ControlsNeedAKnownOpAndProcess()
    {
        var calls = new List<(string, int)>();
        ClaudeSessionControl.TestSink = (op, pid) => { calls.Add((op, pid)); return null; };
        try
        {
            Assert.NotNull(ClaudeSessionControl.Run("format-disk", 1234));
            Assert.NotNull(ClaudeSessionControl.Run("stop", 0));
            Assert.Null(ClaudeSessionControl.Run("interrupt", 1234));
            Assert.Equal([("interrupt", 1234)], calls);
        }
        finally { ClaudeSessionControl.TestSink = null; }
    }

    [Fact]
    public void AncestorsWalkUpAndStopAtLoopsAndTheSystem()
    {
        var parents = new Dictionary<int, int> { [50] = 40, [40] = 30, [30] = 1 };
        Assert.Equal([50, 40, 30], ClaudeSessionControl.Ancestors(50, p => parents.TryGetValue(p, out var pp) ? pp : null));
        var loop = new Dictionary<int, int> { [7] = 8, [8] = 7 };
        Assert.Equal([7, 8], ClaudeSessionControl.Ancestors(7, p => loop[p]));
    }
}
