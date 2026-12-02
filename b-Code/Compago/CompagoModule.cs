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
            Example = NutCommand + " size=M10x1.25 type=thin",
            Parameters =
            [
                new() { Name = "size", Required = true, AllowedValues = HexNutSpecs.Sizes(),
                    Description = "螺纹规格选项，M10 为粗牙、M10x1.25 为细牙；微型可选 M0.6 或 M0.8" },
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
            Summary = "按型式与离散规格生成平垫、自由状态弹垫或 GB Toolbox 弹性垫圈 STEP",
            Example = WasherCommand + " size=M8 type=large",
            Parameters =
            [
                new() { Name = "size", Required = true, AllowedValues = WasherSpecs.Sizes(),
                    Description = "配套螺栓的公称规格选项，例如 M8；孔径、外径和厚度由类型与规格确定" },
                new() { Name = "type", Required = true, AllowedValues = WasherSpecs.Types(),
                    Description = "flat 平垫、large 大平垫、spring 自由状态弹垫；Toolbox 标准型 spring_standard_1987、轻型 spring_light、重型 spring_heavy、鞍形 saddle_spring / saddle_elastic、波形 wave_spring / wave_elastic" },
            ],
            Handler = input => ExportWasherAsync(input, context.Environment),
        };
        var bearing = new CommandDescriptor
        {
            Name = BearingCommand,
            CommandClass = "bearing",
            Summary = "按离散安装尺寸和端部形式生成轴承 STEP 装配",
            Example = BearingCommand + " type=deep_groove_ball size=25x52x15 closure=shield",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = BearingSpecs.Types(),
                    Description = "deep_groove_ball 单列深沟球、angular_contact_ball 单列角接触球、cylindrical_roller NU 型圆柱滚子、tapered_roller 单列圆锥滚子、thrust_ball 单向推力球、needle_roller 带内圈 NA、needle_roller_rna 无内圈 RNA、needle_roller_hk 冲压外圈 HK、needle_roller_k 无套圈 K、self_aligning_ball 调心球、spherical_roller 调心滚子、double_row_angular_contact_ball 双列角接触球、thrust_cylindrical_roller 推力圆柱滚子、thrust_needle_roller 推力滚针（含两片 AS 垫圈）、thrust_spherical_roller 推力调心滚子、double_row_deep_groove_ball 双列向心球、cylindrical_roller_nn NN 双列圆柱滚子、cylindrical_roller_nnu NNU 双列圆柱滚子、flanged_miniature_ball 凸缘微型球、instrument_precision_ball 仪表球、instrument_precision_roller 仪表滚子、magneto_e / magneto_en 可分离外圈球轴承" },
                new() { Name = "size", Required = true, AllowedValues = BearingSpecs.Sizes(),
                    Description = "目录尺寸，单位 mm。通常为孔径×主体外径×总宽或总高。RNA/HK 用滚针内切圆 Fw×外圈外径 D×宽；K 用滚针内切圆 Fw×外切圆 Ew×宽。凸缘外径按型号确定" },
                new() { Name = "closure", Required = true, AllowedValues = BearingSpecs.ClosureIds(),
                    Description = "open 开式；深沟球还可选 shield 双面金属防尘盖或 seal 双面橡胶密封圈" },
            ],
            Handler = input => ExportBearingAsync(input, context.Environment),
        };
        var key = KeyPinCommand("key", "键", "parallel_a", "8x7", "40", context.Environment);
        var pin = KeyPinCommand("pin", "销", "cylindrical", "6", "30", context.Environment);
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
            Summary = "按 GB/T 10708 型式和安装规格生成往复运动密封圈并回读 STEP",
            Example = "compago.seal.generate type=FC size=40x48x5",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = SealSpecs.Types(),
                    Description = "FA、FB、FC 防尘圈；Y_piston 活塞和 Y_rod 活塞杆短沟槽 Y 圈；G 鼓形、S 山形" },
                new() { Name = "size", Required = true, AllowedValues = SealSpecs.Sizes(),
                    Description = "防尘圈及杆用圈按 d×D×L，活塞用及双向圈按 D×d×L。单位 mm，以 x 分隔" },
            ],
            Handler = input => ExportSealAsync(input, context.Environment),
        };
        var oRing = new CommandDescriptor
        {
            Name = CompagoIdentity.Domain + ".seal.o_ring",
            CommandClass = "seal",
            Summary = "按国标规格生成自由状态的 O 型圈 STEP",
            Example = "compago.seal.o_ring series=G size=25x2.65",
            Parameters =
            [
                new() { Name = "series", Required = true, AllowedValues = ORingSpecs.Series(),
                    Description = "GB/T 3452.1 尺寸系列，A 航空用，G 一般用途" },
                new() { Name = "size", Required = true, AllowedValues = ORingSpecs.Sizes(),
                    Description = "公称内径 d1×圆截面线径 d2，单位 mm，以 x 分隔，例如 25x2.65；选项随系列校验" },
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
            Summary = "按厂商目录型号生成 90° 外装压铸角码 STEP",
            Example = ProfileBracketCommand + " model=TPFE-408-4040",
            Parameters =
            [
                new() { Name = "model", Required = true, AllowedValues = ProfileBracketSpecs.Models(),
                    Description = "完整厂商型号，型号固定了两腿安装尺寸、孔位及配套槽型" },
            ],
            Handler = input => ExportProfileBracketAsync(input, context.Environment),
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
                    new("三视图和等轴测", "渲染", render, "PNG 合图及四张单图"),
                    new("往复运动密封圈", "密封件", seal, "STEP AP242"),
                    new("O 型圈", "密封件", oRing, "STEP AP242"),
                    new("挡圈", "紧固件", ring, "STEP AP242")]);
        });
    }

    private static CommandDescriptor KeyPinCommand(string kind, string title, string exampleType, string size,
        string length, IModuleEnvironment environment)
    {
        var name = CompagoIdentity.Domain + ".fastener." + kind;
        var families = KeyPinSpecs.Families.Where(f => f.Kind == kind).ToArray();
        return new CommandDescriptor
        {
            Name = name, CommandClass = "fastener", Summary = $"按 GB Toolbox 型式与规格生成{title}并回读 STEP",
            Example = $"{name} type={exampleType} size={size} length={length}",
            Parameters =
            [
                new() { Name = "type", Required = true, AllowedValues = families.SelectMany(f => f.Types).ToArray(),
                    Description = $"{title}的结构型式，后缀 a/b/c/d 对应标准型式" },
                new() { Name = "size", Required = true, AllowedValues = families.SelectMany(f => f.Rows.Keys).Distinct().ToArray(),
                    Description = "型式对应的公称规格，花键按齿数×小径×大径×齿宽，切向键按轴径" },
                new() { Name = "length", Required = kind == "pin",
                    AllowedValues = families.SelectMany(f => f.Rows.Values).SelectMany(r => r.Lengths).Distinct().ToArray(),
                    Description = "标准公称长度选项（mm），半圆键与切向键省略" },
            ],
            Handler = input =>
            {
                KeyPinSpecs.Spec spec;
                try
                {
                    spec = KeyPinSpecs.Resolve(kind, input.RequireString("type"), input.RequireString("size"), input.GetString("length"));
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
        try { row = SealSpecs.Resolve(input.RequireString("type"), input.RequireString("size")); }
        catch (ArgumentException error) { return Task.FromResult(CommandResult.Fail(error.Message)); }
        return ExportAsync(input, environment, row.Name, ["--build-seal-report", row.Type, row.Size],
            "正在生成密封圈并回读截面。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {row.Name}\n{destination}", new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportORingAsync(CommandContext input, IModuleEnvironment environment)
    {
        ORingSpecs.Row row;
        try { row = ORingSpecs.Resolve(input.RequireString("series"), input.RequireString("size")); }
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
        return ExportAsync(input, environment, $"bracket-{model.Id}", ["--build-bracket-report", model.Id],
            "正在生成角码并回读 STEP 安装面与孔位。", (destination, specification) =>
                CommandResult.Ok($"已回读验证 {model.Id} 角码\n{destination}", new { step_path = destination, specification }));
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
        try
        {
            spec = HexNutSpecs.Resolve(input.RequireString("size"), input.RequireString("type"));
        }
        catch (ArgumentException error)
        {
            return Task.FromResult(CommandResult.Fail(error.Message));
        }

        return ExportAsync(input, environment, $"nut-{spec.Thread}-{spec.Type}",
            ["--build-nut-report", input.RequireString("size"), spec.Type],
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
            spec = WasherSpecs.Resolve(input.RequireString("size"), input.RequireString("type"));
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
                new { step_path = destination, specification }));
    }

    private static Task<CommandResult> ExportBearingAsync(CommandContext input, IModuleEnvironment environment)
    {
        BearingSpecs.Spec spec;
        try
        {
            spec = BearingSpecs.Resolve(input.RequireString("type"), input.RequireString("size"), input.RequireString("closure"));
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
