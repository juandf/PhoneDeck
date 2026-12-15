using System.Diagnostics;

namespace PhoneBox.Agent;

/// <summary>Bounded execution for optional tools. Cancellation also reaps the process tree.</summary>
internal static class ToolProcess
{
    /// <summary>Where package managers put tools that an app opened from Finder does not have on its PATH.</summary>
    private static readonly string[] ExtraDirs = OperatingSystem.IsWindows() ? [] : ["/opt/homebrew/bin", "/usr/local/bin", "/usr/bin"];

    public static string? Find(string tool) => Find(tool, Environment.GetEnvironmentVariable("PATH"), ExtraDirs);

    private static string? Find(string tool, string? path, IEnumerable<string> extraDirs)
    {
        var names = OperatingSystem.IsWindows() ? new[] { tool + ".exe", tool } : [tool];
        var dirs = (path ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Concat(extraDirs);
        return dirs.SelectMany(d => names.Select(n => Path.Combine(d.Trim('"', ' '), n))).FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// The program to start: a bare name (gh, docker) is looked up on PATH and then where Homebrew installs, because an app
    /// opened from Finder starts with only the system folders on PATH and would fail with "No such file or directory".
    /// A path, or a name found nowhere, is left as given.
    /// </summary>
    internal static string Resolve(string fileName, string? path, IEnumerable<string> extraDirs) =>
        fileName.Length == 0 || fileName.Contains('/') || fileName.Contains('\\') ? fileName : Find(fileName, path, extraDirs) ?? fileName;

    internal sealed record Result(int ExitCode, string Output, string Error);

    public static Task<Result> RunAsync(ProcessStartInfo start, TimeSpan timeout, CancellationToken ct) => RunAsync(start, timeout, ct, null);

    /// <param name="stdin">Text written to the program's standard input before it is closed; null leaves the input alone.</param>
    public static async Task<Result> RunAsync(ProcessStartInfo start, TimeSpan timeout, CancellationToken ct, string? stdin)
    {
        ct.ThrowIfCancellationRequested();
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.RedirectStandardOutput = start.RedirectStandardError = true;
        start.RedirectStandardInput = stdin is not null;
        start.WorkingDirectory = AppPaths.NeutralCwd;
        start.FileName = Resolve(start.FileName, Environment.GetEnvironmentVariable("PATH"), ExtraDirs);
        using var process = Process.Start(start) ?? throw new IOException("Could not start " + start.FileName);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(timeout);
        var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
        var error = process.StandardError.ReadToEndAsync(deadline.Token);
        try
        {
            if (stdin is not null)
            {
                // inside the deadline: a program that never reads its input must not hold the caller for ever
                try { await process.StandardInput.WriteAsync(stdin.AsMemory(), deadline.Token); await process.StandardInput.FlushAsync(deadline.Token); process.StandardInput.Close(); }
                catch (IOException) { } // the program ended before it read everything: its exit code says why
            }
            await process.WaitForExitAsync(deadline.Token);
            await Task.WhenAll(output, error).WaitAsync(deadline.Token);
            return new Result(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
            // bounded too: a child that outlived the kill could keep the pipes open
            try { await Task.WhenAll(output, error).WaitAsync(TimeSpan.FromSeconds(5)); }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException) { }
            ct.ThrowIfCancellationRequested();
            throw new TimeoutException(Path.GetFileName(start.FileName) + " timed out");
        }
        finally
        {
            // Process.Dispose leaves the redirected streams it handed out open until they are collected: a tool polled
            // every second (pactl, playerctl) would hold two pipes per call until the next GC
            Close(process.StandardOutput);
            Close(process.StandardError);
            if (start.RedirectStandardInput) Close(process.StandardInput);
        }
    }

    private static void Close(IDisposable stream)
    {
        try { stream.Dispose(); } catch (Exception ex) when (ex is IOException or ObjectDisposedException) { }
    }
}
