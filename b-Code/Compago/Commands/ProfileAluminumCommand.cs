using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class ProfileAluminumCommand
{
    private const string Name = CompagoIdentity.Domain + ".profile.aluminum";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "profile",
        Summary = "按目录中的国标或欧标商品截面与下料长度生成工业铝型材 STEP",
        Example = Name + " section=eu_4080 length_mm=80",
        Parameters =
        [
            new() { Name = "section", Required = true, AllowedValues = AluminumProfileSpecs.Sections(),
                Description = "gb_ 为国标商品系列，eu_ 为欧标商品系列，完整选项包含固定截面和型号" },
            new() { Name = "length_mm", Type = ParamType.Double, Required = true,
                Description = "沿 +Z 的垂直下料长度，单位 mm，50–6000" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        var length = input.GetDouble("length_mm");
        AluminumProfileSpecs.Section section;
        try
        {
            section = AluminumProfileSpecs.Resolve(input.RequireString("section"), length);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        var lengthToken = AluminumProfileSpecs.LengthToken(length);
        return StepExport.RunAsync(input, environment, $"aluminum-{section.Id}-{lengthToken}",
            ["--build-aluminum-profile-report", section.Id, lengthToken],
            "正在生成铝型材并回读 STEP 截面。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {section.Model} 铝型材 {lengthToken} mm\n{destination}",
                    new { step_path = destination, specification }));
    }
}
