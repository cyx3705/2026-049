using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class ProfileBracketCommand
{
    private const string Name = CompagoIdentity.Domain + ".profile.bracket";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "profile",
        Summary = "按厂商目录型号生成 90° 外装压铸角码 STEP，可按槽系装配 T 型螺母和螺丝",
        Example = Name + " model=TPFE-408-4040 hardware=eu",
        Parameters =
        [
            new() { Name = "model", Required = true, AllowedValues = ProfileBracketSpecs.Models(),
                Description = "完整厂商型号，型号固定了两腿安装尺寸、孔位及配套槽型" },
            new() { Name = "hardware", AllowedValues = ProfileTNutSpecs.Types(),
                Description = "可选配套槽系，gb 国标、eu 欧标；每个安装孔配一颗螺丝和一个 T 型螺母。省略时生成单件角码" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        var model = ProfileBracketSpecs.Resolve(input.RequireString("model"));
        ProfileBracketSpecs.Mount? mount = null;
        if (input.Has("hardware"))
        {
            try
            {
                mount = ProfileBracketSpecs.ResolveHardware(model, input.RequireString("hardware"));
            }
            catch (ArgumentException error)
            {
                return Task.FromResult(CommandResult.Fail(error.Message));
            }
        }

        var type = mount?.Fasteners.Type;
        var part = type is null ? "角码" : $"角码及 {type} 紧固件装配";
        var stem = type is null ? $"bracket-{model.Id}" : $"bracket-{model.Id}-{type}";
        string[] args = type is null ? ["--build-bracket-report", model.Id] : ["--build-bracket-kit-report", model.Id, type];
        return StepExport.RunAsync(input, environment, stem, args, $"正在生成{part}并回读 STEP。", (destination, specification) =>
            CommandResult.Ok($"已回读验证 {model.Id} {part}\n{destination}", new { step_path = destination, specification }));
    }
}
