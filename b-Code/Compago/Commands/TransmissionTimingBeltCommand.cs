using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.TransmissionTimingBelt;
using static Compago.TransmissionTimingPulley;

namespace Compago;

internal static class TransmissionTimingBeltCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.timing_belt";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "依据 GB/T 11616（英制梯形齿）、GB/T 24619（圆弧齿 HTD）与 GB/T 13487（T/AT 公制梯形齿）生成同步带 STEP，支持按可选二维线条排布",
        Example = Name + " section=5M teeth=60 width_mm=15",
        Parameters =
        [
            new() { Name = "section", Required = true, AllowedValues = AllowedSections,
                Description = "同步带齿型：英制 MXL/XXL/XL/L/H/XH/XXH，圆弧齿 3M/5M/8M/14M/20M，公制 T2.5/T5/T10/T20/AT5/AT10/AT20" },
            new() { Name = "teeth", Type = ParamType.Int, Required = false,
                Description = $"同步带齿数（{MinBeltTeeth}–{MaxBeltTeeth}）；传入 path 时可省略并按路径长度自动匹配" },
            new() { Name = "width_mm", Type = ParamType.Double, Required = false,
                Description = "同步带宽度（mm），省略时取各齿型推荐标准带宽" },
            new() { Name = "path", Type = ParamType.String, Required = false,
                Description = "可选二维线条（mm）：支持点列 \"0,0; 120,0; 180,60\"、JSON [[x,y],...] 或 SVG 路径 \"M ... L ... A ... Z\"" },
            new() { Name = "closed", Default = DefaultClosedMode, AllowedValues = AllowedClosedModes,
                Description = "是否闭环：无 path 时 auto 默认环形封闭同步带，有 path 时按首尾或 Z 自动判断" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        TimingBeltSpec spec;
        var section = input.RequireString("section");
        int? teeth = input.Has("teeth") ? input.GetInt("teeth") : null;
        double? widthMm = input.Has("width_mm") ? input.GetDouble("width_mm") : null;
        var path = input.Has("path") ? input.GetString("path") : null;
        var closedMode = input.GetString("closed") ?? DefaultClosedMode;
        try
        {
            spec = TransmissionTimingBelt.Resolve(section, teeth, widthMm, path, closedMode);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        var teethToken = teeth?.ToString(CultureInfo.InvariantCulture) ?? "-";
        var widthToken = widthMm?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
        var pathToken = string.IsNullOrWhiteSpace(path) ? "-" : path;
        var modeTag = spec.HasCustomPath ? (spec.Closed ? "closed-path" : "path") : (spec.Closed ? "loop" : "straight");
        var fileTag = FormattableString.Invariant(
            $"timing-belt-{spec.Profile.Designation}-{spec.Teeth}t-w{spec.WidthMm:0.##}-{modeTag}");

        return StepExport.RunAsync(input, environment, fileTag,
            [
                "--build-timing-belt-report",
                spec.Profile.Designation,
                teethToken,
                widthToken,
                pathToken,
                closedMode,
            ],
            "正在按国家标准生成同步带并回读检验节距、齿高、带背厚、带宽与二维路径位姿。",
            (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.Profile.Designation}-{spec.Teeth}T-{spec.WidthMm:0.##} ({modeTag})\n{destination}",
                    new { step_path = destination, specification }));
    }
}
