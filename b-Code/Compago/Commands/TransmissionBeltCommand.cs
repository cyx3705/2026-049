using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.TransmissionBelt;

namespace Compago;

internal static class TransmissionBeltCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.belt";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "按配套带轮槽型生成普通 V 带、窄 V 带、多楔带、平带和圆带 STEP，支持二维路径",
        Example = Name + " section=SPA length_mm=800 grooves=2 pulley_diameter_mm=125",
        Parameters =
        [
            new() { Name = "section", Required = true, AllowedValues = TransmissionPulley.AllowedSections,
                Description = "与带轮一致的规格：普通 V 带、窄 V 带、多楔带、FLAT 平带或 R3–R12 圆带" },
            new() { Name = "length_mm", Type = ParamType.Double, Required = false,
                Description = "路径基准长度（mm）。有 path 时可省略，指定值须与路径长度相符；无 path 时默认参考轮直径乘 π" },
            new() { Name = "grooves", Type = ParamType.Int, Default = "1",
                Description = "配套轮槽数。V 带和圆带每槽一根，多楔带每槽一楔，FLAT 固定为 1" },
            new() { Name = "width_mm", Type = ParamType.Double, Required = false,
                Description = "FLAT 平带宽度（mm），默认取配套轮推荐宽度的 85%" },
            new() { Name = "thickness_mm", Type = ParamType.Double, Required = false,
                Description = "FLAT 平带厚度（mm），默认 2 mm" },
            new() { Name = "pulley_diameter_mm", Type = ParamType.Double, Required = false,
                Description = "配套带轮的名义直径（mm），用于选择 V 槽角、平带推荐宽度及缺省长度" },
            new() { Name = "path", Type = ParamType.String, Required = false,
                Description = "可选二维基准线（mm），支持点列、JSON 或 SVG；圆弧与相邻段须相切" },
            new() { Name = "closed", Default = DefaultClosedMode, AllowedValues = AllowedClosedModes,
                Description = "auto 在无 path 时生成环形带，有 path 时按首尾或 Z 判断；false 可生成开口带" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        var section = input.RequireString("section");
        var length = OptionalDouble("length_mm");
        var grooves = input.Has("grooves") ? input.GetInt("grooves") : 1;
        var width = OptionalDouble("width_mm");
        var thickness = OptionalDouble("thickness_mm");
        var diameter = OptionalDouble("pulley_diameter_mm");
        var path = input.GetString("path");
        var closed = input.GetString("closed") ?? DefaultClosedMode;

        BeltSpec spec;
        try
        {
            spec = Resolve(section, length, grooves, width, thickness, diameter, path, closed);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return StepExport.RunAsync(input, environment, spec.ProductName,
            ["--build-belt-report", spec.Section.Designation, Number(length),
                grooves.ToString(CultureInfo.InvariantCulture), Number(width), Number(thickness), Number(diameter),
                string.IsNullOrWhiteSpace(path) ? "-" : path, closed],
            "正在生成配套传动带并从 STEP 回读截面、路径与带体数量。",
            (destination, specification) => CommandResult.Ok($"已回读验证 {spec.ProductName}\n{destination}",
                new { step_path = destination, specification }));

        double? OptionalDouble(string name) => input.Has(name) ? input.GetDouble(name) : null;
    }

    private static string Number(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
}
