using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class SupportTwinBearingCommand
{
    private const string Name = CompagoIdentity.Domain + ".support.twin_bearing";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "生成双列轴承座并导出保留装配层级的 STEP",
        Example = Name + " shaft_diameter_mm=25 spacing_mm=84",
        Parameters =
        [
            new() { Name = "shaft_diameter_mm", Type = ParamType.Double, Required = true,
                Description = "阶梯轴轴颈直径，单位 mm，允许 18–26" },
            new() { Name = "spacing_mm", Type = ParamType.Double, Required = true,
                Description = "两列轴承的中心距，单位 mm，允许 32–140" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static async Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        var diameter = input.GetDouble("shaft_diameter_mm");
        var spacing = input.GetDouble("spacing_mm");
        if (!(diameter is >= 18 and <= 26 && spacing is >= 32 and <= 140))
            return CommandResult.Fail("轴径须为 18–26 mm，两列轴承中心距须为 32–140 mm。");

        return await StepExport.RunAsync(input, environment, FormattableString.Invariant($"twin-bearing-d{diameter}-s{spacing}"),
            ["--build-report", diameter.ToString("R", CultureInfo.InvariantCulture),
                spacing.ToString("R", CultureInfo.InvariantCulture)],
            "正在生成轴承座，并回读 STEP 校验装配层级与位姿。",
            (destination, measurements) =>
            {
                var assemblies = measurements.GetProperty("assembly_count").GetInt32();
                var parts = measurements.GetProperty("part_count").GetInt32();
                return CommandResult.Ok($"已回读验证 STEP AP242（{assemblies} 个装配节点、{parts} 个实体实例）\n{destination}",
                    new { step_path = destination, shaft_diameter_mm = diameter, spacing_mm = spacing, measurements });
            });
    }
}
