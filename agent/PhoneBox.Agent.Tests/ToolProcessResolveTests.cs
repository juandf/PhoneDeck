using PhoneBox.Agent;
using Xunit;

public sealed class ToolProcessResolveTests
{
    // An app opened from Finder gets a PATH without Homebrew (/usr/bin:/bin:/usr/sbin:/sbin), so a bare "gh" failed to
    // start with "No such file or directory" even though Homebrew had installed it.
    [Fact]
    public void ABareToolNameIsFoundOutsideThePath()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pb-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var tool = Path.Combine(dir, "pbtool");
            File.WriteAllText(tool, "");
            Assert.Equal(tool, ToolProcess.Resolve("pbtool", "/usr/bin:/bin", [dir]));
            Assert.Equal(tool, ToolProcess.Resolve("pbtool", dir, []));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void APathOrAnUnknownToolIsLeftAsGiven()
    {
        Assert.Equal("/usr/bin/true", ToolProcess.Resolve("/usr/bin/true", "", []));
        Assert.Equal("no-such-tool-pb", ToolProcess.Resolve("no-such-tool-pb", "", []));
    }
}
