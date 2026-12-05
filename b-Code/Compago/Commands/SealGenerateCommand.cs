using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class SealGenerateCommand
{
    private const string Name = CompagoIdentity.Domain + ".seal.generate";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "seal",
        Summary = "按型式和安装尺寸生成往复密封圈 STEP",
        Example = Name + " type=FC inner_mm=40 outer_mm=48 groove_length_mm=5",
        Parameters =
        [
            new() { Name = "type", Required = true, AllowedValues = SealSpecs.Types(),
                Description = "FA、FB、FC 防尘圈；Y_piston 活塞和 Y_rod 活塞杆短沟槽 Y 圈；G 鼓形、S 山形" },
            CommandDimensions.Parameter("inner_mm", "安装规格中的内径 d（mm），如 40"),
            CommandDimensions.Parameter("outer_mm", "安装规格中的外径 D（mm），如 48"),
            CommandDimensions.Parameter("groove_length_mm", "沟槽轴向长度 L（mm），如 5"),
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        SealSpecs.Row row;
        try
        {
            var type = input.RequireString("type");
            var size = type.ToUpperInvariant() is "G" or "S" or "Y_PISTON"
                ? CommandDimensions.ReadSize(input, "outer_mm", "inner_mm", "groove_length_mm")
                : CommandDimensions.ReadSize(input, "inner_mm", "outer_mm", "groove_length_mm");
            row = SealSpecs.Resolve(type, size);
        }
        catch (ArgumentException error) { return Task.FromResult(CommandResult.Fail(error.Message)); }
        return StepExport.RunAsync(input, environment, row.Name, ["--build-seal-report", row.Type, row.Size],
            "正在生成密封圈并回读截面。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {row.Name}\n{destination}", new { step_path = destination, specification }));
    }
}
