using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.TransmissionTimingPulley;

namespace Compago;

internal static class TransmissionTimingPulleyCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.timing_pulley";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "依据 GB/T 11361（英制梯形齿）、GB/T 24619（圆弧齿 HTD）与 GB/T 13487 / ISO 17396（T/AT 公制梯形齿）生成同步轮 STEP",
        Example = Name + " section=5M teeth=24 width_mm=15 flange=auto structure=auto hub_type=b keyway=true",
        Parameters =
        [
            new() { Name = "section", Required = true, AllowedValues = AllowedSections,
                Description = "同步带轮齿型：英制 MXL/XXL/XL/L/H/XH/XXH，圆弧齿 3M/5M/8M/14M/20M，公制 T2.5/T5/T10/T20/AT5/AT10/AT20" },
            new() { Name = "teeth", Type = ParamType.Int, Required = true,
                Description = "同步轮齿数（各齿型最小推荐齿数至 150）" },
            new() { Name = "width_mm", Type = ParamType.Double, Required = false,
                Description = "配套同步带名义带宽（mm），省略时取各齿型推荐标准带宽；带轮齿面宽按国标自动加放间隙" },
            new() { Name = "flange", Default = DefaultFlangeMode, AllowedValues = AllowedFlangeModes,
                Description = "挡边法兰型式：auto（外径 ≤ 200 mm 双挡边、更大无挡边）、double 双挡边、single 单挡边、none 无挡边" },
            new() { Name = "structure", Default = DefaultStructure, AllowedValues = AllowedStructures,
                Description = "轮体结构：auto 自动选型、solid 实心、web 腹板、holed 孔板、spoked 轮辐" },
            new() { Name = "hub_type", Default = DefaultHubType, AllowedValues = AllowedHubTypes,
                Description = "轮毂型式：a 平齐型、b 单侧凸台、c 双侧对称凸台" },
            new() { Name = "bore_mm", Type = ParamType.Double, Required = false,
                Description = "中心轴孔直径（mm），省略时按齿根圆壁厚空间自动选用优选轴孔" },
            new() { Name = "keyway", Type = ParamType.Bool, Default = "false",
                Description = "是否按 GB/T 1095-2003 为轴孔加工配套平键键槽（适用 6–200 mm 轴孔）" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        TimingPulleySpec spec;
        var section = input.RequireString("section");
        var teeth = input.GetInt("teeth");
        double? widthMm = input.Has("width_mm") ? input.GetDouble("width_mm") : null;
        var flange = input.GetString("flange") ?? DefaultFlangeMode;
        var structure = input.GetString("structure") ?? DefaultStructure;
        var hubType = input.GetString("hub_type") ?? DefaultHubType;
        double? boreMm = input.Has("bore_mm") ? input.GetDouble("bore_mm") : null;
        var keyway = input.GetBool("keyway", false);
        try
        {
            spec = Resolve(section, teeth, widthMm, flange, structure, hubType, boreMm, keyway);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        string OptToken(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
        var fileTag = spec.ProductName.ToLowerInvariant();
        return StepExport.RunAsync(input, environment, fileTag,
            [
                "--build-timing-pulley-report",
                spec.Profile.Designation,
                spec.Teeth.ToString(CultureInfo.InvariantCulture),
                OptToken(widthMm),
                flange,
                spec.Structure,
                spec.HubType,
                OptToken(boreMm),
                keyway.ToString(),
            ],
            "正在按国家标准生成同步轮并回读检验齿顶圆、齿根圆、挡边法兰、轴孔与键槽。",
            (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.ProductName}\n{destination}", new { step_path = destination, specification }));
    }
}
