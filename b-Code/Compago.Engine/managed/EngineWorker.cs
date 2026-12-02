using System.Diagnostics;
using System.Text;

namespace Compago;

internal static class EngineWorker
{
    private const string AssemblyFile = "Compago.Engine.dll";

    internal static bool Available(string directory) =>
        File.Exists(Path.Combine(directory, AssemblyFile)) && File.Exists(Path.Combine(directory,
            OperatingSystem.IsWindows() ? "compago_occt.dll" : "libcompago_occt.so"));

    internal static async Task<(int ExitCode, string Error)> RunAsync(string directory,
        IEnumerable<string> arguments, CancellationToken cancellation)
    {
        var installedHost = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() && File.Exists(installedHost) ? installedHost : "dotnet")
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.Environment["PATH"] = directory + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        foreach (var argument in arguments.Prepend(Path.Combine(directory, AssemblyFile)))
            start.ArgumentList.Add(argument);

        cancellation.ThrowIfCancellationRequested();
        using var worker = Process.Start(start) ?? throw new InvalidOperationException("无法启动 Compago 生成器。");
        var log = worker.StandardOutput.ReadToEndAsync();
        var errors = worker.StandardError.ReadToEndAsync();
        try
        {
            await worker.WaitForExitAsync(cancellation);
        }
        catch (OperationCanceledException)
        {
            try { worker.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) when (worker.HasExited) { }
            await worker.WaitForExitAsync();
            await Task.WhenAll(log, errors);
            throw;
        }
        await Task.WhenAll(log, errors);
        return (worker.ExitCode, errors.Result.Trim());
    }
}
