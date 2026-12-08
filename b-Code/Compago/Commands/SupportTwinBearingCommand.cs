using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.StandardBearingHousing;

namespace Compago;

internal static class SupportTwinBearingCommand
{
    private const string Name = CompagoIdentity.Domain + ".support.twin_bearing";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "依据 GB/T 7810（UCP/UCF/UCFL/UCT/UCFC/UCPA）、GB/T 7813（SN500）及丝杠支撑座标准（BK/BF/EK/EF/FK/FF）生成标准轴承座 STEP 装配",
        Example = Name + " model=UCP205 include_bearing=true end_cover=none",
        Parameters =
        [
            new() { Name = "model", Required = true, AllowedValues = AllowedModels,
                Description = "标准轴承座型号：外球面带座 UCP201–215、UCF201–215、UCFL201–215、UCT201–215、UCFC201–215、UCPA201–210；剖分立式 SN505–518；丝杠支撑座 BK/BF10–40、EK/EF06–20、FK/FF08–30" },
            new() { Name = "include_bearing", Type = ParamType.Bool, Default = "true",
                Description = "是否包含配套标准轴承、密封圈、油嘴与锁紧螺母/卡簧；false 时仅输出轴承座本体" },
            new() { Name = "end_cover", Default = DefaultEndCover, AllowedValues = AllowedEndCovers,
                Description = "防护端盖形式：none 无端盖、through 通孔端盖、closed 闷盖（适用 UCP/UCF/UCFL/UCT/UCFC/UCPA 及 SN500 系列）" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        HousingSpec spec;
        var model = input.RequireString("model");
        var includeBearing = input.GetBool("include_bearing", true);
        var endCover = input.GetString("end_cover") ?? DefaultEndCover;
        try
        {
            spec = Resolve(model, includeBearing, endCover);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        var fileTag = spec.ProductName.ToLowerInvariant();
        return StepExport.RunAsync(input, environment, fileTag,
            [
                "--build-bearing-housing-report",
                spec.Model.Designation,
                spec.IncludeBearing.ToString(),
                spec.EndCoverId,
            ],
            "正在生成标准轴承座并回读校验安装尺寸、轴孔中心高与装配零干涉。",
            (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.ProductName}（{spec.Model.FamilyLabel}）\n{destination}",
                    new { step_path = destination, specification }));
    }
}
