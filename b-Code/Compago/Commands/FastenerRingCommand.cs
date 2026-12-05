using System.Globalization;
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
        Example = Name + " type=e_ring nominal_mm=2.5",
        Parameters =
        [
            new() { Name = "type", Required = true, AllowedValues = RingSpecs.Types(),
                Description = "孔轴弹性挡圈、钢丝挡圈、夹紧与开口挡圈、轴肩、轴端和锁紧挡圈" },
            new() { Name = "nominal_mm", Type = ParamType.Double, Required = true,
                Description = "按型式查表的公称尺寸（mm），支持 2.5 等小数。螺钉及螺栓紧固轴端挡圈按外径选。" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        RingSpecs.Spec row;
        try
        {
            var type = input.RequireString("type");
            var nominal = input.RequireString("nominal_mm");
            if (!decimal.TryParse(nominal, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || number <= 0)
                throw new ArgumentException("nominal_mm 须为有限正数。");
            var size = number.ToString("G29", CultureInfo.InvariantCulture);
            row = RingSpecs.Resolve(type, size);
        }
        catch (ArgumentException error) { return Task.FromResult(CommandResult.Fail(error.Message)); }
        return StepExport.RunAsync(input, environment, row.Name, ["--build-ring-report", row.Family.Type, row.Row.Size],
            "正在生成挡圈并回读 STEP。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {row.Name}\n{destination}", new { step_path = destination, specification }));
    }
}
