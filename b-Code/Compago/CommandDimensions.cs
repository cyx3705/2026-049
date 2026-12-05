using System.Globalization;
using HistoryVulcan.Core.Commands;

namespace Compago;

internal static class CommandDimensions
{
    internal static ParameterSpec Parameter(string name, string description, bool required = true) =>
        new() { Name = name, Type = ParamType.Double, Description = description, Required = required };

    internal static double ReadPositive(CommandContext input, string name)
    {
        if (!input.Has(name))
            throw new ArgumentException($"缺少尺寸 {name}。");
        var dimension = input.GetDouble(name);
        if (!double.IsFinite(dimension) || dimension <= 0)
            throw new ArgumentException($"{name} 必须是有限正数。");
        return dimension;
    }

    internal static string ReadSize(CommandContext input, params string[] names)
    {
        var missing = names.Where(name => !input.Has(name)).ToArray();
        if (missing.Length > 0)
            throw new ArgumentException($"缺少尺寸 {string.Join("、", missing)}。");
        return string.Join("x", names.Select(name => ReadPositive(input, name).ToString("R", CultureInfo.InvariantCulture)));
    }
}
