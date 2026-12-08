using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.TransmissionGear;

namespace Compago;

internal static class TransmissionGearCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.gear";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "依据 GB/T 1356-2001 / 1357-2008 与 GB/T 12368 / 12369 生成直齿、斜齿、人字、内齿、直齿锥齿轮与齿条 STEP",
        Example = Name + " type=spur module_mm=2 teeth=24 width_mm=20",
        Parameters =
        [
            new() { Name = "type", Default = DefaultType, AllowedValues = AllowedTypes,
                Description = "齿轮型式：spur 直齿圆柱、helical 斜齿圆柱、herringbone 人字齿、internal 内齿圈、bevel 直齿锥齿轮、rack 直齿条" },
            new() { Name = "module_mm", Type = ParamType.Double, Required = true,
                Description = "GB/T 1357-2008 标准模数（mm）：0.5–20（常用 1、1.25、1.5、2、2.5、3、4、5、6、8、10 等）" },
            new() { Name = "teeth", Type = ParamType.Int, Required = true,
                Description = "齿数 z（圆柱 10–150，内齿 24–160，锥齿轮 12–80，齿条 5–100）" },
            new() { Name = "width_mm", Type = ParamType.Double, Required = false,
                Description = "齿宽 b（mm），省略时按模数与齿轮型式自动选用标准齿宽" },
            new() { Name = "helix_angle_deg", Type = ParamType.Double, Required = false,
                Description = "螺旋角 β（°），用于 helical（5–35，默认 15）与 herringbone（10–35，默认 25）" },
            new() { Name = "hand", Required = false, AllowedValues = AllowedHands,
                Description = "斜齿轮旋向（仅 helical）：right 右旋（默认）或 left 左旋" },
            new() { Name = "mate_teeth", Type = ParamType.Int, Required = false,
                Description = "配对锥齿轮齿数 z2（仅 bevel，默认等于 teeth 即 1:1 90° 等顶隙锥齿轮）" },
            new() { Name = "outer_diameter_mm", Type = ParamType.Double, Required = false,
                Description = "内齿圈外径（mm，仅 internal，省略时按标准最小壁厚自动确定）" },
            new() { Name = "height_mm", Type = ParamType.Double, Required = false,
                Description = "齿条总高（mm，仅 rack，省略时按模数自动确定）" },
            new() { Name = "profile_shift", Type = ParamType.Double, Required = false,
                Description = "变位系数 x（-0.5 至 +1.0，默认 0；用于圆柱齿轮与内齿圈）" },
            new() { Name = "structure", Default = DefaultStructure, AllowedValues = AllowedStructures,
                Description = "轮体结构（仅轴装圆柱齿轮）：auto 自动选型、solid 实心、web 腹板、holed 孔板、spoked 轮辐" },
            new() { Name = "hub_type", Default = DefaultHubType, AllowedValues = AllowedHubTypes,
                Description = "轮毂型式：auto 自动（轴装默认 b、内齿/齿条无）、a 平齐、b 单侧凸台、c 双侧对称凸台" },
            new() { Name = "bore_mm", Type = ParamType.Double, Required = false,
                Description = "中心轴孔直径（mm），省略时按齿根圆壁厚自动选用优选轴孔（仅轴装齿轮）" },
            new() { Name = "keyway", Type = ParamType.Bool, Default = "false",
                Description = "是否按 GB/T 1095-2003 为轴孔加工配套平键键槽（适用 6–200 mm 轴孔）" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        GearSpec spec;
        var gearType = input.GetString("type") ?? DefaultType;
        var moduleMm = input.GetDouble("module_mm");
        var teeth = input.GetInt("teeth");
        double? widthMm = input.Has("width_mm") ? input.GetDouble("width_mm") : null;
        double? helixAngleDeg = input.Has("helix_angle_deg") ? input.GetDouble("helix_angle_deg") : null;
        var hand = input.Has("hand") ? input.GetString("hand") : null;
        int? mateTeeth = input.Has("mate_teeth") ? input.GetInt("mate_teeth") : null;
        double? outerDiaMm = input.Has("outer_diameter_mm") ? input.GetDouble("outer_diameter_mm") : null;
        double? heightMm = input.Has("height_mm") ? input.GetDouble("height_mm") : null;
        var profileShift = input.Has("profile_shift") ? input.GetDouble("profile_shift") : 0.0;
        var structure = input.GetString("structure") ?? DefaultStructure;
        var hubType = input.GetString("hub_type") ?? DefaultHubType;
        double? boreMm = input.Has("bore_mm") ? input.GetDouble("bore_mm") : null;
        var keyway = input.GetBool("keyway", false);

        try
        {
            spec = Resolve(gearType, moduleMm, teeth, widthMm, helixAngleDeg, hand, mateTeeth,
                outerDiaMm, heightMm, profileShift, structure, hubType, boreMm, keyway);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        string OptDouble(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
        string OptInt(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "-";
        string OptString(string? value) => value ?? "-";
        var fileTag = spec.ProductName.ToLowerInvariant();
        return StepExport.RunAsync(input, environment, fileTag,
            [
                "--build-gear-report",
                spec.GearType,
                spec.NormalModuleMm.ToString("R", CultureInfo.InvariantCulture),
                spec.Teeth.ToString(CultureInfo.InvariantCulture),
                OptDouble(widthMm),
                OptDouble(helixAngleDeg),
                OptString(hand),
                OptInt(mateTeeth),
                OptDouble(outerDiaMm),
                OptDouble(heightMm),
                profileShift.ToString("R", CultureInfo.InvariantCulture),
                structure,
                hubType,
                OptDouble(boreMm),
                keyway.ToString(),
            ],
            "正在按国标生成齿轮并回读检验分度圆、齿顶圆、齿根圆、齿宽、轴孔与键槽。",
            (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.ProductName}\n{destination}", new { step_path = destination, specification }));
    }
}
