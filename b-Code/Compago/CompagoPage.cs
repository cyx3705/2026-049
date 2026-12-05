using System.Text.Json;
using HistoryVulcan.Core.Commands;

namespace Compago;

internal static class CompagoPage
{
    internal const string CategoryChannel = CompagoIdentity.Domain + ".catalog.category";
    internal const string AllCategories = "全部";
    internal const string HiddenReason = "Aurora 页面内部协议";

    internal sealed record Entry(string Title, string Category, CommandDescriptor Command, string Output = "STEP AP242");

    internal static CommandResult Reply(object payload)
    {
        var data = JsonSerializer.SerializeToElement(payload);
        return CommandResult.Ok(data.GetRawText(), data);
    }
}
