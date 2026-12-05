using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class FastenerRingCommand
{
    private const string Name = CompagoIdentity.Domain + ".fastener.ring";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "fastener",
        Summary = "按 GB Toolbox 型式与离散尺寸生成挡圈并回读 STEP",
        Example = Name + " type=e_ring size=4",
        Parameters =
        [
            new() { Name = "type", Required = true, AllowedValues = RingSpecs.Types(),
                Description = "孔轴弹性挡圈、钢丝挡圈、夹紧与开口挡圈、轴肩、轴端和锁紧挡圈" },
            new() { Name = "size", Required = true, AllowedValues = RingSpecs.Sizes(),
                Description = "Toolbox 规格选项（mm）；螺钉及螺栓紧固轴端挡圈选外径" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        RingSpecs.Spec row;
        try { row = RingSpecs.Resolve(input.RequireString("type"), input.RequireString("size")); }
        catch (ArgumentException error) { return Task.FromResult(CommandResult.Fail(error.Message)); }
        return StepExport.RunAsync(input, environment, row.Name, ["--build-ring-report", row.Family.Type, row.Row.Size],
            "正在生成挡圈并回读 STEP。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {row.Name}\n{destination}", new { step_path = destination, specification }));
    }
}
