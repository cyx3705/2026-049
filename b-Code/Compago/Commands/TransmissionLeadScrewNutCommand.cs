using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.TransmissionLeadScrewNut;

namespace Compago;

internal static class TransmissionLeadScrewNutCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.lead_screw_nut";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "生成配套 Tr16×4 单头右旋丝杆的圆柱螺母并回读 STEP",
        Example = FormattableString.Invariant($"{Name} outside_mm={DefaultOutsideDiameterMm} length_mm={DefaultLengthMm}"),
        Parameters =
        [
            new() { Name = "outside_mm", Type = ParamType.Double, Default = Token(DefaultOutsideDiameterMm),
                Description = $"圆柱主体外径（mm），{MinOutsideDiameterMm}–{MaxOutsideDiameterMm}" },
            new() { Name = "length_mm", Type = ParamType.Double, Default = Token(DefaultLengthMm),
                Description = $"两端面的轴向距离（mm），{MinLengthMm}–{MaxLengthMm}" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        var outside = input.GetDouble("outside_mm");
        var length = input.GetDouble("length_mm");
        try
        {
            ValidateEnvelope(outside, length);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return StepExport.RunAsync(input, environment, $"lead-screw-nut-{Designation}-D{Token(outside)}-L{Token(length)}",
            ["--build-lead-screw-nut-report", Token(outside), Token(length)],
            "正在生成 Tr16×4 丝杆螺母并回读验证螺纹与配合。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {Designation} 丝杆螺母\n{destination}", new { step_path = destination, specification }));
    }

    private static string Token(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
