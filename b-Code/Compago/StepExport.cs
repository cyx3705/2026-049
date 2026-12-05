using System.ComponentModel;
using System.Text.Json;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class StepExport
{
    internal static async Task<CommandResult> RunAsync(CommandContext input, IModuleEnvironment environment,
        string stem, string[] arguments, string progress,
        Func<string, JsonElement, CommandResult> resultFactory)
    {
        var engineDirectory = Path.Combine(environment.PackageDirectory, "engine");
        if (!EngineWorker.Available(engineDirectory))
            return CommandResult.Fail("Compago 候选包缺少 OCCT 生成器运行时。");

        var exportDirectory = Path.Combine(environment.DataDirectory, "exports");
        var id = Guid.NewGuid().ToString("N");
        var destination = Path.Combine(exportDirectory, stem + "-" + id + ".step");
        var stagedStep = Path.Combine(exportDirectory, "." + id + ".step");
        var stagedReport = Path.Combine(exportDirectory, "." + id + ".json");
        try
        {
            Directory.CreateDirectory(exportDirectory);
            input.Cancellation.ThrowIfCancellationRequested();
            input.Progress?.Report(progress);
            var (exitCode, error) = await EngineWorker.RunAsync(engineDirectory,
                arguments.Append(stagedStep).Append(stagedReport), input.Cancellation);
            if (exitCode != 0)
                return CommandResult.Fail($"Compago 生成或回读失败（退出码 {exitCode}）：{error}");

            using var report = JsonDocument.Parse(await File.ReadAllTextAsync(stagedReport, input.Cancellation));
            var reply = resultFactory(destination, report.RootElement.Clone());
            input.Cancellation.ThrowIfCancellationRequested();
            File.Move(stagedStep, destination);
            return reply;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or JsonException)
        {
            return CommandResult.Fail($"Compago 导出失败：{error.Message}");
        }
        finally
        {
            DeleteStagedFile(stagedReport);
            DeleteStagedFile(stagedStep);
        }
    }

    private static void DeleteStagedFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
