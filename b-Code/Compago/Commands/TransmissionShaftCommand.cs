using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class TransmissionShaftCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.shaft";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "组合圆柱段和锥段生成轴，支持通孔、端部倒角、键槽、轴肩圆角及 STEP 回读",
        Example = Name + " segments=20x25,30x50,24:16x20 bore_mm=8 start_chamfer_mm=1 end_chamfer_mm=0.5"
            + " keyways=4:14:5:2,42:20:8:3:90 shoulder_fillets=1:1,2:0.6",
        Parameters =
        [
            new() { Name = "segments", Required = true,
                Description = "沿 +Z 排列的轴段，以逗号分隔。圆柱段填直径x长度，锥段填起始直径:末端直径x长度（mm）" },
            new() { Name = "bore_mm", Type = ParamType.Double, Default = "0", Description = "同轴通孔直径（mm），0 为实心" },
            new() { Name = "start_chamfer_mm", Type = ParamType.Double, Default = "0",
                Description = "起始端外缘 45° 倒角的端面径向减量（mm），0 为直边" },
            new() { Name = "end_chamfer_mm", Type = ParamType.Double, Default = "0",
                Description = "末端外缘 45° 倒角的端面径向减量（mm），0 为直边" },
            new() { Name = "keyways", Description = "圆头键槽列表，以逗号分隔。每槽填 起点Z:总长:宽:深[:周向角度]。尺寸用 mm，角度用度，从 +X 转向 +Y，默认 0°" },
            new() { Name = "shoulder_fillets", Description = "轴肩根部圆角列表，以逗号分隔。每项填 段号:半径（mm），例如 2:0.6 指第 2 段与第 3 段之间的轴肩" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        var segments = input.RequireString("segments");
        var bore = input.GetDouble("bore_mm");
        var startChamfer = input.GetDouble("start_chamfer_mm");
        var endChamfer = input.GetDouble("end_chamfer_mm");
        var keyways = input.GetString("keyways");
        var shoulderFillets = input.GetString("shoulder_fillets");
        try
        {
            TransmissionShaft.Resolve(segments, bore, startChamfer, endChamfer, keyways, shoulderFillets);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        static string Token(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        return StepExport.RunAsync(input, environment, "shaft",
            ["--build-shaft-report", segments, Token(bore), Token(startChamfer), Token(endChamfer),
                keyways ?? "-", shoulderFillets ?? "-"],
            "正在生成轴并回读 STEP 的轴段、键槽及轴肩圆角。", (destination, specification) =>
                CommandResult.Ok($"已回读验证轴\n{destination}", new { step_path = destination, specification }));
    }
}
