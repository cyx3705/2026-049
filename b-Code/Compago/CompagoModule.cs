using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

/// <summary>Compago 的宿主装载入口。</summary>
public sealed class CompagoModule : IModuleContextAware
{
    private const string TwinBearingCommand = CompagoIdentity.Domain + ".support.twin_bearing";
    private const string NutCommand = CompagoIdentity.Domain + ".fastener.nut";
    private const string ScrewCommand = CompagoIdentity.Domain + ".fastener.screw";
    private const string WasherCommand = CompagoIdentity.Domain + ".fastener.washer";
    private const string BearingCommand = CompagoIdentity.Domain + ".bearing.generate";
    private const string AluminumProfileCommand = CompagoIdentity.Domain + ".profile.aluminum";
    private const string ProfileBracketCommand = CompagoIdentity.Domain + ".profile.bracket";
    private const string ProfileTNutCommand = CompagoIdentity.Domain + ".profile.t_nut";
    private const string LevelingFootCommand = CompagoIdentity.Domain + ".profile.leveling_foot";
    private const string MachineFrameCommand = CompagoIdentity.Domain + ".profile.machine_frame";
    private const string RenderCommand = CompagoIdentity.Domain + ".render.views";

    public void Attach(IModuleContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var twinBearing = new CommandDescriptor
        {
            Name = TwinBearingCommand,
            CommandClass = "support",
            Summary = "生成双列轴承座并导出保留装配层级的 STEP",
            Example = TwinBearingCommand + " shaft_diameter_mm=25 spacing_mm=84",
            Parameters =
            [
                new() { Name = "shaft_diameter_mm", Type = ParamType.Double, Required = true,
                    Description = "阶梯轴轴颈直径，单位 mm，允许 18–26" },
                new() { Name = "spacing_mm", Type = ParamType.Double, Required = true,
                    Description = "两列轴承的中心距，单位 mm，允许 32–140" },
            ],
            Handler = input => ExportTwinBearingAsync(input, context.Environment),
        };
        var hexNut = new CommandDescriptor
        {
            Name = NutCommand,
            CommandClass = "fastener",
            Summary = "按螺纹规格和类型生成六角螺母 STEP",
            Example = NutCommand + " diameter_mm=10 pitch_mm=1.25 type=thin",
            Parameters =
            [
                Dimension("diameter_mm", "公制螺纹公称直径（mm），如 10；微型可选 0.6 或 0.8"),
                Dimension("pitch_mm", "螺距（mm），如 1.25；省略时选该直径的标准粗牙", required: false),
                new() { Name = "type", Required = true, AllowedValues = HexNutSpecs.Types(),
                    Description = "A/B/C 普通型、thin 无倒角薄型、micro 微型、high 2 型加高、flange 六角法兰面、nylon 尼龙锁紧" },
            ],
            Handler = input => ExportHexNutAsync(input, context.Environment),
        };
        var screw = new CommandDescriptor
        {
            Name = ScrewCommand,
            CommandClass = "fastener",
            Summary = "按标准直径、长度和头型生成螺钉或螺栓 STEP",
            Example = ScrewCommand + " size=M6 length=20 head=cap",
            Parameters =
            [
                new() { Name = "size", Required = true, AllowedValues = ScrewSpecs.Sizes(),
                    Description = "公制粗牙公称直径选项，例如 M6；可用直径随头型而定" },
                new() { Name = "length", Required = true, AllowedValues = ScrewSpecs.Lengths(),
                    Description = "公称长度选项，单位 mm；沉头量总长，其余从头底量至杆端；按头型和直径查表" },
                new() { Name = "head", Required = true, AllowedValues = ScrewSpecs.Heads(),
                    Description = "cap 内六角圆柱头、countersunk 内六角沉头、round 内六角平圆头、hex 全牙六角头、hex_bolt 半牙六角头、hex_flange 六角法兰头" },
            ],
            Handler = input => ExportScrewAsync(input, context.Environment),
        };
        var washer = new CommandDescriptor
        {
            Name = WasherCommand,
            CommandClass = "fastener",
            Summary = "按型式与离散规格生成平垫、自由状态弹垫或 GB Toolbox 平垫圈、锁紧垫圈与弹性垫圈 STEP",
            Example = WasherCommand + " family=toothed tooth_side=internal tooth_form=serrated nominal_mm=10",
            Parameters = WasherSpecs.SelectionParameters(),
            Handler = input => ExportWasherAsync(input, context.Environment),
        };
        var bearing = new CommandDescriptor
        {
            Name = BearingCommand,
            CommandClass = "bearing",
            Summary = "按离散安装尺寸和端部形式生成轴承 STEP 装配",
            Example = BearingCommand + " type=deep_groove_ball bore_mm=25 outside_mm=52 width_mm=15 closure=shield",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = BearingSpecs.Types(),
                    Description = "deep_groove_ball 单列深沟球、angular_contact_ball 单列角接触球、cylindrical_roller NU 型圆柱滚子、tapered_roller 单列圆锥滚子、thrust_ball 单向推力球、needle_roller 带内圈 NA、needle_roller_rna 无内圈 RNA、needle_roller_hk 冲压外圈 HK、needle_roller_k 无套圈 K、self_aligning_ball 调心球、spherical_roller 调心滚子、double_row_angular_contact_ball 双列角接触球、thrust_cylindrical_roller 推力圆柱滚子、thrust_needle_roller 推力滚针（含两片 AS 垫圈）、thrust_spherical_roller 推力调心滚子、double_row_deep_groove_ball 双列向心球、cylindrical_roller_nn NN 双列圆柱滚子、cylindrical_roller_nnu NNU 双列圆柱滚子、flanged_miniature_ball 凸缘微型球、instrument_precision_ball 仪表球、instrument_precision_roller 仪表滚子、magneto_e / magneto_en 可分离外圈球轴承" },
                Dimension("bore_mm", "公称内径（mm）；RNA、HK 和 K 型选滚针内切圆直径 Fw"),
                Dimension("outside_mm", "公称主体外径（mm）；K 型选滚针外切圆直径 Ew，凸缘外径由目录确定"),
                Dimension("width_mm", "装配轴向尺寸（mm），向心轴承为总宽，推力轴承为总高"),
                new() { Name = "closure", Required = true, AllowedValues = BearingSpecs.ClosureIds(),
                    Description = "open 开式；深沟球还可选 shield 双面金属防尘盖或 seal 双面橡胶密封圈" },
            ],
            Handler = input => ExportBearingAsync(input, context.Environment),
        };
        var key = KeyPinCommand("key", "键", "type=parallel_a width_mm=8 height_mm=7 length=40", context.Environment);
        var pin = KeyPinCommand("pin", "销", "type=cylindrical size=6 length=30", context.Environment);
        var ring = new CommandDescriptor
        {
            Name = CompagoIdentity.Domain + ".fastener.ring",
            CommandClass = "fastener",
            Summary = "按 GB Toolbox 型式与离散尺寸生成挡圈并回读 STEP",
            Example = "compago.fastener.ring type=e_ring size=4",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = RingSpecs.Types(),
                    Description = "孔轴弹性挡圈、钢丝挡圈、夹紧与开口挡圈、轴肩、轴端和锁紧挡圈" },
                new() { Name = "size", Required = true, AllowedValues = RingSpecs.Sizes(),
                    Description = "Toolbox 规格选项（mm）；螺钉及螺栓紧固轴端挡圈选外径" },
            ],
            Handler = input => ExportRingAsync(input, context.Environment),
        };
        var seal = new CommandDescriptor
        {
            Name = CompagoIdentity.Domain + ".seal.generate",
            CommandClass = "seal",
            Summary = "按型式和安装尺寸生成往复密封圈 STEP",
            Example = "compago.seal.generate type=FC inner_mm=40 outer_mm=48 groove_length_mm=5",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = SealSpecs.Types(),
                    Description = "FA、FB、FC 防尘圈；Y_piston 活塞和 Y_rod 活塞杆短沟槽 Y 圈；G 鼓形、S 山形" },
                Dimension("inner_mm", "安装规格中的内径 d（mm），如 40"),
                Dimension("outer_mm", "安装规格中的外径 D（mm），如 48"),
                Dimension("groove_length_mm", "沟槽轴向长度 L（mm），如 5"),
            ],
            Handler = input => ExportSealAsync(input, context.Environment),
        };
        var oRing = new CommandDescriptor
        {
            Name = CompagoIdentity.Domain + ".seal.o_ring",
            CommandClass = "seal",
            Summary = "按国标规格生成自由状态的 O 型圈 STEP",
            Example = "compago.seal.o_ring series=G inner_mm=25 cross_section_mm=2.65",
            Parameters =
            [
                new() { Name = "series", Required = true, AllowedValues = ORingSpecs.Series(),
                    Description = "GB/T 3452.1 尺寸系列，A 航空用，G 一般用途" },
                Dimension("inner_mm", "公称内径 d1（mm），如 25"),
                Dimension("cross_section_mm", "圆截面线径 d2（mm），如 2.65"),
            ],
            Handler = input => ExportORingAsync(input, context.Environment),
        };
        var aluminum = new CommandDescriptor
        {
            Name = AluminumProfileCommand,
            CommandClass = "profile",
            Summary = "按国标或欧标商品系列的 4040 截面和下料长度生成工业铝型材 STEP",
            Example = AluminumProfileCommand + " section=" + AluminumProfileSpecs.GbSection + " length_mm=300",
            Parameters =
            [
                new() { Name = "section", Required = true, AllowedValues = AluminumProfileSpecs.Sections(),
                    Description = "gb_4040 国标系列 TXCQ-4040；eu_j4040ge 欧标系列 TXCL-J4040GE" },
                new() { Name = "length_mm", Type = ParamType.Double, Required = true,
                    Description = "沿 +Z 的垂直下料长度，单位 mm，50–6000" },
            ],
            Handler = input => ExportAluminumProfileAsync(input, context.Environment),
        };
        var bracket = new CommandDescriptor
        {
            Name = ProfileBracketCommand,
            CommandClass = "profile",
            Summary = "按厂商目录型号生成 90° 外装压铸角码 STEP，可按槽系装配 T 型螺母和螺丝",
            Example = ProfileBracketCommand + " model=TPFE-408-4040 hardware=eu",
            Parameters =
            [
                new() { Name = "model", Required = true, AllowedValues = ProfileBracketSpecs.Models(),
                    Description = "完整厂商型号，型号固定了两腿安装尺寸、孔位及配套槽型" },
                new() { Name = "hardware", AllowedValues = ProfileTNutSpecs.Types(),
                    Description = "可选配套槽系，gb 国标、eu 欧标；每个安装孔配一颗螺丝和一个 T 型螺母。省略时生成单件角码" },
            ],
            Handler = input => ExportProfileBracketAsync(input, context.Environment),
        };
        var tNut = new CommandDescriptor
        {
            Name = ProfileTNutCommand,
            CommandClass = "profile",
            Summary = "按型材槽系和螺纹生成 T 型螺母 STEP",
            Example = ProfileTNutCommand + " type=eu series=40 slot_mm=8 thread_mm=6",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = ProfileTNutSpecs.Types(),
                    Description = "配套工业型材类别，gb 为国标系列，eu 为欧标系列" },
                new() { Name = "series", Type = ParamType.Int, Required = true,
                    Description = "型材系列编号，国标 30 或 40，欧标 20、30、40 或 45" },
                new() { Name = "slot_mm", Type = ParamType.Int,
                    Description = "目录公称槽宽，填写 6、8 或 10；欧标 40 系列必填" },
                new() { Name = "thread_mm", Type = ParamType.Int, Required = true,
                    Description = "公制粗牙公称直径（mm），如 6 表示 M6；随槽系查表" },
            ],
            Handler = input => ExportProfileTNutAsync(input, context.Environment),
        };
        var levelingFoot = new CommandDescriptor
        {
            Name = LevelingFootCommand,
            CommandClass = "profile",
            Summary = "按底盘和螺纹尺寸生成圆盘万向可调地脚 STEP 装配",
            Example = LevelingFootCommand + " base_diameter_mm=60 thread_mm=12 thread_length_mm=68",
            Parameters =
            [
                new() { Name = "base_diameter_mm", Type = ParamType.Int, Required = true,
                    Description = "圆底盘公称直径（mm），可选 40、50、60" },
                new() { Name = "thread_mm", Type = ParamType.Int, Required = true,
                    Description = "公制粗牙公称直径（mm），可选 8、10、12、16" },
                new() { Name = "thread_length_mm", Type = ParamType.Int, Required = true,
                    Description = "螺纹段长度（mm）。M8 可选 43、68，M10 和 M12 可选 43、68、98，M16 可选 68、108、148、168" },
            ],
            Handler = input => ExportLevelingFootAsync(input, context.Environment),
        };
        var machineFrame = new CommandDescriptor
        {
            Name = MachineFrameCommand,
            CommandClass = "profile",
            Summary = "按外包长宽高和分格规则生成带桌板、角码和调平脚的双层机台",
            Example = MachineFrameCommand + " length_mm=2100 width_mm=850 height_mm=900 mode=fixed_bay",
            Parameters =
            [
                Dimension("length_mm", "外包长度沿 X，400–6000 mm"),
                Dimension("width_mm", "外包宽度沿 Y，300–2400 mm"),
                Dimension("height_mm", "接地面至桌板上表面的成品总高，450–1800 mm，包含 12 mm 桌板"),
                new() { Name = "mode", AllowedValues = ProfileMachineFrameSpecs.Modes(),
                    Default = ProfileMachineFrameSpecs.FixedBay,
                    Description = "fixed_bay 定格长、proportional 定比例。每条格线在宽度两侧各设一脚，最多 16 格" },
                Dimension("bay_length_mm", "定格长模式的纵向柱中心距，300–1500 mm，默认 800", required: false),
                Dimension("bay_ratio", "定比例模式的目标纵向格长除以横向柱中心距，0.75–3，默认 1.5。实际纵向等分", required: false),
                new() { Name = "tabletop_screw_head", AllowedValues = ProfileMachineFrameSpecs.TabletopScrewHeads(),
                    Default = ProfileMachineFrameSpecs.Countersunk,
                    Description = "桌板螺钉头型，countersunk 为锥形沉头，cap 为圆柱头配平底沉孔。头顶均低于桌面 1 mm" },
            ],
            Handler = input => ExportMachineFrameAsync(input, context.Environment),
        };
        var render = new CommandDescriptor
        {
            Name = RenderCommand,
            CommandClass = "render",
            Summary = "把 STEP 零件或装配体渲染为带毫米刻度和尺寸的四视图 PNG",
            Example = RenderCommand + " step_path=\"C:/models/part.step\"",
            Parameters =
            [
                new() { Name = "step_path", Required = true, Description = "已有 .step 或 .stp 文件的绝对路径" },
                new() { Name = "hidden_lines", Type = ParamType.Bool, Default = "true",
                    Description = "在三视图显示灰色虚线表示遮挡边，默认 true" },
            ],
            Handler = input => RenderViewsAsync(input, context.Environment),
        };
        context.RegisterCommands(registrar =>
        {
            registrar.Register(twinBearing);
            registrar.Register(hexNut);
            registrar.Register(screw);
            registrar.Register(washer);
            registrar.Register(bearing);
            registrar.Register(key);
            registrar.Register(pin);
            registrar.Register(aluminum);
            registrar.Register(bracket);
            registrar.Register(tNut);
            registrar.Register(levelingFoot);
            registrar.Register(machineFrame);
            registrar.Register(render);
            registrar.Register(seal);
            registrar.Register(oRing);
            registrar.Register(ring);
            CompagoPage.Register(registrar,
                [new("双列轴承座", "轴承座", twinBearing, "STEP AP242"), new("螺母", "紧固件", hexNut, "STEP AP242"),
                    new("螺钉", "紧固件", screw, "STEP AP242"), new("垫圈", "紧固件", washer, "STEP AP242"),
                    new("轴承", "轴承", bearing, "STEP AP242"), new("键", "紧固件", key, "STEP AP242"),
                    new("销", "紧固件", pin, "STEP AP242"), new("铝型材", "型材", aluminum, "STEP AP242"),
                    new("角码", "型材", bracket, "STEP AP242"),
                    new("T 型螺母", "型材", tNut, "STEP AP242"),
                    new("地脚", "型材", levelingFoot, "STEP AP242"),
                    new("机台", "型材", machineFrame, "STEP AP242"),
                    new("三视图和等轴测", "渲染", render, "PNG 合图及四张单图"),
                    new("往复运动密封圈", "密封件", seal, "STEP AP242"),
                    new("O 型圈", "密封件", oRing, "STEP AP242"),
                    new("挡圈", "紧固件", ring, "STEP AP242")]);
        });
    }

    private static readonly ParameterSpec[] KeyDimensions =
    [
        Dimension("width_mm", "普通键或半月形键的公称宽度 b；花键为单齿宽度（mm）", required: false),
        Dimension("height_mm", "普通键的公称高度；半月形键为弓高（mm）", required: false),
        Dimension("arc_diameter_mm", "半月形键的底弧直径（mm），仅 woodruff 使用", required: false),
        Dimension("shaft_diameter_mm", "切向键的配套轴公称直径（mm）", required: false),
        new() { Name = "teeth", Type = ParamType.Int, Description = "矩形花键的齿数，例如 6" },
        Dimension("minor_diameter_mm", "矩形花键的公称小径（mm）", required: false),
        Dimension("major_diameter_mm", "矩形花键的公称大径（mm）", required: false),
    ];

    private static CommandDescriptor KeyPinCommand(string kind, string title, string example, IModuleEnvironment environment)
    {
        var name = CompagoIdentity.Domain + ".fastener." + kind;
        var families = KeyPinSpecs.Families.Where(f => f.Kind == kind).ToArray();
        var isKey = kind == "key";
        ParameterSpec[] dimensions = isKey ? KeyDimensions
            : [new() { Name = "size", Required = true, AllowedValues = families.SelectMany(f => f.Rows.Keys).Distinct().ToArray(),
                Description = "型式对应的公称直径（mm）；开口销选配用孔径" }];
        return new CommandDescriptor
        {
            Name = name, CommandClass = "fastener", Summary = $"按 GB Toolbox 型式与规格生成{title}并回读 STEP",
            Example = $"{name} {example}",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = families.SelectMany(f => f.Types).ToArray(),
                    Description = $"{title}的结构型式，后缀 a/b/c/d 对应标准型式" },
                .. dimensions,
                new() { Name = "length", Required = !isKey,
                    AllowedValues = families.SelectMany(f => f.Rows.Values).SelectMany(r => r.Lengths).Distinct().ToArray(),
                    Description = isKey ? "标准公称长度（mm），半月形键和切向键省略" : "标准公称长度（mm），随型式和直径查表" },
            ],
            Handler = input =>
            {
                KeyPinSpecs.Spec spec;
                try
                {
                    var type = input.RequireString("type");
                    var size = isKey ? ReadKeySize(input, type) : input.RequireString("size");
                    spec = KeyPinSpecs.Resolve(kind, type, size, input.GetString("length"));
                }
                catch (ArgumentException error)
                {
                    return Task.FromResult(CommandResult.Fail(error.Message));
                }
                return ExportAsync(input, environment, spec.Name,
                    ["--build-key-pin-report", kind, spec.Type, spec.Size, spec.LengthOption ?? "-"],
                    $"正在生成{title}并回读 STEP。", (destination, specification) =>
                        CommandResult.Ok($"已回读验证 {spec.Name}\n{destination}", new { step_path = destination, specification }));
            }
        };
    }

    private static ParameterSpec Dimension(string name, string description, bool required = true) =>
        new() { Name = name, Type = ParamType.Double, Description = description, Required = required };

    private static double ReadPositiveDimension(CommandContext input, string name)
    {
        if (!input.Has(name))
            throw new ArgumentException($"缺少尺寸 {name}。");
        var dimension = input.GetDouble(name);
        if (!double.IsFinite(dimension) || dimension <= 0)
            throw new ArgumentException($"{name} 必须是有限正数。");
        return dimension;
    }

    private static string ReadDimensions(CommandContext input, params string[] names)
    {
        var missing = names.Where(name => !input.Has(name)).ToArray();
        if (missing.Length > 0)
            throw new ArgumentException($"缺少尺寸 {string.Join("、", missing)}。");
        return string.Join("x", names.Select(name => ReadPositiveDimension(input, name).ToString("R", CultureInfo.InvariantCulture)));
    }

    private static string ReadKeySize(CommandContext input, string type)
    {
        var dimensions = KeyDimensions.Select(p => p.Name);
        string[] used = type switch
        {
            "woodruff" => ["width_mm", "height_mm", "arc_diameter_mm"],
            "tangential" or "tangential_reinforced" => ["shaft_diameter_mm"],
            "spline" => ["teeth", "minor_diameter_mm", "major_diameter_mm", "width_mm"],
            _ => ["width_mm", "height_mm"],
        };
        var unexpected = dimensions.Except(used).Where(input.Has).ToArray();
        if (unexpected.Length > 0)
            throw new ArgumentException($"{type} 不适用尺寸 {string.Join("、", unexpected)}。");
        return ReadDimensions(input, used);
    }

    private static Task<CommandResult> ExportRingAsync(CommandContext input, IModuleEnvironment environment)
    {
        RingSpecs.Spec row;
        try { row = RingSpecs.Resolve(input.RequireString("type"), input.RequireString("size")); }
        catch (ArgumentException error) { return Task.FromResult(CommandResult.Fail(error.Message)); }
        return ExportAsync(input, environment, row.Name, ["--build-ring-report", row.Family.Type, row.Row.Size],
            "正在生成挡圈并回读 STEP。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {row.Name}\n{destination}", new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportSealAsync(CommandContext input, IModuleEnvironment environment)
    {
        SealSpecs.Row row;
        try
        {
            var type = input.RequireString("type");
            var size = type.ToUpperInvariant() is "G" or "S" or "Y_PISTON"
                ? ReadDimensions(input, "outer_mm", "inner_mm", "groove_length_mm")
                : ReadDimensions(input, "inner_mm", "outer_mm", "groove_length_mm");
            row = SealSpecs.Resolve(type, size);
        }
        catch (ArgumentException error) { return Task.FromResult(CommandResult.Fail(error.Message)); }
        return ExportAsync(input, environment, row.Name, ["--build-seal-report", row.Type, row.Size],
            "正在生成密封圈并回读截面。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {row.Name}\n{destination}", new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportORingAsync(CommandContext input, IModuleEnvironment environment)
    {
        ORingSpecs.Row row;
        try
        {
            var size = ReadDimensions(input, "inner_mm", "cross_section_mm");
            row = ORingSpecs.Resolve(input.RequireString("series"), size);
        }
        catch (ArgumentException error) { return Task.FromResult(CommandResult.Fail(error.Message)); }
        return ExportAsync(input, environment, row.Name, ["--build-o-ring-report", row.Series, row.Size],
            "正在生成 O 型圈并回读尺寸。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 O 型圈 {row.Series} {row.Size}\n{destination}", new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportAluminumProfileAsync(CommandContext input, IModuleEnvironment environment)
    {
        var length = input.GetDouble("length_mm");
        AluminumProfileSpecs.Section section;
        try
        {
            section = AluminumProfileSpecs.Resolve(input.RequireString("section"), length);
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        var lengthToken = AluminumProfileSpecs.LengthToken(length);
        return ExportAsync(input, environment, $"aluminum-{section.Id}-{lengthToken}",
            ["--build-aluminum-profile-report", section.Id, lengthToken],
            "正在生成铝型材并回读 STEP 截面。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {section.Model} 铝型材 {lengthToken} mm\n{destination}",
                    new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportProfileBracketAsync(CommandContext input, IModuleEnvironment environment)
    {
        var model = ProfileBracketSpecs.Resolve(input.RequireString("model"));
        ProfileBracketSpecs.Mount? mount = null;
        if (input.Has("hardware"))
        {
            try
            {
                mount = ProfileBracketSpecs.ResolveHardware(model, input.RequireString("hardware"));
            }
            catch (ArgumentException error)
            {
                return Task.FromResult(CommandResult.Fail(error.Message));
            }
        }

        var type = mount?.Fasteners.Type;
        var part = type is null ? "角码" : $"角码及 {type} 紧固件装配";
        var stem = type is null ? $"bracket-{model.Id}" : $"bracket-{model.Id}-{type}";
        string[] args = type is null ? ["--build-bracket-report", model.Id] : ["--build-bracket-kit-report", model.Id, type];
        return ExportAsync(input, environment, stem, args, $"正在生成{part}并回读 STEP。", (destination, specification) =>
            CommandResult.Ok($"已回读验证 {model.Id} {part}\n{destination}", new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportProfileTNutAsync(CommandContext input, IModuleEnvironment environment)
    {
        ProfileTNutSpecs.Model model;
        try
        {
            model = ProfileTNutSpecs.Resolve(input.RequireString("type"), input.GetDouble("series"),
                input.Has("slot_mm") ? input.GetDouble("slot_mm") : null, input.GetDouble("thread_mm"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }
        return ExportAsync(input, environment, model.Id,
            ["--build-profile-t-nut-report", model.Family.Type, model.Family.Series.ToString(CultureInfo.InvariantCulture),
                model.Family.Slot.ToString(CultureInfo.InvariantCulture), model.Thread.ToString(CultureInfo.InvariantCulture)],
            "正在生成型材 T 型螺母并回读 STEP。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {model.SupplierModel ?? model.Id}\n{destination}", new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportLevelingFootAsync(CommandContext input, IModuleEnvironment environment)
    {
        LevelingFootSpecs.Spec spec;
        try
        {
            spec = LevelingFootSpecs.Resolve(input.GetDouble("base_diameter_mm"), input.GetDouble("thread_mm"),
                input.GetDouble("thread_length_mm"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return ExportAsync(input, environment, spec.Id,
            ["--build-leveling-foot-report", spec.Foot.Diameter.ToString(CultureInfo.InvariantCulture),
                spec.Thread.ToString(CultureInfo.InvariantCulture), spec.Length.ToString(CultureInfo.InvariantCulture)],
            "正在生成圆盘万向地脚并回读 STEP 装配。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 Φ{spec.Foot.Diameter} / M{spec.Thread}×{spec.Length} 地脚\n{destination}",
                    new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportMachineFrameAsync(CommandContext input, IModuleEnvironment environment)
    {
        ProfileMachineFrameSpecs.Layout layout;
        var mode = input.RequireString("mode");
        double? bayLength = input.Has("bay_length_mm") ? input.GetDouble("bay_length_mm") : null;
        double? bayRatio = input.Has("bay_ratio") ? input.GetDouble("bay_ratio") : null;
        try
        {
            layout = ProfileMachineFrameSpecs.Resolve(input.GetDouble("length_mm"), input.GetDouble("width_mm"),
                input.GetDouble("height_mm"), mode, bayLength, bayRatio, input.RequireString("tabletop_screw_head"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return ExportAsync(input, environment, "machine-frame",
            ["--build-machine-frame-report", Token(layout.Length), Token(layout.Width), Token(layout.Height),
                layout.Mode, Token(bayLength), Token(bayRatio), layout.TabletopScrewHead],
            "正在按分格规则生成机台框架并回读 STEP。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {layout.FootCount} 脚机台框架\n{destination}",
                    new { step_path = destination, specification }));

        static string Token(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
    }

    private static async Task<CommandResult> ExportTwinBearingAsync(CommandContext input, IModuleEnvironment environment)
    {
        var diameter = input.GetDouble("shaft_diameter_mm");
        var spacing = input.GetDouble("spacing_mm");
        if (!(diameter is >= 18 and <= 26 && spacing is >= 32 and <= 140))
            return CommandResult.Fail("轴径须为 18–26 mm，两列轴承中心距须为 32–140 mm。");

        return await ExportAsync(input, environment, FormattableString.Invariant($"twin-bearing-d{diameter}-s{spacing}"),
            ["--build-report", diameter.ToString("R", CultureInfo.InvariantCulture),
                spacing.ToString("R", CultureInfo.InvariantCulture)],
            "正在生成轴承座，并回读 STEP 校验装配层级与位姿。",
            (destination, measurements) =>
            {
                var assemblies = measurements.GetProperty("assembly_count").GetInt32();
                var parts = measurements.GetProperty("part_count").GetInt32();
                return CommandResult.Ok($"已回读验证 STEP AP242（{assemblies} 个装配节点、{parts} 个实体实例）\n{destination}",
                    new { step_path = destination, shaft_diameter_mm = diameter, spacing_mm = spacing, measurements });
            });
    }

    private static Task<CommandResult> ExportHexNutAsync(CommandContext input, IModuleEnvironment environment)
    {
        HexNutSpecs.Spec spec;
        string size;
        try
        {
            size = HexNutSpecs.ThreadSize(ReadPositiveDimension(input, "diameter_mm"),
                input.Has("pitch_mm") ? ReadPositiveDimension(input, "pitch_mm") : null);
            spec = HexNutSpecs.Resolve(size, input.RequireString("type"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return ExportAsync(input, environment, $"nut-{spec.Thread}-{spec.Type}",
            ["--build-nut-report", size, spec.Type],
            "正在生成六角螺母，并回读 STEP 校验实体和尺寸。",
            (destination, specification) => CommandResult.Ok(
                FormattableString.Invariant($"已回读验证 {spec.Thread} 螺母，厚 {spec.Thickness:G29} mm、对边 {spec.AcrossFlats} mm\n{destination}"),
                new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportScrewAsync(CommandContext input, IModuleEnvironment environment)
    {
        ScrewSpecs.Spec spec;
        try
        {
            spec = ScrewSpecs.Resolve(input.RequireString("size"), input.RequireString("length"), input.RequireString("head"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        var row = spec.Dimensions;
        return ExportAsync(input, environment, $"screw-{row.Head.Id}-{spec.Designation}",
            ["--build-screw-report", row.Size, spec.Length.ToString("G29", CultureInfo.InvariantCulture), row.Head.Id],
            "正在生成螺钉或螺栓，并回读 STEP 校验实体和尺寸。",
            (destination, specification) => CommandResult.Ok(
                $"已回读验证 {spec.Designation} {row.Head.Title}\n{destination}",
                new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportWasherAsync(CommandContext input, IModuleEnvironment environment)
    {
        WasherSpecs.Spec spec;
        try
        {
            var selection = WasherSpecs.SelectWasher(input);
            if (selection.Choices != null) return Task.FromResult(selection.Choices);
            spec = selection.Selected!;
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return ExportAsync(input, environment, $"washer-{spec.Family.Id}-{spec.Size}",
            ["--build-washer-report", spec.Size, spec.Family.Id],
            "正在生成垫圈，并回读 STEP 校验实体和尺寸。",
            (destination, specification) => CommandResult.Ok(
                $"已回读验证 {spec.Size} {spec.Family.Title}\n{destination}",
                new { step_path = destination, specification, selection = WasherSpecs.AttributesOf(spec, input) }));
    }

    private static Task<CommandResult> ExportBearingAsync(CommandContext input, IModuleEnvironment environment)
    {
        BearingSpecs.Spec spec;
        try
        {
            var size = ReadDimensions(input, "bore_mm", "outside_mm", "width_mm");
            spec = BearingSpecs.Resolve(input.RequireString("type"), size, input.RequireString("closure"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return ExportAsync(input, environment, $"bearing-{spec.FileToken}",
            ["--build-bearing-family-report", spec.Type, spec.Dimensions.Size, spec.Closure.Id],
            "正在生成轴承，并回读 STEP 校验安装尺寸和装配层级。",
            (destination, specification) => CommandResult.Ok(
                $"已回读验证 {spec.Designation} {spec.Family.Title}\n{destination}",
                new { step_path = destination, specification }));
    }

    private static async Task<CommandResult> RenderViewsAsync(CommandContext input, IModuleEnvironment environment)
    {
        var engineDirectory = Path.Combine(environment.PackageDirectory, "engine");
        var hidden = input.GetBool("hidden_lines", true);
        var root = Path.Combine(environment.DataDirectory, "renderings");
        var id = Guid.NewGuid().ToString("N");
        var staging = Path.Combine(root, "." + id);
        var destination = Path.Combine(root, id);
        try
        {
            var path = RenderViews.ResolveStep(input.RequireString("step_path"));
            if (!EngineWorker.Available(engineDirectory))
                return CommandResult.Fail("Compago 候选包缺少 OCCT 渲染运行时。");
            input.Progress?.Report("正在生成主视、俯视、右视和等轴测图。");
            var (exitCode, error) = await EngineWorker.RunAsync(engineDirectory,
                [RenderViews.Command, path, staging, hidden.ToString()], input.Cancellation);
            if (exitCode != 0)
                return CommandResult.Fail($"Compago 渲染失败（退出码 {exitCode}）：{error}");
            var report = await RenderViews.ReadReportAsync(staging, input.Cancellation);
            input.Cancellation.ThrowIfCancellationRequested();
            Directory.Move(staging, destination);
            return CommandResult.Ok($"已渲染四个视图\n{Path.Combine(destination, RenderViews.Sheet)}",
                RenderViews.Result(destination, hidden, report));
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException or Win32Exception or JsonException)
        {
            return CommandResult.Fail($"Compago 渲染失败：{error.Message}");
        }
        finally
        {
            RenderViews.DeleteStaged(staging);
        }
    }

    private static async Task<CommandResult> ExportAsync(CommandContext input, IModuleEnvironment environment,
        string stem, string[] arguments, string progress,
        Func<string, JsonElement, CommandResult> resultFactory)
    {
        var engineDirectory = Path.Combine(environment.PackageDirectory, "engine");
        if (!EngineWorker.Available(engineDirectory))
            return CommandResult.Fail("Compago 候选包缺少 OCCT 生成器运行时。");

        var exportDirectory = Path.Combine(environment.DataDirectory, "exports");
        var id = Guid.NewGuid().ToString("N");
        var destination = Path.Combine(exportDirectory, stem + "-" + id + ".step");
        var stagedStep = Path.Combine(exportDirectory, "." + id + ".step");
        var stagedReport = Path.Combine(exportDirectory, "." + id + ".json");
        try
        {
            Directory.CreateDirectory(exportDirectory);
            input.Cancellation.ThrowIfCancellationRequested();
            input.Progress?.Report(progress);
            var (exitCode, error) = await EngineWorker.RunAsync(engineDirectory,
                arguments.Append(stagedStep).Append(stagedReport), input.Cancellation);
            if (exitCode != 0)
                return CommandResult.Fail($"Compago 生成或回读失败（退出码 {exitCode}）：{error}");

            using var report = JsonDocument.Parse(await File.ReadAllTextAsync(stagedReport, input.Cancellation));
            var reply = resultFactory(destination, report.RootElement.Clone());
            input.Cancellation.ThrowIfCancellationRequested();
            File.Move(stagedStep, destination);
            return reply;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or JsonException)
        {
            return CommandResult.Fail($"Compago 导出失败：{error.Message}");
        }
        finally
        {
            DeleteStagedFile(stagedReport);
            DeleteStagedFile(stagedStep);
        }
    }

    private static void DeleteStagedFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
