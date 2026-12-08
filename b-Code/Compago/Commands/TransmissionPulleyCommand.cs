using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.TransmissionPulley;

namespace Compago;

internal static class TransmissionPulleyCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.pulley";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "依据 GB/T 13575.1（V带）、GB/T 16588（多楔带）、GB/T 11358（平带）与圆带 U 型槽标准生成带轮并回读 STEP（不含同步带）",
        Example = Name + " section=SPA diameter_mm=125 grooves=2 structure=auto hub_type=c keyway=true",
        Parameters =
        [
            new() { Name = "section", Required = true, AllowedValues = AllowedSections,
                Description = "带轮槽型/系列：普通V带 Y/Z/A/B/C/D/E、窄V带 SPZ/SPA/SPB/SPC、多楔带 PH/PJ/PK/PL/PM、平带 FLAT、圆带 R3–R12" },
            new() { Name = "diameter_mm", Type = ParamType.Double, Required = true,
                Description = "V带为基准直径 dd，多楔带为有效直径 de，平带为外径 d，圆带为节圆直径 dp（mm）" },
            new() { Name = "grooves", Type = ParamType.Int, Default = "1",
                Description = "槽数或楔数（V带 1–12，多楔带 1–24，圆带 1–8，平带 FLAT 固定为 1）" },
            new() { Name = "width_mm", Type = ParamType.Double, Required = false,
                Description = "轮宽（mm），仅用于平带轮 FLAT（省略时按 GB/T 11358 自动选用标准宽）" },
            new() { Name = "structure", Default = DefaultStructure, AllowedValues = AllowedStructures,
                Description = "轮体结构：auto 自动按直径选型、solid 实心、web 腹板、holed 孔板、spoked 轮辐" },
            new() { Name = "crowned", Default = DefaultCrowned, AllowedValues = AllowedCrowned,
                Description = "平带轮轮冠凸度（GB/T 11358）：auto 对 FLAT 自动带凸度、true 强制、false 平直圆柱面" },
            new() { Name = "hub_type", Default = DefaultHubType, AllowedValues = AllowedHubTypes,
                Description = "轮毂型式：a 平齐型、b 单侧凸台、c 双侧对称凸台" },
            new() { Name = "bore_mm", Type = ParamType.Double, Required = false,
                Description = "中心轴孔直径（mm），省略时按槽底空间自动选用优选轴孔" },
            new() { Name = "keyway", Type = ParamType.Bool, Default = "false",
                Description = "是否按 GB/T 1095-2003 为轴孔加工配套平键键槽（适用 6–200 mm 轴孔）" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        PulleySpec spec;
        var section = input.RequireString("section");
        var diameter = input.GetDouble("diameter_mm");
        var grooves = input.GetInt("grooves");
        double? widthMm = input.Has("width_mm") ? input.GetDouble("width_mm") : null;
        var structure = input.GetString("structure") ?? DefaultStructure;
        var crowned = input.GetString("crowned") ?? DefaultCrowned;
        var hubType = input.GetString("hub_type") ?? DefaultHubType;
        double? boreMm = input.Has("bore_mm") ? input.GetDouble("bore_mm") : null;
        var keyway = input.GetBool("keyway", false);
        try
        {
            spec = Resolve(section, diameter, grooves, widthMm, structure, crowned, hubType, boreMm, keyway);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        string OptToken(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
        var fileTag = spec.ProductName.ToLowerInvariant();
        return StepExport.RunAsync(input, environment, fileTag,
            [
                "--build-pulley-report",
                spec.Section.Designation,
                spec.NominalDiameterMm.ToString("R", CultureInfo.InvariantCulture),
                spec.Grooves.ToString(CultureInfo.InvariantCulture),
                OptToken(widthMm),
                spec.Structure,
                crowned,
                spec.HubType,
                OptToken(boreMm),
                keyway.ToString(),
            ],
            "正在生成带轮并回读 STEP 的槽型、外径、轮宽、轴孔与键槽。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.ProductName}\n{destination}", new { step_path = destination, specification }));
    }
}
