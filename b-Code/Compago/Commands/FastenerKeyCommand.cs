using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class FastenerKeyCommand
{
    private const string Name = CompagoIdentity.Domain + ".fastener.key";
    private const string Kind = "key";

    private static readonly ParameterSpec[] Dimensions =
    [
        CommandDimensions.Parameter("width_mm", "普通键或半月形键的公称宽度 b；花键为单齿宽度（mm）", required: false),
        CommandDimensions.Parameter("height_mm", "普通键的公称高度；半月形键为弓高（mm）", required: false),
        CommandDimensions.Parameter("arc_diameter_mm", "半月形键的底弧直径（mm），仅 woodruff 使用", required: false),
        CommandDimensions.Parameter("shaft_diameter_mm", "切向键的配套轴公称直径（mm）", required: false),
        new() { Name = "teeth", Type = ParamType.Int, Description = "矩形花键的齿数，例如 6" },
        CommandDimensions.Parameter("minor_diameter_mm", "矩形花键的公称小径（mm）", required: false),
        CommandDimensions.Parameter("major_diameter_mm", "矩形花键的公称大径（mm）", required: false),
    ];

    internal static CommandDescriptor Create(IModuleContext context)
    {
        var environment = context.Environment;
        var families = KeyPinSpecs.Families.Where(family => family.Kind == Kind).ToArray();
        return new()
        {
            Name = Name,
            CommandClass = "fastener",
            Summary = "按 GB Toolbox 型式与规格生成键并回读 STEP",
            Example = Name + " type=parallel_a width_mm=8 height_mm=7 length=40",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = families.SelectMany(f => f.Types).ToArray(),
                    Description = "键的结构型式，后缀 a/b/c/d 对应标准型式" },
                .. Dimensions,
                new() { Name = "length",
                    AllowedValues = families.SelectMany(f => f.Rows.Values).SelectMany(r => r.Lengths).Distinct().ToArray(),
                    Description = "标准公称长度（mm），半月形键和切向键省略" },
            ],
            Handler = input => ExecuteAsync(input, environment),
        };
    }

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        KeyPinSpecs.Spec spec;
        try
        {
            var type = input.RequireString("type");
            var size = ReadKeySize(input, type);
            spec = KeyPinSpecs.Resolve(Kind, type, size, input.GetString("length"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }
        return StepExport.RunAsync(input, environment, spec.Name,
            ["--build-key-pin-report", Kind, spec.Type, spec.Size, spec.LengthOption ?? "-"],
            "正在生成键并回读 STEP。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.Name}\n{destination}", new { step_path = destination, specification }));
    }

    private static string ReadKeySize(CommandContext input, string type)
    {
        var dimensions = Dimensions.Select(parameter => parameter.Name);
        string[] used = type switch
        {
            "woodruff" => ["width_mm", "height_mm", "arc_diameter_mm"],
            "tangential" or "tangential_reinforced" => ["shaft_diameter_mm"],
            "spline" => ["teeth", "minor_diameter_mm", "major_diameter_mm", "width_mm"],
            _ => ["width_mm", "height_mm"],
        };
        var unexpected = dimensions.Except(used).Where(input.Has).ToArray();
        if (unexpected.Length > 0)
            throw new ArgumentException($"{type} 不适用尺寸 {string.Join("、", unexpected)}。");
        return CommandDimensions.ReadSize(input, used);
    }
}
