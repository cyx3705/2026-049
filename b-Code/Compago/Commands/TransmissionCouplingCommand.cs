using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.TransmissionCoupling;

namespace Compago;

internal static class TransmissionCouplingCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.coupling";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "依据 GB/T 5272（梅花 LM）、GB/T 5843（凸缘 GY/GYS）、GB/T 4323（弹性套柱销 LT）、GB/T 5014（弹性柱销 LX）与 JB/T 9147（膜片 JMI）生成国标联轴器 STEP 装配体",
        Example = Name + " model=LM85 bore1_mm=20 bore2_mm=25 bore_type=Y keyway=true",
        Parameters =
        [
            new() { Name = "model", Required = true, AllowedValues = AllowedModels,
                Description = "国标/行标联轴器型号：LM50–LM200（梅花弹性），GY1–GY8 / GYS1–GYS8（凸缘/对中榫），LT1–LT8（弹性套柱销），LX1–LX6（弹性柱销），JMI1–JMI6（膜片）" },
            new() { Name = "bore1_mm", Type = ParamType.Double, Required = false,
                Description = "主动端轴孔直径（mm），省略时按型号范围选用标准优选中心孔径" },
            new() { Name = "bore2_mm", Type = ParamType.Double, Required = false,
                Description = "从动端轴孔直径（mm），省略时与 bore1_mm 相同" },
            new() { Name = "bore_type", Default = DefaultBoreType, AllowedValues = AllowedBoreTypes,
                Description = "按 GB/T 3852-2017 选择圆柱轴孔长度系列：Y 长圆柱孔，J 短圆柱孔" },
            new() { Name = "keyway", Type = ParamType.Bool, Default = "false",
                Description = "是否按 GB/T 1095-2003 为两端轴孔加工平键键槽（适用 6–200 mm 轴孔）" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        CouplingSpec spec;
        var model = input.RequireString("model");
        double? bore1Mm = input.Has("bore1_mm") ? input.GetDouble("bore1_mm") : null;
        double? bore2Mm = input.Has("bore2_mm") ? input.GetDouble("bore2_mm") : null;
        var boreType = input.GetString("bore_type") ?? DefaultBoreType;
        var keyway = input.GetBool("keyway", false);
        try
        {
            spec = Resolve(model, bore1Mm, bore2Mm, boreType, keyway);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        string OptToken(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
        var fileTag = spec.ProductName.ToLowerInvariant();
        return StepExport.RunAsync(input, environment, fileTag,
            [
                "--build-coupling-report",
                spec.Model.Designation,
                OptToken(bore1Mm),
                OptToken(bore2Mm),
                spec.BoreType,
                keyway.ToString(),
            ],
            "正在按国家标准生成联轴器装配体并回读检验外径、总长、轴孔、键槽及零干涉。",
            (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.ProductName}\n{destination}", new { step_path = destination, specification }));
    }
}
