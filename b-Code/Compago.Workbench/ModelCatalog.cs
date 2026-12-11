using HistoryVulcan.Core.Commands;

internal sealed record ModelPreset(string CommandName, string Category, string Title, string Source)
{
    public string Id => FixedType is null ? CommandName : $"{CommandName}.{FixedType}";
    internal string? FixedType { get; init; }
    internal string NominalSample { get; init; } = "2.5";
    internal bool RendersViews => Id == "compago.render.views";
    internal int PreviewTimeoutMinutes { get; init; } = 3;
}

internal sealed record Field(string Id, string Label, string Value, string[]? Options,
    bool Required, bool Numeric, bool Integer, string? Mode, bool Advanced, string Description);

internal static class ModelCatalog
{
    internal static readonly ModelPreset[] All =
    [
        new("compago.fastener.nut", "紧固件", "螺母", "HexNut.cs"),
        new("compago.fastener.screw", "紧固件", "螺钉", "FastenerScrew.cs"),
        new("compago.fastener.washer", "紧固件", "垫圈", "FastenerWasher.cs"),
        Washer("flat", "平垫", "FastenerWasher.cs", "6"),
        Washer("large", "大平垫", "FastenerWasher.cs", "6"),
        Washer("spring", "自由状态弹垫", "FastenerWasher.cs", "8"),
        Washer("lock_long_tab", "单耳止动垫圈", "TabLockWasher.cs", "2.5"),
        Washer("lock_double_tab", "双耳止动垫圈", "TabLockWasher.cs", "2.5"),
        Washer("lock_external_tab", "外舌止动垫圈", "TabLockWasher.cs", "6"),
        Washer("lock_round_nut", "圆螺母用止动垫圈", "TabLockWasher.cs", "10"),
        ToothedWasher("lock_internal_tooth", "内齿锁紧垫圈"),
        ToothedWasher("lock_internal_serrated", "内锯齿锁紧垫圈"),
        ToothedWasher("lock_external_tooth", "外齿锁紧垫圈"),
        ToothedWasher("lock_external_serrated", "外锯齿锁紧垫圈"),
        ToothedWasher("lock_countersunk_tooth", "锥形外齿锁紧垫圈", "6"),
        ToothedWasher("lock_countersunk_serrated", "锥形锯齿锁紧垫圈", "6"),
        new("compago.fastener.key", "紧固件", "键", "FastenerKey.cs"),
        new("compago.fastener.pin", "紧固件", "销", "FastenerPin.cs"),
        new("compago.fastener.ring", "紧固件", "挡圈", "FastenerRing.cs"),
        new("compago.fastener.ring", "紧固件", "开口挡圈", "OpenRetainingRing.cs") { FixedType = "e_ring" },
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
        new("compago.transmission.lead_screw_nut", "传动件", "梯形丝杆螺母", "TransmissionLeadScrewNut.cs"),
        new("compago.transmission.sprocket", "传动件", "链轮", "TransmissionSprocket.cs"),
        new("compago.transmission.chain", "传动件", "链条", "TransmissionChain.cs"),
        new("compago.transmission.pulley", "传动件", "带轮", "TransmissionPulley.cs"),
        new("compago.transmission.belt", "传动件", "传动带", "TransmissionBelt.cs"),
        new("compago.transmission.timing_pulley", "传动件", "同步轮", "TransmissionTimingPulley.cs"),
        new("compago.transmission.timing_belt", "传动件", "同步带", "TransmissionTimingBelt.cs"),
        new("compago.transmission.coupling", "传动件", "联轴器", "TransmissionCoupling.cs"),
        new("compago.transmission.gear", "传动件", "齿轮", "TransmissionGear.cs"),
        new("compago.bearing.generate", "传动件", "轴承", "StandardBearing.cs"),
        new("compago.support.twin_bearing", "传动件", "轴承座", "StandardBearingHousing.cs"),
        new("compago.transmission.shaft", "传动件", "轴", "TransmissionShaft.cs"),
    ];

    private static ModelPreset ToothedWasher(string type, string title, string nominal = "2.5") =>
        Washer(type, title, "ToothedLockWasher.cs", nominal);

    private static ModelPreset Washer(string type, string title, string source, string nominal) =>
        new("compago.fastener.washer", "紧固件", title, source) { FixedType = type, NominalSample = nominal };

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
        ["chain"] = "链号", ["teeth"] = "齿数", ["strands"] = "排数",
        ["links"] = "节数", ["path"] = "二维线条", ["closed"] = "闭环",
        ["thickness_mm"] = "带厚 (mm)", ["pulley_diameter_mm"] = "配套轮直径 (mm)",
        ["grooves"] = "槽数", ["flange"] = "挡边法兰", ["structure"] = "轮体结构", ["crowned"] = "轮冠凸度",
        ["hub_type"] = "轮毂型式", ["keyway"] = "平键键槽",
        ["include_bearing"] = "包含配套轴承", ["end_cover"] = "端盖形式",
        ["bore1_mm"] = "主动端孔径 (mm)", ["bore2_mm"] = "从动端孔径 (mm)", ["bore_type"] = "轴孔型式",
        ["module_mm"] = "模数 (mm)", ["helix_angle_deg"] = "螺旋角 (°)", ["mate_teeth"] = "配对齿数",
        ["outer_diameter_mm"] = "外径 (mm)", ["profile_shift"] = "变位系数 x",
        ["size"] = "规格", ["family"] = "型式", ["nominal_mm"] = "公称直径 (mm)",
        ["tooth_side"] = "齿位置", ["tooth_form"] = "齿形", ["bore_mm"] = "内径 (mm)",
        ["outside_mm"] = "外径 (mm)", ["closure"] = "端部", ["inner_mm"] = "内径 (mm)",
        ["outer_mm"] = "外径 (mm)", ["groove_length_mm"] = "槽长 (mm)",
        ["cross_section_mm"] = "线径 (mm)", ["step_path"] = "STEP 路径", ["hidden_lines"] = "隐藏线",
        ["segments"] = "轴段", ["start_chamfer_mm"] = "起始端倒角 (mm)", ["end_chamfer_mm"] = "末端倒角 (mm)",
        ["keyways"] = "键槽", ["shoulder_fillets"] = "轴肩圆角",
    };

    internal static ModelPreset Resolve(string id) =>
        All.FirstOrDefault(model => model.Id == id) ?? throw new ArgumentException("请选择可预览的指令。");

    internal static Field[] Fields(ModelPreset model, CommandDescriptor command, string root)
    {
        var example = command.Example is null ? null : CommandParser.Parse(command.Example).Named;
        return command.Parameters.Where(parameter => model.FixedType is null || parameter.Name == "nominal_mm").Select(parameter =>
        {
            var value = model.FixedType is not null ? model.NominalSample
                : SampleValue(command.Name, parameter.Name, root)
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
                mode, !parameter.Required && value.Length == 0 && parameter.Name != "path", parameter.Description);
        }).ToArray();
    }

    private static string? SampleValue(string command, string parameter, string root) => (command, parameter) switch
    {
        ("compago.fastener.ring", "type") => "shaft_a",
        ("compago.fastener.ring", "nominal_mm") => "40",
        ("compago.profile.aluminum", "section") => "eu_j4040ge",
        ("compago.profile.aluminum", "length_mm") => "300",
        ("compago.profile.machine_frame", "bay_length_mm") => "800",
        ("compago.profile.machine_frame", "bay_ratio") => "1.5",
        ("compago.render.views", "step_path") => Path.Combine(root, "b-Samples", "NutFamilies", "M10x1.25-nylon.step"),
        _ => null,
    };
}
