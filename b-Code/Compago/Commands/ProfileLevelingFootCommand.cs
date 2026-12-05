using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class ProfileLevelingFootCommand
{
    private const string Name = CompagoIdentity.Domain + ".profile.leveling_foot";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "profile",
        Summary = "按底盘和螺纹尺寸生成圆盘万向可调地脚 STEP 装配",
        Example = Name + " base_diameter_mm=60 thread_mm=12 thread_length_mm=68",
        Parameters =
        [
            new() { Name = "base_diameter_mm", Type = ParamType.Int, Required = true,
                Description = "圆底盘公称直径（mm），可选 40、50、60" },
            new() { Name = "thread_mm", Type = ParamType.Int, Required = true,
                Description = "公制粗牙公称直径（mm），可选 8、10、12、16" },
            new() { Name = "thread_length_mm", Type = ParamType.Int, Required = true,
                Description = "螺纹段长度（mm）。M8 可选 43、68，M10 和 M12 可选 43、68、98，M16 可选 68、108、148、168" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        LevelingFootSpecs.Spec spec;
        try
        {
            spec = LevelingFootSpecs.Resolve(input.GetDouble("base_diameter_mm"), input.GetDouble("thread_mm"),
                input.GetDouble("thread_length_mm"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return StepExport.RunAsync(input, environment, spec.Id,
            ["--build-leveling-foot-report", spec.Foot.Diameter.ToString(CultureInfo.InvariantCulture),
                spec.Thread.ToString(CultureInfo.InvariantCulture), spec.Length.ToString(CultureInfo.InvariantCulture)],
            "正在生成圆盘万向地脚并回读 STEP 装配。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 Φ{spec.Foot.Diameter} / M{spec.Thread}×{spec.Length} 地脚\n{destination}",
                    new { step_path = destination, specification }));
    }
}
