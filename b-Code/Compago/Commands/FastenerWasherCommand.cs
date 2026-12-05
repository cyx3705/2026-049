using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

using static Compago.WasherSpecs;

namespace Compago;

internal static class FastenerWasherCommand
{
    private const string Name = CompagoIdentity.Domain + ".fastener.washer";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "fastener",
        Summary = "按型式与离散规格生成平垫、自由状态弹垫或 GB Toolbox 平垫圈、锁紧垫圈与弹性垫圈 STEP",
        Example = Name + " type=flat nominal_mm=6",
        Parameters =
        [
            new() { Name = "type", Required = true, AllowedValues = Types(),
                Description = "选平垫、大平垫、弹性、齿形或止动耳的具体型式和标准版次" },
            new() { Name = "nominal_mm", Type = ParamType.Double,
                Description = "配用件公称直径（mm），如 2.5。省略时列出该型式的可用规格。" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        Spec spec;
        try
        {
            var type = input.RequireString("type");
            if (input.GetString("nominal_mm") is not { } nominal)
            {
                var options = ForType(type);
                var sizes = options.Select(option => option.Size).ToArray();
                return Task.FromResult(CommandResult.Ok($"公称规格可选 {string.Join("、", sizes)}。", new
                {
                    type = options[0].Family.Id,
                    sizes,
                    nominal_mm = options.Select(option => option.Nominal).ToArray(),
                }));
            }
            spec = Resolve(FromNominal(nominal), type);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return StepExport.RunAsync(input, environment, $"washer-{spec.Family.Id}-{spec.Size}",
            ["--build-washer-report", spec.Size, spec.Family.Id],
            "正在生成垫圈，并回读 STEP 校验实体和尺寸。",
            (destination, specification) => CommandResult.Ok(
                $"已回读验证 {spec.Size} {spec.Family.Title}\n{destination}",
                new { step_path = destination, specification, selection = new
                {
                    type = spec.Family.Id, nominal_mm = spec.Nominal,
                    bore_mm = spec.Bore, outside_mm = spec.Outside, thickness_mm = spec.Thickness,
                } }));
    }
}
