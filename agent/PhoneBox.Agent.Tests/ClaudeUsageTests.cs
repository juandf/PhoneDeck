using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

public sealed class ClaudeUsageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pb-usage-" + Guid.NewGuid());
    private const string Ts = "2026-12-06T08:00:00.000Z";

    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private static string User(object content, bool sidechain = false, object? toolUseResult = null, bool summary = false) =>
        JsonSerializer.Serialize(new { type = "user", isSidechain = sidechain, isCompactSummary = summary, timestamp = Ts, toolUseResult, message = new { role = "user", content } });
    private static string Assistant(string id, int input, int read, int write, int output, bool sidechain = false, string model = "claude-opus-4-5", params object[] blocks) =>
        JsonSerializer.Serialize(new
        {
            type = "assistant", isSidechain = sidechain, timestamp = Ts,
            message = new { id, model, role = "assistant", content = blocks, usage = new { input_tokens = input, cache_read_input_tokens = read, cache_creation_input_tokens = write, output_tokens = output } },
        });
    private static object Text(string t) => new { type = "text", text = t };
    private static object ToolUse(string id, string name, object input) => new { type = "tool_use", id, name, input };
    private static object ToolResult(string id, string content) => new { type = "tool_result", tool_use_id = id, content };

    [Fact]
    public void A_ReplyWrittenAsSeveralRecords_IsCountedOnce()
    {
        var s = ClaudeUsage.Parse([
            User("hello"),
            Assistant("m1", 10, 1000, 200, 5, blocks: Text("a")),
            Assistant("m1", 10, 1000, 200, 30, blocks: ToolUse("t1", "Read", new { file_path = "/x" })),
            User(new object[] { ToolResult("t1", new string('x', 4000)) }),
            Assistant("m2", 5, 1210, 1000, 20, blocks: Text("done")),
        ]);
        Assert.Equal(2, s.Requests);
        Assert.Equal(new TokenTotals(15, 50, 2210, 1200), s.Totals);
        Assert.Equal(5 + 1210 + 1000, s.Context);
        Assert.Equal("claude-opus-4-5", s.Model);
    }

    [Fact]
    public void TheContextParts_AddUpToTheMeasuredContext_AndNameTheToolsThatFillIt()
    {
        var s = ClaudeUsage.Parse([
            User("hello there"),
            Assistant("m1", 0, 0, 20_000, 10, blocks: ToolUse("t1", "Bash", new { command = "ls" })),
            User(new object[] { ToolResult("t1", new string('x', 40_000)) }),
            Assistant("m2", 0, 20_000, 12_000, 10, blocks: ToolUse("t2", "mcp__github__get_pr", new { n = 1 })),
            User(new object[] { ToolResult("t2", new string('y', 8_000)) }),
            Assistant("m3", 0, 32_000, 2_500, 10, blocks: Text("ok")),
        ]);
        var parts = ClaudeUsage.Parts(s, 200_000, 0);
        Assert.Equal(34_500, parts.Where(p => p.Kind != "free").Sum(p => p.Tokens));
        Assert.Equal(200_000 - 34_500, parts.Single(p => p.Kind == "free").Tokens);
        var system = parts.Single(p => p.Kind == "system").Tokens;
        Assert.InRange(system, 19_990, 20_000); // the first call, less the few tokens typed before it
        var bash = parts.Single(p => p is { Kind: "toolResults", Name: "Bash" }).Tokens;
        var github = parts.Single(p => p is { Kind: "toolResults", Name: "mcp__github__get_pr" }).Tokens;
        Assert.True(bash > github * 4);
    }

    [Fact]
    public void MemoryFiles_AreCarvedOutOfTheSystemPart()
    {
        var s = ClaudeUsage.Parse([User("hi"), Assistant("m1", 0, 0, 20_000, 10, blocks: Text("ok"))]);
        var parts = ClaudeUsage.Parts(s, 200_000, memoryFileChars: 8_000);
        Assert.Equal(2_000, parts.Single(p => p.Kind == "memory").Tokens);
        Assert.Equal(20_000, parts.Where(p => p.Kind != "free").Sum(p => p.Tokens));
    }

    [Fact]
    public void ACompaction_StartsTheMessagesAgain_ButKeepsTheTotals()
    {
        var s = ClaudeUsage.Parse([
            User("hi"),
            Assistant("m0", 0, 0, 20_000, 10, blocks: Text(new string('a', 400_000))),
            User("more"),
            Assistant("m1", 0, 20_000, 130_000, 10, blocks: Text("b")),
            JsonSerializer.Serialize(new { type = "system", subtype = "compact_boundary" }),
            User("summary of everything", summary: true),
            Assistant("m2", 0, 15_000, 8_000, 10, blocks: Text("ok")),
        ]);
        Assert.Equal(1, s.Compactions);
        Assert.Equal(20_010 + 150_010 + 23_010, s.Totals.Total);
        var parts = ClaudeUsage.Parts(s, 200_000, 0);
        Assert.Contains(parts, p => p.Kind == "summary");
        Assert.DoesNotContain(parts, p => p.Kind == "assistant" && p.Tokens > 3_000);
    }

    [Fact]
    public void SubAgents_AreReadFromTheirOwnFiles_AndTiedToTheCallThatStartedThem()
    {
        var project = Path.Combine(_root, "projects", "-work");
        var id = "11111111-2222-3333-4444-555555555555";
        Directory.CreateDirectory(Path.Combine(project, id, "subagents"));
        var transcript = Path.Combine(project, id + ".jsonl");
        File.WriteAllLines(transcript, [
            User("look around"),
            Assistant("m1", 0, 0, 20_000, 10, blocks: [
                ToolUse("t1", "Task", new { subagent_type = "Explore", description = "Find the config", prompt = "Find where the config is read" }),
                ToolUse("t2", "Task", new { subagent_type = "general-purpose", description = "Write tests", prompt = "Write the tests" })]),
            User(new object[] { ToolResult("t1", "found it") }, toolUseResult: new { agentId = "aaa", totalTokens = 9000, totalToolUseCount = 4, totalDurationMs = 12000 }),
        ]);
        File.WriteAllLines(Path.Combine(project, id, "subagents", "agent-aaa.jsonl"), [
            User("Find where the config is read", sidechain: true),
            Assistant("s1", 0, 0, 7_000, 100, sidechain: true, model: "claude-haiku-4-5", blocks: ToolUse("x", "Grep", new { pattern = "c" })),
        ]);
        File.WriteAllLines(Path.Combine(project, id, "subagents", "agent-bbb.jsonl"), [
            User("Write the tests", sidechain: true),
            Assistant("s2", 0, 0, 9_000, 300, sidechain: true, blocks: Text("working")),
        ]);

        var view = ClaudeUsage.Read(transcript, descriptions: true, homeDir: _root)!;
        Assert.Equal(2, view.SubAgents.Count);
        var running = view.SubAgents[0];
        Assert.True(running.Running);
        Assert.Equal("general-purpose", running.Type);
        Assert.Equal("Write tests", running.Description);
        var done = view.SubAgents[1];
        Assert.False(done.Running);
        Assert.Equal("Explore", done.Type);
        Assert.Equal("claude-haiku-4-5", done.Model);
        Assert.Equal(1, done.Tools);
        Assert.Equal(7_100 + 9_300, view.Agents.Total);
        Assert.Equal(20_010 + 16_400, view.Total);

        var hidden = ClaudeUsage.Read(transcript, descriptions: false, homeDir: _root)!;
        Assert.All(hidden.SubAgents, a => Assert.Null(a.Description));
    }

    [Fact]
    public void AFileThatGrows_IsReadFromWhereItStopped()
    {
        Directory.CreateDirectory(_root);
        var file = Path.Combine(_root, "grow.jsonl");
        File.WriteAllText(file, User("hi") + "\n" + Assistant("m1", 0, 0, 10_000, 10, blocks: Text("a")) + "\n");
        Assert.Equal(10_010, ClaudeUsage.Read(file, homeDir: _root)!.Total);
        File.AppendAllText(file, Assistant("m2", 0, 10_000, 500, 10, blocks: Text("b")) + "\n" + "{\"type\":\"assist");
        Assert.Equal(20_520, ClaudeUsage.Read(file, homeDir: _root)!.Total);
        Assert.Equal(10_500, ClaudeUsage.Read(file, homeDir: _root)!.Context);
    }

    [Fact]
    public void TheWindow_Is1MWhenACallSentMoreThan200k()
    {
        Assert.Equal(200_000, ClaudeUsage.Window("claude-opus-4-5", 150_000));
        Assert.Equal(1_000_000, ClaudeUsage.Window("claude-sonnet-4-5", 250_000));
        Assert.Equal(1_000_000, ClaudeUsage.Window("claude-opus-4-5[1m]", 0));
    }
}
