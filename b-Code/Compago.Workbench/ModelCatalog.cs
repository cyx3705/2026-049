using HistoryVulcan.Core.Commands;

internal sealed record ModelPreset(string Id, string Category, string Title, string Source)
{
    internal bool RendersViews => Id == "compago.render.views";
    internal int PreviewTimeoutMinutes { get; init; } = 3;
}

internal sealed record Field(string Id, string Label, string Value, string[]? Options,
    bool Required, bool Numeric, bool Integer, string? Mode, bool Advanced, string Description);

internal static class ModelCatalog
{
    internal static readonly ModelPreset[] All =
    [
        new("compago.support.twin_bearing", "轴承座", "双列轴承座", "TwinBearingSupport.cs"),
        new("compago.fastener.nut", "紧固件", "螺母", "HexNut.cs"),
        new("compago.fastener.screw", "紧固件", "螺钉", "FastenerScrew.cs"),
        new("compago.fastener.washer", "紧固件", "垫圈", "FastenerWasher.cs"),
        new("compago.fastener.key", "紧固件", "键", "FastenerKey.cs"),
        new("compago.fastener.pin", "紧固件", "销", "FastenerPin.cs"),
        new("compago.fastener.ring", "紧固件", "挡圈", "FastenerRing.cs"),
        new("compago.bearing.generate", "轴承", "轴承", "StandardBearing.cs"),
        new("compago.profile.aluminum", "型材", "铝型材", "ProfileAluminum.cs"),
        new("compago.profile.bracket", "型材", "角码", "ProfileBracket.cs"),
        new("compago.profile.t_nut", "型材", "T 型螺母", "ProfileTNut.cs"),
        new("compago.profile.leveling_foot", "型材", "调平地脚", "ProfileLevelingFoot.cs"),
        new("compago.profile.machine_frame", "型材", "机台", "ProfileMachineFrame.cs"),
        new("compago.render.views", "渲染", "三视图和等轴测", "RenderViewsCommand.cs"),
        new("compago.seal.generate", "密封件", "往复运动密封圈", "ReciprocatingSeal.cs"),
        new("compago.seal.o_ring", "密封件", "O 型圈", "SealORing.cs"),
        new("compago.transmission.lead_screw", "传动件", "梯形丝杆", "TransmissionLeadScrew.cs")
        {
            PreviewTimeoutMinutes = 6,
        },
    ];

    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        ["section"] = "截面", ["model"] = "型号", ["hardware"] = "配套槽系",
        ["length"] = "长 (mm)", ["length_mm"] = "长 (mm)", ["width_mm"] = "宽 (mm)",
        ["height_mm"] = "高 (mm)", ["mode"] = "排布", ["bay_length_mm"] = "格长 (mm)",
        ["bay_ratio"] = "格长比例", ["tabletop_screw_head"] = "桌板螺钉", ["type"] = "类型",
        ["series"] = "系列", ["slot_mm"] = "槽宽 (mm)", ["thread_mm"] = "螺纹 (mm)",
        ["base_diameter_mm"] = "底盘直径 (mm)", ["thread_length_mm"] = "螺纹长 (mm)",
        ["shaft_diameter_mm"] = "轴径 (mm)", ["spacing_mm"] = "间距 (mm)",
        ["diameter_mm"] = "直径 (mm)", ["pitch_mm"] = "螺距 (mm)", ["head"] = "头型",
        ["starts"] = "头数", ["hand"] = "旋向", ["end_style"] = "轴端",
        ["size"] = "规格", ["family"] = "型式", ["nominal_mm"] = "公称直径 (mm)",
        ["tooth_side"] = "齿位置", ["tooth_form"] = "齿形", ["bore_mm"] = "内径 (mm)",
        ["outside_mm"] = "外径 (mm)", ["closure"] = "端部", ["inner_mm"] = "内径 (mm)",
        ["outer_mm"] = "外径 (mm)", ["groove_length_mm"] = "槽长 (mm)",
        ["cross_section_mm"] = "线径 (mm)", ["step_path"] = "STEP 路径", ["hidden_lines"] = "隐藏线",
    };

    internal static ModelPreset Resolve(string id) =>
        All.FirstOrDefault(model => model.Id == id) ?? throw new ArgumentException("请选择可预览的指令。");

    internal static Field[] Fields(CommandDescriptor command, string root)
    {
        var example = command.Example is null ? null : CommandParser.Parse(command.Example).Named;
        return command.Parameters.Select(parameter =>
        {
            var value = SampleValue(command.Name, parameter.Name, root)
                ?? example?.GetValueOrDefault(parameter.Name) ?? parameter.Default ?? "";
            var mode = command.Name != "compago.profile.machine_frame" ? null : parameter.Name switch
            {
                "bay_length_mm" => "fixed_bay",
                "bay_ratio" => "proportional",
                _ => null,
            };
            var options = parameter.Type == ParamType.Bool ? ["true", "false"] : parameter.AllowedValues;
            return new Field(parameter.Name, Labels.GetValueOrDefault(parameter.Name, parameter.Name), value,
                options is { Length: > 0 } ? options : null, parameter.Required,
                parameter.Type is ParamType.Double or ParamType.Int, parameter.Type == ParamType.Int,
                mode, !parameter.Required && value.Length == 0, parameter.Description);
        }).ToArray();
    }

    private static string? SampleValue(string command, string parameter, string root) => (command, parameter) switch
    {
        ("compago.profile.aluminum", "section") => "eu_j4040ge",
        ("compago.profile.aluminum", "length_mm") => "300",
        ("compago.profile.machine_frame", "bay_length_mm") => "800",
        ("compago.profile.machine_frame", "bay_ratio") => "1.5",
        ("compago.render.views", "step_path") => Path.Combine(root, "b-Samples", "NutFamilies", "M10x1.25-nylon.step"),
        _ => null,
    };
}
