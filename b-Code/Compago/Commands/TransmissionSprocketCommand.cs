using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.TransmissionSprocket;

namespace Compago;

internal static class TransmissionSprocketCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.sprocket";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "依据 GB/T 1243-2006（ISO 606）生成滚子链链轮并回读 STEP，支持多排、A/B/C 轮毂与平键键槽",
        Example = Name + " chain=08B teeth=20 strands=1 hub_type=b bore_mm=20 keyway=true",
        Parameters =
        [
            new() { Name = "chain", Required = true, AllowedValues = AllowedChains,
                Description = "GB/T 1243 链号，B 系列 04B–24B 或 A 系列 08A–24A" },
            new() { Name = "teeth", Type = ParamType.Int, Required = true,
                Description = $"链轮齿数 z，{MinTeeth}–{MaxTeeth}" },
            new() { Name = "strands", Type = ParamType.Int, Default = "1",
                AllowedValues = ["1", "2", "3"],
                Description = "链轮排数，1 单排、2 双排、3 三排" },
            new() { Name = "hub_type", Default = DefaultHubType, AllowedValues = AllowedHubTypes,
                Description = "轮毂型式：a 平板式、b 单面凸台、c 双面对称凸台" },
            new() { Name = "bore_mm", Type = ParamType.Double, Required = false,
                Description = "中心轴孔直径（mm），省略时按齿根圆自动取工艺预孔" },
            new() { Name = "keyway", Type = ParamType.Bool, Default = "false",
                Description = "是否按 GB/T 1095-2003 为轴孔加工配套平键键槽（适用 6–200 mm 轴孔）" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        SprocketSpec spec;
        var chain = input.RequireString("chain");
        var teeth = input.GetInt("teeth");
        var strands = input.GetInt("strands");
        var hubType = input.GetString("hub_type") ?? DefaultHubType;
        double? boreMm = input.Has("bore_mm") ? input.GetDouble("bore_mm") : null;
        var keyway = input.GetBool("keyway", false);
        try
        {
            spec = Resolve(chain, teeth, strands, hubType, boreMm, keyway);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        string BoreToken() => boreMm?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
        var fileTag = FormattableString.Invariant(
            $"sprocket-{spec.Chain.Designation}-z{spec.Teeth}-s{spec.Strands}-{spec.HubType}-d{spec.BoreDiameterMm:0.##}");
        return StepExport.RunAsync(input, environment, fileTag,
            ["--build-sprocket-report", spec.Chain.Designation, spec.Teeth.ToString(CultureInfo.InvariantCulture),
                spec.Strands.ToString(CultureInfo.InvariantCulture), spec.HubType, BoreToken(), keyway.ToString()],
            "正在按 GB/T 1243 生成链轮并回读检验齿形、排距、轴孔与键槽。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.ProductName}\n{destination}", new { step_path = destination, specification }));
    }
}
