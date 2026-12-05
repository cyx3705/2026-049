using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class ProfileMachineFrameCommand
{
    private const string Name = CompagoIdentity.Domain + ".profile.machine_frame";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "profile",
        Summary = "按外包长宽高和分格规则生成带桌板、角码和调平脚的双层机台",
        Example = Name + " length_mm=2100 width_mm=850 height_mm=900 mode=fixed_bay",
        Parameters =
        [
            CommandDimensions.Parameter("length_mm", "外包长度沿 X，400–6000 mm"),
            CommandDimensions.Parameter("width_mm", "外包宽度沿 Y，300–2400 mm"),
            CommandDimensions.Parameter("height_mm", "接地面至桌板上表面的成品总高，450–1800 mm，包含 12 mm 桌板"),
            new() { Name = "mode", AllowedValues = ProfileMachineFrameSpecs.Modes(),
                Default = ProfileMachineFrameSpecs.FixedBay,
                Description = "fixed_bay 定格长、proportional 定比例。每条格线在宽度两侧各设一脚，最多 16 格" },
            CommandDimensions.Parameter("bay_length_mm", "定格长模式的纵向柱中心距，300–1500 mm，默认 800", required: false),
            CommandDimensions.Parameter("bay_ratio", "定比例模式的目标纵向格长除以横向柱中心距，0.75–3，默认 1.5。实际纵向等分", required: false),
            new() { Name = "tabletop_screw_head", AllowedValues = ProfileMachineFrameSpecs.TabletopScrewHeads(),
                Default = ProfileMachineFrameSpecs.Countersunk,
                Description = "桌板螺钉头型，countersunk 为锥形沉头，cap 为圆柱头配平底沉孔。头顶均低于桌面 1 mm" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        ProfileMachineFrameSpecs.Layout layout;
        var mode = input.RequireString("mode");
        double? bayLength = input.Has("bay_length_mm") ? input.GetDouble("bay_length_mm") : null;
        double? bayRatio = input.Has("bay_ratio") ? input.GetDouble("bay_ratio") : null;
        try
        {
            layout = ProfileMachineFrameSpecs.Resolve(input.GetDouble("length_mm"), input.GetDouble("width_mm"),
                input.GetDouble("height_mm"), mode, bayLength, bayRatio, input.RequireString("tabletop_screw_head"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return StepExport.RunAsync(input, environment, "machine-frame",
            ["--build-machine-frame-report", Token(layout.Length), Token(layout.Width), Token(layout.Height),
                layout.Mode, Token(bayLength), Token(bayRatio), layout.TabletopScrewHead],
            "正在按分格规则生成机台框架并回读 STEP。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {layout.FootCount} 脚机台框架\n{destination}",
                    new { step_path = destination, specification }));

        static string Token(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
    }
}
