using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class FastenerPinCommand
{
    private const string Name = CompagoIdentity.Domain + ".fastener.pin";
    private const string Kind = "pin";

    internal static CommandDescriptor Create(IModuleContext context)
    {
        var environment = context.Environment;
        var families = KeyPinSpecs.Families.Where(family => family.Kind == Kind).ToArray();
        return new()
        {
            Name = Name,
            CommandClass = "fastener",
            Summary = "按 GB Toolbox 型式与规格生成销并回读 STEP",
            Example = Name + " type=cylindrical size=6 length=30",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = families.SelectMany(f => f.Types).ToArray(),
                    Description = "销的结构型式，后缀 a/b/c/d 对应标准型式" },
                new() { Name = "size", Required = true, AllowedValues = families.SelectMany(f => f.Rows.Keys).Distinct().ToArray(),
                    Description = "型式对应的公称直径（mm）；开口销选配用孔径" },
                new() { Name = "length", Required = true,
                    AllowedValues = families.SelectMany(f => f.Rows.Values).SelectMany(r => r.Lengths).Distinct().ToArray(),
                    Description = "标准公称长度（mm），随型式和直径查表" },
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
            var size = input.RequireString("size");
            spec = KeyPinSpecs.Resolve(Kind, type, size, input.GetString("length"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }
        return StepExport.RunAsync(input, environment, spec.Name,
            ["--build-key-pin-report", Kind, spec.Type, spec.Size, spec.LengthOption ?? "-"],
            "正在生成销并回读 STEP。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.Name}\n{destination}", new { step_path = destination, specification }));
    }
}
