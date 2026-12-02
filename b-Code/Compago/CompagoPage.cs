using System.Text.Json;
using HistoryVulcan.Core.Commands;

namespace Compago;

internal static class CompagoPage
{
    private const string DataCommand = CompagoIdentity.Domain + ".ui.data";
    private const string CategoryChannel = CompagoIdentity.Domain + ".catalog.category";
    private const string AllCategories = "全部";

    internal sealed record Entry(string Title, string Category, CommandDescriptor Command, string Output);

    internal static void Register(ICommandRegistrar registrar, IReadOnlyList<Entry> entries)
    {
        var categories = entries.Select(entry => entry.Category).Distinct(StringComparer.Ordinal);
        registrar.Register(Protocol("describe", "描述 Compago 只读目录页",
            _ => Reply(Describe(categories.Prepend(AllCategories).ToArray()))));
        registrar.Register(Protocol("actions", "返回 Compago 页面的空动作列表",
            _ => Reply(new { schemaVersion = 1, owner = CompagoIdentity.PageOwner, actions = Array.Empty<object>() })));
        registrar.Register(Protocol("data", "按分类读取 Compago 目录项",
            input => Reply(ReadRows(entries, input.GetString("category"))),
            [new() { Name = "category", Description = "目录分类，缺省为全部", Default = AllCategories }]));
    }

    private static CommandDescriptor Protocol(string method, string summary,
        Func<CommandContext, CommandResult> handler, IReadOnlyList<ParameterSpec>? parameters = null) => new()
    {
        Name = CompagoIdentity.Domain + ".ui." + method,
        CommandClass = "ui",
        Summary = summary,
        Example = method == "data" ? DataCommand + " category=" + AllCategories : null,
        Readonly = true,
        HiddenReason = "Aurora 页面内部协议",
        Parameters = parameters ?? [],
        Handler = CommandDescriptor.Sync(handler),
    };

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
                                    kind = "choices", id = "category", label = "分类", channel = CategoryChannel,
                                    value = AllCategories, options = categories,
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
                                command = DataCommand,
                                args = new { category = "{selection." + CategoryChannel + ".value}" },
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

    private static object ReadRows(IEnumerable<Entry> entries, string? category) => entries
        .Where(entry => string.IsNullOrEmpty(category) || category == AllCategories || entry.Category == category)
        .Select(entry => new
        {
            category = entry.Category,
            title = entry.Title,
            command = entry.Command.Name,
            parameters = string.Join(", ", entry.Command.Parameters.Select(parameter => parameter.Name)),
            output = entry.Output,
        })
        .ToArray();

    private static CommandResult Reply(object payload)
    {
        var data = JsonSerializer.SerializeToElement(payload);
        return CommandResult.Ok(data.GetRawText(), data);
    }
}
