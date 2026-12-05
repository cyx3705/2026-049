using HistoryVulcan.Core.Commands;

namespace Compago;

internal static class UiDataCommand
{
    internal const string Name = CompagoIdentity.Domain + ".ui.data";

    internal static CommandDescriptor Create(IReadOnlyList<CompagoPage.Entry> entries) => new()
    {
        Name = Name,
        CommandClass = "ui",
        Summary = "按分类读取 Compago 目录项",
        Example = Name + " category=" + CompagoPage.AllCategories,
        Readonly = true,
        HiddenReason = CompagoPage.HiddenReason,
        Parameters =
        [
            new() { Name = "category", Description = "目录分类，缺省为全部", Default = CompagoPage.AllCategories },
        ],
        Handler = CommandDescriptor.Sync(input => Execute(input, entries)),
    };

    private static CommandResult Execute(CommandContext input, IReadOnlyList<CompagoPage.Entry> entries) =>
        CompagoPage.Reply(ReadRows(entries, input.GetString("category")));

    private static object ReadRows(IEnumerable<CompagoPage.Entry> entries, string? category) => entries
        .Where(entry => string.IsNullOrEmpty(category) || category == CompagoPage.AllCategories || entry.Category == category)
        .Select(entry => new
        {
            category = entry.Category,
            title = entry.Title,
            command = entry.Command.Name,
            parameters = string.Join(", ", entry.Command.Parameters.Select(parameter => parameter.Name)),
            output = entry.Output,
        })
        .ToArray();
}
