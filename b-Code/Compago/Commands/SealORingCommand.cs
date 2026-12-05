using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class SealORingCommand
{
    private const string Name = CompagoIdentity.Domain + ".seal.o_ring";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "seal",
        Summary = "按国标规格生成自由状态的 O 型圈 STEP",
        Example = Name + " series=G inner_mm=25 cross_section_mm=2.65",
        Parameters =
        [
            new() { Name = "series", Required = true, AllowedValues = ORingSpecs.Series(),
                Description = "GB/T 3452.1 尺寸系列，A 航空用，G 一般用途" },
            CommandDimensions.Parameter("inner_mm", "公称内径 d1（mm），如 25"),
            CommandDimensions.Parameter("cross_section_mm", "圆截面线径 d2（mm），如 2.65"),
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        ORingSpecs.Row row;
        try
        {
            var size = CommandDimensions.ReadSize(input, "inner_mm", "cross_section_mm");
            row = ORingSpecs.Resolve(input.RequireString("series"), size);
        }
        catch (ArgumentException error) { return Task.FromResult(CommandResult.Fail(error.Message)); }
        return StepExport.RunAsync(input, environment, row.Name, ["--build-o-ring-report", row.Series, row.Size],
            "正在生成 O 型圈并回读尺寸。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 O 型圈 {row.Series} {row.Size}\n{destination}", new { step_path = destination, specification }));
    }
}
