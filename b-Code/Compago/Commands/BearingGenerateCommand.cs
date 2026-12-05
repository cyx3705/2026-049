using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class BearingGenerateCommand
{
    private const string Name = CompagoIdentity.Domain + ".bearing.generate";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "按离散安装尺寸和端部形式生成轴承 STEP 装配",
        Example = Name + " type=deep_groove_ball bore_mm=25 outside_mm=52 width_mm=15 closure=shield",
        Parameters =
        [
            new() { Name = "type", Required = true, AllowedValues = BearingSpecs.Types(),
                Description = "deep_groove_ball 单列深沟球、angular_contact_ball 单列角接触球、cylindrical_roller NU 型圆柱滚子、tapered_roller 单列圆锥滚子、thrust_ball 单向推力球、needle_roller 带内圈 NA、needle_roller_rna 无内圈 RNA、needle_roller_hk 冲压外圈 HK、needle_roller_k 无套圈 K、self_aligning_ball 调心球、spherical_roller 调心滚子、double_row_angular_contact_ball 双列角接触球、thrust_cylindrical_roller 推力圆柱滚子、thrust_needle_roller 推力滚针（含两片 AS 垫圈）、thrust_spherical_roller 推力调心滚子、double_row_deep_groove_ball 双列向心球、cylindrical_roller_nn NN 双列圆柱滚子、cylindrical_roller_nnu NNU 双列圆柱滚子、flanged_miniature_ball 凸缘微型球、instrument_precision_ball 仪表球、instrument_precision_roller 仪表滚子、magneto_e / magneto_en 可分离外圈球轴承" },
            CommandDimensions.Parameter("bore_mm", "公称内径（mm）；RNA、HK 和 K 型选滚针内切圆直径 Fw"),
            CommandDimensions.Parameter("outside_mm", "公称主体外径（mm）；K 型选滚针外切圆直径 Ew，凸缘外径由目录确定"),
            CommandDimensions.Parameter("width_mm", "装配轴向尺寸（mm），向心轴承为总宽，推力轴承为总高"),
            new() { Name = "closure", Required = true, AllowedValues = BearingSpecs.ClosureIds(),
                Description = "open 开式；深沟球还可选 shield 双面金属防尘盖或 seal 双面橡胶密封圈" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        BearingSpecs.Spec spec;
        try
        {
            var size = CommandDimensions.ReadSize(input, "bore_mm", "outside_mm", "width_mm");
            spec = BearingSpecs.Resolve(input.RequireString("type"), size, input.RequireString("closure"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return StepExport.RunAsync(input, environment, $"bearing-{spec.FileToken}",
            ["--build-bearing-family-report", spec.Type, spec.Dimensions.Size, spec.Closure.Id],
            "正在生成轴承，并回读 STEP 校验安装尺寸和装配层级。",
            (destination, specification) => CommandResult.Ok(
                $"已回读验证 {spec.Designation} {spec.Family.Title}\n{destination}",
                new { step_path = destination, specification }));
    }
}
