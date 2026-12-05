using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class FastenerNutCommand
{
    private const string Name = CompagoIdentity.Domain + ".fastener.nut";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "fastener",
        Summary = "按螺纹规格和类型生成六角螺母 STEP",
        Example = Name + " diameter_mm=10 pitch_mm=1.25 type=thin",
        Parameters =
        [
            CommandDimensions.Parameter(HexNut.Diameter.Name, HexNut.Diameter.Description, HexNut.Diameter.Required),
            CommandDimensions.Parameter(HexNut.Pitch.Name, HexNut.Pitch.Description, HexNut.Pitch.Required),
            new() { Name = HexNut.Type.Name, Required = HexNut.Type.Required, AllowedValues = HexNutSpecs.Types(),
                Description = HexNut.Type.Description },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        HexNutSpecs.Spec spec;
        string size;
        try
        {
            size = HexNutSpecs.ThreadSize(CommandDimensions.ReadPositive(input, HexNut.Diameter.Name),
                input.Has(HexNut.Pitch.Name) ? CommandDimensions.ReadPositive(input, HexNut.Pitch.Name) : null);
            spec = HexNutSpecs.Resolve(size, input.RequireString(HexNut.Type.Name));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return StepExport.RunAsync(input, environment, $"nut-{spec.Thread}-{spec.Type}",
            ["--build-nut-report", size, spec.Type],
            "正在生成六角螺母，并回读 STEP 校验实体和尺寸。",
            (destination, specification) => CommandResult.Ok(
                FormattableString.Invariant($"已回读验证 {spec.Thread} 螺母，厚 {spec.Thickness:G29} mm、对边 {spec.AcrossFlats} mm\n{destination}"),
                new { step_path = destination, specification }));
    }
}
