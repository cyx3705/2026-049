using HistoryVulcan.Core.Commands;

namespace Compago;

internal static class UiActionsCommand
{
    internal static CommandDescriptor Create() => new()
    {
        Name = CompagoIdentity.Domain + ".ui.actions",
        CommandClass = "ui",
        Summary = "返回 Compago 页面的空动作列表",
        Readonly = true,
        HiddenReason = CompagoPage.HiddenReason,
        Parameters = [],
        Handler = CommandDescriptor.Sync(Execute),
    };

    private static CommandResult Execute(CommandContext _) =>
        CompagoPage.Reply(new { schemaVersion = 1, owner = CompagoIdentity.PageOwner, actions = Array.Empty<object>() });
}
