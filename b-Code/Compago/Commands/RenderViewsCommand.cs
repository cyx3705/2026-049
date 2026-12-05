using System.ComponentModel;
using System.Text.Json;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class RenderViewsCommand
{
    private const string Name = CompagoIdentity.Domain + ".render.views";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "render",
        Summary = "把 STEP 零件或装配体渲染为带毫米刻度和尺寸的四视图 PNG",
        Example = Name + " step_path=\"C:/models/part.step\"",
        Parameters =
        [
            new() { Name = "step_path", Required = true, Description = "已有 .step 或 .stp 文件的绝对路径" },
            new() { Name = "hidden_lines", Type = ParamType.Bool, Default = "true",
                Description = "在三视图显示灰色虚线表示遮挡边，默认 true" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static async Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        var engineDirectory = Path.Combine(environment.PackageDirectory, "engine");
        var hidden = input.GetBool("hidden_lines", true);
        var root = Path.Combine(environment.DataDirectory, "renderings");
        var id = Guid.NewGuid().ToString("N");
        var staging = Path.Combine(root, "." + id);
        var destination = Path.Combine(root, id);
        try
        {
            var path = RenderViews.ResolveStep(input.RequireString("step_path"));
            if (!EngineWorker.Available(engineDirectory))
                return CommandResult.Fail("Compago 候选包缺少 OCCT 渲染运行时。");
            input.Progress?.Report("正在生成主视、俯视、右视和等轴测图。");
            var (exitCode, error) = await EngineWorker.RunAsync(engineDirectory,
                [RenderViews.Command, path, staging, hidden.ToString()], input.Cancellation);
            if (exitCode != 0)
                return CommandResult.Fail($"Compago 渲染失败（退出码 {exitCode}）：{error}");
            var report = await RenderViews.ReadReportAsync(staging, input.Cancellation);
            input.Cancellation.ThrowIfCancellationRequested();
            Directory.Move(staging, destination);
            return CommandResult.Ok($"已渲染四个视图\n{Path.Combine(destination, RenderViews.Sheet)}",
                RenderViews.Result(destination, hidden, report));
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException or Win32Exception or JsonException)
        {
            return CommandResult.Fail($"Compago 渲染失败：{error.Message}");
        }
        finally
        {
            RenderViews.DeleteStaged(staging);
        }
    }
}
