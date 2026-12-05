using System.Globalization;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

using static Compago.WasherSpecs;

namespace Compago;

internal static class FastenerWasherCommand
{
    private const string Name = CompagoIdentity.Domain + ".fastener.washer";

    internal static CommandDescriptor Create(IModuleContext context) => new()
    {
        Name = Name,
        CommandClass = "fastener",
        Summary = "按型式与离散规格生成平垫、自由状态弹垫或 GB Toolbox 平垫圈、锁紧垫圈与弹性垫圈 STEP",
        Example = Name + " family=toothed tooth_side=internal tooth_form=serrated nominal_mm=10",
        Parameters = WasherSelection.SelectionParameters(),
        Handler = input => ExecuteAsync(input, context.Environment),
    };

    private static Task<CommandResult> ExecuteAsync(CommandContext input, IModuleEnvironment environment)
    {
        WasherSpecs.Spec spec;
        try
        {
            var selection = WasherSelection.SelectWasher(input);
            if (selection.Choices != null) return Task.FromResult(selection.Choices);
            spec = selection.Selected!;
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return StepExport.RunAsync(input, environment, $"washer-{spec.Family.Id}-{spec.Size}",
            ["--build-washer-report", spec.Size, spec.Family.Id],
            "正在生成垫圈，并回读 STEP 校验实体和尺寸。",
            (destination, specification) => CommandResult.Ok(
                $"已回读验证 {spec.Size} {spec.Family.Title}\n{destination}",
                new { step_path = destination, specification, selection = WasherSelection.AttributesOf(spec, input) }));
    }
}

internal static class WasherSelection
{
    private sealed record Form(string Family, string? Series = null, string? Grade = null,
        string? Edge = null, string? Fit = null, string? ToothSide = null, string? ToothForm = null,
        string? Seat = null, string? Tab = null, string? SpringForm = null, string? Opening = null);

    // A/C is one Toolbox geometry qualified for either product grade.
    private static Form FormOf(Spec s) => s.Family.Id switch
    {
        "flat" or "plain_normal_a" => new("plain", "normal", "A", "plain", "bolt"),
        "large" => new("plain", "large", "A", "plain", "bolt"),
        "plain_large_ac" => new("plain", "large", "A/C", "plain", "bolt"),
        "plain_small_a" => new("plain", "small", "A", "plain", "bolt"),
        "plain_c" => new("plain", "normal", "C", "plain", "bolt"),
        "plain_chamfer_a" => new("plain", "normal", "A", "chamfered", "bolt"),
        "plain_extra_large_c" => new("plain", "extra_large", "C", "plain", "bolt"),
        "plain_pin" => new("plain", Fit: "pin", Edge: "plain"),
        "lock_internal_tooth" => new("toothed", ToothSide: "internal", ToothForm: "tooth", Seat: "flat"),
        "lock_internal_serrated" => new("toothed", ToothSide: "internal", ToothForm: "serrated", Seat: "flat"),
        "lock_external_tooth" => new("toothed", ToothSide: "external", ToothForm: "tooth", Seat: "flat"),
        "lock_external_serrated" => new("toothed", ToothSide: "external", ToothForm: "serrated", Seat: "flat"),
        "lock_countersunk_tooth" => new("toothed", ToothSide: "external", ToothForm: "tooth", Seat: "countersunk"),
        "lock_countersunk_serrated" => new("toothed", ToothSide: "external", ToothForm: "serrated", Seat: "countersunk"),
        "lock_long_tab" => new("tab", Tab: "single"),
        "lock_double_tab" => new("tab", Tab: "double"),
        "lock_external_tab" => new("tab", Tab: "external"),
        "lock_round_nut" => new("tab", Tab: "round_nut"),
        "spring" or "spring_standard_1987" => new("spring", "normal", SpringForm: "single_coil", Opening: "open"),
        "spring_light" => new("spring", "light", SpringForm: "single_coil", Opening: "open"),
        "spring_heavy" => new("spring", "heavy", SpringForm: "single_coil", Opening: "open"),
        "saddle_spring" => new("spring", SpringForm: "saddle", Opening: "open"),
        "saddle_elastic" => new("spring", SpringForm: "saddle", Opening: "closed"),
        "wave_spring" => new("spring", SpringForm: "wave", Opening: "open"),
        "wave_elastic" => new("spring", SpringForm: "wave", Opening: "closed"),
        _ => throw new InvalidDataException($"未登记垫圈属性 {s.Family.Id}")
    };

    private sealed record Field(string Name, string Description, Func<Spec, string?> Read,
        ParamType Type = ParamType.String, bool Enum = false);

    private static Field Feature(string name, string description, Func<Form, string?> read) =>
        new(name, description, s => read(FormOf(s)), Enum: true);
    private static Field Dimension(string name, string description, Func<Spec, double?> read) =>
        new(name, description, s => read(s)?.ToString("0.########", CultureInfo.InvariantCulture), ParamType.Double);
    private static double? Nonzero(double? value) => value is > 0 ? value : null;

    private static readonly Field[] SelectorFields =
    [
        Feature("family", "垫圈类别：平垫、齿形锁紧、止动耳、弹性", f => f.Family),
        Feature("series", "尺寸系列，平垫按大小，弹簧垫圈按轻重", f => f.Series),
        Feature("grade", "平垫圈产品等级 A 或 C", f => f.Grade),
        Feature("edge", "平垫外缘：普通或倒角", f => f.Edge),
        Feature("fit", "平垫配用螺栓或销轴", f => f.Fit),
        Feature("tooth_side", "齿在内缘或外缘", f => f.ToothSide),
        Feature("tooth_form", "齿形或锯齿形", f => f.ToothForm),
        Feature("seat", "平型或沉头型，按模板的标准分类", f => f.Seat),
        Feature("tab_form", "单耳、双耳、外舌或圆螺母用止动形式", f => f.Tab),
        Feature("spring_form", "单圈、鞍形或波形", f => f.SpringForm),
        Feature("opening", "弹性垫圈的开口或闭环", f => f.Opening),
        new("standard", "GB/T 标准号，不含年份，例如 97.1", s => s.Family.Standard.Split(' ')[1].Split('-')[0]),
        new("edition", "标准年份，例如 1985 或 2002", s => s.Family.Standard.Split('-')[1], ParamType.Int),
        Dimension("bore_mm", "公称规格所对应的内孔直径", s => (double)s.Bore),
        Dimension("outside_mm", "规格表外径", s => (double)s.Outside),
        Dimension("thickness_mm", "规格表厚度", s => (double)s.Thickness),
        new("teeth", "齿形垫圈的齿数", s => s.FlatLock is { Teeth: > 0 } r ? r.Teeth.ToString(CultureInfo.InvariantCulture) : null, ParamType.Int),
        Dimension("chamfer_mm", "倒角尺寸", s => Nonzero(s.FlatLock?.Chamfer)),
        Dimension("tab_width_mm", "耳宽或舌宽", s => Nonzero(s.FlatLock?.TabWidth)),
        Dimension("tab_height_mm", "内舌翻起高度", s => Nonzero(s.FlatLock?.TabHeight)),
        Dimension("bend_radius_mm", "外舌弯曲内半径", s => Nonzero(s.FlatLock?.BendRadius)),
        Dimension("tab_length_mm", "耳或外舌的 L 尺寸", s => s.FlatLock?.TabLength),
        Dimension("second_tab_length_mm", "双耳的 L1 尺寸", s => s.FlatLock?.SecondTabLength),
        Dimension("body_width_mm", "单耳止动垫圈的 B1 尺寸", s => s.FlatLock?.BodyWidth),
        Dimension("corner_radius_mm", "单耳或双耳模板的 r 尺寸", s => s.FlatLock?.CornerRadius),
        Dimension("pitch_diameter_mm", "圆螺母止动垫圈的 D1 尺寸", s => s.FlatLock?.PitchDiameter),
        Dimension("hole_to_tab_mm", "圆螺母止动垫圈的 a 尺寸", s => s.FlatLock?.HoleToTab),
        Dimension("section_width_mm", "开口弹簧垫圈的截面径向宽度", s => FormOf(s) is { Family: "spring", Opening: "open" } ? (double)((s.Outside-s.Bore)/2) : null),
        Dimension("free_height_mm", "标准自由高度或 Toolbox 表中展开高度", s => (double?)s.FreeHeight),
        Dimension("slit_width_mm", "Toolbox 切缝的法向宽度", s => Nonzero(s.Toolbox?.SlotWidth)),
        Dimension("slit_angle_deg", "Toolbox 切缝角度（度）", s => s.Toolbox is { SlotWidth: > 0 } t ? t.Form.SlotAngleDeg : null)
    ];

    private static string[] Values(Field field, IEnumerable<Spec> rows) => rows.Select(field.Read)
        .OfType<string>().SelectMany(v => v.Split('/')).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    internal static ParameterSpec[] SelectionParameters() =>
    [
        .. SelectorFields.Take(1).Select(DescribeField),
        new() { Name = "nominal_mm", Type = ParamType.Double, Description = "配用螺栓或销轴的公称直径（mm），如 10 或 2.5。" },
        .. SelectorFields.Skip(1).Select(DescribeField),
        new() { Name = "type", Description = "兼容已有复合型式代码，如 lock_external_serrated。" },
        new() { Name = "size", Description = "兼容已有尺寸写法，如 M10。" }
    ];

    private static ParameterSpec DescribeField(Field f) => new()
    {
        Name = f.Name, Description = f.Description, Type = f.Type,
        AllowedValues = f.Enum ? Values(f, Specs) : null
    };

    internal static Dictionary<string, string> AttributesOf(Spec spec, CommandContext input)
    {
        var attributes = new Dictionary<string, string>
        {
            ["nominal_mm"] = spec.Nominal.ToString("G29", CultureInfo.InvariantCulture)
        };
        foreach (var field in SelectorFields)
            if (field.Read(spec) is string value)
                attributes[field.Name] = field.Name == "grade" && input.GetString("grade") is string grade
                    ? grade.ToUpperInvariant() : value;
        return attributes;
    }

    internal static (Spec? Selected, CommandResult? Choices) SelectWasher(CommandContext input)
    {
        var legacyType = input.GetString("type");
        var size = input.GetString("size");
        if (input.GetString("nominal_mm") is string nominal)
        {
            var canonical = FromNominal(nominal);
            if (size != null && !size.Equals(canonical, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"nominal_mm 对应 {canonical}，与 size={size} 不一致。");
            size = canonical;
        }
        IEnumerable<Spec> candidates = Specs;
        if (legacyType != null)
        {
            candidates = candidates.Where(s => s.Family.Id.Equals(legacyType, StringComparison.OrdinalIgnoreCase));
            if (!candidates.Any()) throw new ArgumentException($"未收录垫圈型式 {legacyType}。");
        }
        foreach (var field in SelectorFields)
        {
            if (input.GetString(field.Name) is not string value) continue;
            if (field.Type != ParamType.String)
            {
                if (!decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    throw new ArgumentException($"{field.Name} 数值无效。");
                value = number.ToString("G29", CultureInfo.InvariantCulture);
            }
            candidates = candidates.Where(row => field.Read(row)?.Split('/').Contains(value, StringComparer.OrdinalIgnoreCase) == true);
        }
        var rows = candidates.ToArray();
        if (rows.Length == 0) throw new ArgumentException("没有标准规格符合这些参数，请核对型式、版次和专属尺寸。");
        var sizes = rows.Select(r => r.Nominal).Distinct().Order().Select(SizeName).ToArray();
        if (size != null)
        {
            rows = rows.Where(r => r.Size.Equals(size, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (rows.Length == 0) throw new ArgumentException($"未收录 {size}，可选 {string.Join("、", sizes)}。");
            if (rows.Length == 1) return (rows[0], null);
        }

        var fields = SelectorFields.Where(f => !input.Has(f.Name)).Select(f => (field: f, values: Values(f, rows)))
            .Where(x => x.values.Length > 0).ToArray();
        var forms = rows.Select(r => r.Family.Id).Distinct().ToArray();
        var options = fields.Where(x => (x.field.Enum || x.field.Name is "edition" or "standard")
                && (forms.Length == 1 || x.values.Length > 1 || rows.Any(r => x.field.Read(r) == null)))
            .ToDictionary(x => x.field.Name, x => x.values);
        if (input.GetString("family") == null && legacyType == null && options.TryGetValue("family", out var families) && families.Length > 1)
            options = new() { ["family"] = families };
        var dimensions = options.Count == 1 && options.ContainsKey("family") ? Array.Empty<string>() : fields.Where(x => x.field.Type != ParamType.String && x.field.Name != "edition")
            .Select(x => x.field.Name).ToArray();
        var listed = forms.Length == 1 ? (size == null ? sizes : [size]) : Array.Empty<string>();
        var message = listed.Length > 0 ? $"公称规格可选 {string.Join("、", listed)}。" :
            "可继续选 " + string.Join("；", options.Select(x => $"{x.Key}={string.Join("/", x.Value)}")) + "。";
        if (dimensions.Length > 0) message += " 可按 " + string.Join("、", dimensions) + " 筛选。";
        return (null, CommandResult.Ok(message, new { type = forms.Length == 1 ? forms[0] : legacyType, options, dimensions, sizes = listed }));
    }
}
