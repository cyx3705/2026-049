using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

using static Compago.TransmissionLeadScrew;

namespace Compago;

internal static class TransmissionLeadScrewCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.lead_screw";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "生成公制 Tr 梯形丝杆并回读 STEP，Tr16×4 可选带安装轴端",
        Example = Name + " diameter_mm=16 pitch_mm=4 length_mm=300 end_style=mounted",
        Parameters =
        [
            new() { Name = "diameter_mm", Type = ParamType.Double, Required = true, Description = "公称直径，大径（mm）" },
            new() { Name = "pitch_mm", Type = ParamType.Double, Required = true, Description = "轴向相邻牙距（mm），与公称直径共同选 Tr 规格" },
            new() { Name = "length_mm", Type = ParamType.Double, Required = true,
                Description = FormattableString.Invariant($"两端面之间的总长（mm），通丝最短两个螺距，装机最短 {FixedEndLengthMm + FloatingEndLengthMm + 8} mm，最长 {MaxLengthMm} mm") },
            new() { Name = "starts", Type = ParamType.Int, Default = DefaultStarts.ToString(CultureInfo.InvariantCulture),
                Description = "螺纹头数，1 单头或 2 双头，导程为螺距乘头数" },
            new() { Name = "hand", AllowedValues = ["right", "left"], Default = DefaultHand, Description = "right 右旋，left 左旋" },
            new() { Name = "end_style", AllowedValues = [DefaultEndStyle, Mounted], Default = DefaultEndStyle,
                Description = "plain 通丝，mounted 装机版（Tr16×4），含固定端、轴伸和支撑端" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        ThreadSection section;
        var diameter = input.GetDouble("diameter_mm");
        var pitch = input.GetDouble("pitch_mm");
        var length = input.GetDouble("length_mm");
        var starts = input.GetInt("starts");
        var hand = input.GetString("hand") ?? DefaultHand;
        var endStyle = input.GetString("end_style") ?? DefaultEndStyle;
        try
        {
            section = Resolve(diameter, pitch, length, starts, hand, endStyle);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        var name = section.Designation(starts, hand);
        var mountSuffix = endStyle == Mounted ? "-mounted" : "";
        string Token(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        return StepExport.RunAsync(input, environment, $"lead-screw-{name}{mountSuffix}-L{Token(length)}",
            ["--build-lead-screw-report", Token(diameter), Token(pitch), Token(length), Token(starts), hand, endStyle],
            "正在生成梯形丝杆并回读 STEP 的螺距、导程及旋向。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {name}\n{destination}", new { step_path = destination, specification }));
    }
}
