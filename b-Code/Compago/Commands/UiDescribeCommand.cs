using HistoryVulcan.Core.Commands;

namespace Compago;

internal static class UiDescribeCommand
{
    internal static CommandDescriptor Create(IReadOnlyList<CompagoPage.Entry> entries)
    {
        var categories = entries.Select(entry => entry.Category).Distinct(StringComparer.Ordinal);
        return new()
        {
            Name = CompagoIdentity.Domain + ".ui.describe",
            CommandClass = "ui",
            Summary = "描述 Compago 只读目录页",
            Readonly = true,
            HiddenReason = CompagoPage.HiddenReason,
            Parameters = [],
            Handler = CommandDescriptor.Sync(_ => Execute(categories)),
        };
    }

    private static CommandResult Execute(IEnumerable<string> categories) =>
        CompagoPage.Reply(Describe(categories.Prepend(CompagoPage.AllCategories).ToArray()));

    private static object Describe(string[] categories) => new
    {
        schemaVersion = 1,
        owner = CompagoIdentity.PageOwner,
        pages = new[]
        {
            new
            {
                id = CompagoIdentity.Domain,
                title = CompagoIdentity.Name,
                scene = CompagoIdentity.PageOwner,
                placement = new { side = "center", visible = true, singleton = true },
                content = new
                {
                    type = "stack",
                    gap = "tight",
                    children = new object[]
                    {
                        new
                        {
                            type = "panel",
                            id = "compago-filter",
                            rows = new[] { new
                            {
                                mode = "flex",
                                widgets = new[] { new
                                {
                                    kind = "choices", id = "category", label = "分类", channel = CompagoPage.CategoryChannel,
                                    value = CompagoPage.AllCategories, options = categories,
                                } },
                            } },
                        },
                        new
                        {
                            type = "table",
                            id = "compago-catalog",
                            rowKey = "command",
                            dataSource = new
                            {
                                command = UiDataCommand.Name,
                                args = new { category = "{selection." + CompagoPage.CategoryChannel + ".value}" },
                            },
                            columns = new[]
                            {
                                new { key = "category", title = "分类", width = "80" },
                                new { key = "title", title = "名称", width = "100" },
                                new { key = "command", title = "指令", width = "250" },
                                new { key = "parameters", title = "参数", width = "*" },
                                new { key = "output", title = "输出", width = "100" },
                            },
                        },
                    },
                },
            },
        },
    };
}
