using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class ProfileTNutCommand
{
    private const string Name = CompagoIdentity.Domain + ".profile.t_nut";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "profile",
        Summary = "按型材槽系和螺纹生成 T 型螺母 STEP",
        Example = Name + " type=eu series=40 slot_mm=8 thread_mm=6",
        Parameters =
        [
            new() { Name = "type", Required = true, AllowedValues = ProfileTNutSpecs.Types(),
                Description = "配套工业型材类别，gb 为国标系列，eu 为欧标系列" },
            new() { Name = "series", Type = ParamType.Int, Required = true,
                Description = "型材系列编号，国标 30 或 40，欧标 20、30、40 或 45" },
            new() { Name = "slot_mm", Type = ParamType.Int,
                Description = "目录公称槽宽，填写 6、8 或 10；欧标 40 系列必填" },
            new() { Name = "thread_mm", Type = ParamType.Int, Required = true,
                Description = "公制粗牙公称直径（mm），如 6 表示 M6；随槽系查表" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        ProfileTNutSpecs.Model model;
        try
        {
            model = ProfileTNutSpecs.Resolve(input.RequireString("type"), input.GetDouble("series"),
                input.Has("slot_mm") ? input.GetDouble("slot_mm") : null, input.GetDouble("thread_mm"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }
        return StepExport.RunAsync(input, environment, model.Id,
            ["--build-profile-t-nut-report", model.Family.Type, model.Family.Series.ToString(CultureInfo.InvariantCulture),
                model.Family.Slot.ToString(CultureInfo.InvariantCulture), model.Thread.ToString(CultureInfo.InvariantCulture)],
            "正在生成型材 T 型螺母并回读 STEP。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {model.SupplierModel ?? model.Id}\n{destination}", new { step_path = destination, specification }));
    }
}
