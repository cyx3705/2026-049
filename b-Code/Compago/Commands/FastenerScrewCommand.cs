using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class FastenerScrewCommand
{
    private const string Name = CompagoIdentity.Domain + ".fastener.screw";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "fastener",
        Summary = "按标准直径、长度和头型生成螺钉或螺栓 STEP",
        Example = Name + " size=M6 length=20 head=cap",
        Parameters =
        [
            new() { Name = "size", Required = true, AllowedValues = ScrewSpecs.Sizes(),
                Description = "公制粗牙公称直径选项，例如 M6；可用直径随头型而定" },
            new() { Name = "length", Required = true, AllowedValues = ScrewSpecs.Lengths(),
                Description = "公称长度选项，单位 mm；沉头量总长，其余从头底量至杆端；按头型和直径查表" },
            new() { Name = "head", Required = true, AllowedValues = ScrewSpecs.Heads(),
                Description = "cap 内六角圆柱头、countersunk 内六角沉头、round 内六角平圆头、hex 全牙六角头、hex_bolt 半牙六角头、hex_flange 六角法兰头" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        ScrewSpecs.Spec spec;
        try
        {
            spec = ScrewSpecs.Resolve(input.RequireString("size"), input.RequireString("length"), input.RequireString("head"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        var row = spec.Dimensions;
        return StepExport.RunAsync(input, environment, $"screw-{row.Head.Id}-{spec.Designation}",
            ["--build-screw-report", row.Size, spec.Length.ToString("G29", CultureInfo.InvariantCulture), row.Head.Id],
            "正在生成螺钉或螺栓，并回读 STEP 校验实体和尺寸。",
            (destination, specification) => CommandResult.Ok(
                $"已回读验证 {spec.Designation} {row.Head.Title}\n{destination}",
                new { step_path = destination, specification }));
    }
}
