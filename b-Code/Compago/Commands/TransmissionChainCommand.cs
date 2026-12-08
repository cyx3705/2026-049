using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;
using static Compago.TransmissionChain;
using static Compago.TransmissionSprocket;

namespace Compago;

internal static class TransmissionChainCommand
{
    private const string Name = CompagoIdentity.Domain + ".transmission.chain";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "transmission",
        Summary = "依据 GB/T 1243-2006（ISO 606）生成滚子链条 STEP 装配，支持单/双/三排及按可选二维线条排布链节",
        Example = Name + " chain=08B strands=1 links=12",
        Parameters =
        [
            new() { Name = "chain", Required = true, AllowedValues = AllowedChains,
                Description = "GB/T 1243 链号，B 系列 04B–24B 或 A 系列 08A–24A" },
            new() { Name = "strands", Type = ParamType.Int, Default = "1",
                AllowedValues = ["1", "2", "3"],
                Description = "链条排数，1 单排、2 双排、3 三排" },
            new() { Name = "links", Type = ParamType.Int, Required = false,
                Description = $"链节数（{MinLinks}–{MaxLinks}）；传入 path 时可省略并按路径长度自动排布" },
            new() { Name = "path", Type = ParamType.String, Required = false,
                Description = "可选二维线条（mm）：支持点列 \"0,0; 100,0; 160,60\"、JSON [[x,y],...] 或 SVG 路径 \"M ... L ... A ... Z\"" },
            new() { Name = "closed", Default = DefaultClosedMode, AllowedValues = AllowedClosedModes,
                Description = "是否闭环：auto 按线条首尾或 Z 自动判断，true 强制闭环（偶数节），false 保持开口" },
        ],
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        TransmissionChain.ChainSpec spec;
        var chain = input.RequireString("chain");
        var strands = input.GetInt("strands");
        int? links = input.Has("links") ? input.GetInt("links") : null;
        var path = input.Has("path") ? input.GetString("path") : null;
        var closedMode = input.GetString("closed") ?? DefaultClosedMode;
        try
        {
            spec = TransmissionChain.Resolve(chain, strands, links, path, closedMode);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        var linksToken = links?.ToString(CultureInfo.InvariantCulture) ?? "-";
        var pathToken = string.IsNullOrWhiteSpace(path) ? "-" : path;
        var modeTag = spec.HasCustomPath ? (spec.Closed ? "closed-path" : "path") : "straight";
        var fileTag = FormattableString.Invariant(
            $"chain-{spec.Dimensions.Base.Designation}-x{spec.Strands}-{spec.Links}L-{modeTag}");

        return StepExport.RunAsync(input, environment, fileTag,
            ["--build-chain-report", spec.Dimensions.Base.Designation,
                spec.Strands.ToString(CultureInfo.InvariantCulture), linksToken, pathToken, closedMode],
            "正在按 GB/T 1243 生成滚子链条并回读检验节距、排距与二维线条排布位姿。",
            (destination, specification) =>
                CommandResult.Ok($"已回读验证 {spec.ProductName}\n{destination}", new { step_path = destination, specification }));
    }
}
