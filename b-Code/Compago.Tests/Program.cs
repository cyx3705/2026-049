using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Compago;

Console.OutputEncoding = Encoding.UTF8;
if (args is ["--render-candidate", var renderCandidate, var renderModel])
{
    await RenderProbe.RunAsync(renderCandidate, renderModel, Probe);
    Console.WriteLine("PASS Compago Vulcan and MCP rendering");
    return;
}

TestVersionsAgree();
Console.WriteLine("PASS Compago identity and version");
await TestHostLoadsPackage();
Console.WriteLine("PASS Compago probe with generation command and read-only page");

static void TestVersionsAgree()
{
    var manifest = ReadManifest(Path.Combine(AppContext.BaseDirectory, "module.manifest.json"));
    Equal(CompagoIdentity.Name, manifest.GetProperty("name").GetString()!);
    Equal(CompagoIdentity.Name + ".dll", manifest.GetProperty("artifact").GetString()!);
    Equal(new ModuleInfo().Version, manifest.GetProperty("version").GetString()!);
    Equal(CompagoIdentity.Name, new ModuleInfo().ModuleName);
    Equal(CompagoIdentity.Description, manifest.GetProperty("description").GetString()!);
}

static async Task TestHostLoadsPackage()
{
    var root = Path.Combine(Path.GetTempPath(), CompagoIdentity.Name + ".Tests", Guid.NewGuid().ToString("N"));
    var package = Path.Combine(root, CompagoIdentity.Name);
    Directory.CreateDirectory(package);
    try
    {
        var manifest = ReadManifest(Path.Combine(AppContext.BaseDirectory, "module.manifest.json"));
        foreach (var file in new[]
                 {
                     "module.manifest.json",
                     manifest.GetProperty("artifact").GetString()!,
                     manifest.GetProperty("docs").GetString()!,
                 })
        {
            var from = Path.Combine(AppContext.BaseDirectory, file);
            True(File.Exists(from), $"构建产物缺少 {file}");
            File.Copy(from, Path.Combine(package, file));
        }

        // 宿主 7.0 起只接受 nupkg；只在临时目录构造测试候选，不安装或修改运行区。
        var archive = Path.Combine(root, CompagoIdentity.Name + ".nupkg");
        WriteNugetPackage(package, archive, manifest.GetProperty("version").GetString()!);

        var reply = await Probe(archive);
        True(reply.GetProperty("data").ValueKind == JsonValueKind.Object, "宿主探针未返回装载数据：" + reply.GetRawText());
        var module = reply.GetProperty("data").GetProperty("module");
        True(module.GetProperty("attached").GetBoolean(),
            "宿主没有接上模块：" + string.Join("；", module.GetProperty("attachFailures").EnumerateArray().Select(item => item.GetString()))
            + "；诊断：" + string.Join("；", reply.GetProperty("diagnostics").EnumerateArray().Select(item => item.GetString())));
        Equal(CompagoIdentity.Name, module.GetProperty("name").GetString());
        Equal(16, module.GetProperty("commandCount").GetInt32());

        var page = (await ReadPageProtocol(archive, "compago.ui.describe")).GetProperty("pages")[0];
        Equal(CompagoIdentity.Domain, page.GetProperty("id").GetString());
        Equal(CompagoIdentity.PageOwner, page.GetProperty("scene").GetString());
        var children = page.GetProperty("content").GetProperty("children");
        Equal(2, children.GetArrayLength());
        var filter = children[0].GetProperty("rows")[0].GetProperty("widgets")[0];
        Equal("choices", filter.GetProperty("kind").GetString());
        var binding = children[1].GetProperty("dataSource");
        Equal("compago.ui.data", binding.GetProperty("command").GetString());
        Equal("{selection." + filter.GetProperty("channel").GetString() + ".value}",
            binding.GetProperty("args").GetProperty("category").GetString());
        True(!filter.TryGetProperty("commitAction", out _) && !children[1].TryGetProperty("rowActions", out _),
            "只读页面不得声明操作。");
        Equal(0, (await ReadPageProtocol(archive, "compago.ui.actions")).GetProperty("actions").GetArrayLength());

        var category = filter.GetProperty("options")[1].GetString();
        var rows = await ReadPageProtocol(archive, "compago.ui.data category=" + category);
        Equal(1, rows.GetArrayLength());
        Equal("compago.support.twin_bearing", rows[0].GetProperty("command").GetString());
        var fasteners = await ReadPageProtocol(archive, "compago.ui.data category=" + filter.GetProperty("options")[2].GetString());
        Equal(6, fasteners.GetArrayLength());
        Equal("compago.fastener.ring", fasteners[5].GetProperty("command").GetString());
        Equal("type, size", fasteners[5].GetProperty("parameters").GetString());
        await ExpectRejection(archive, "compago.fastener.ring type=e_ring size=200", "规格可选");
        Equal("compago.fastener.key", fasteners[3].GetProperty("command").GetString());
        Equal("compago.fastener.pin", fasteners[4].GetProperty("command").GetString());
        await ExpectRejection(archive, "compago.fastener.key type=woodruff size=4x7.5x19 length=40", "省略");
        await ExpectRejection(archive, "compago.fastener.key type=spline size=8x7 length=40", "6x23x26x6");
        await ExpectRejection(archive, "compago.fastener.pin type=cylindrical size=6 length=250", "30");
        Equal("螺母", fasteners[0].GetProperty("title").GetString());
        Equal("compago.fastener.nut", fasteners[0].GetProperty("command").GetString());
        Equal(0, (await ReadPageProtocol(archive, "compago.ui.data category=unknown")).GetArrayLength());
        Equal("size, type", fasteners[0].GetProperty("parameters").GetString());
        Equal("螺钉", fasteners[1].GetProperty("title").GetString());
        Equal("compago.fastener.screw", fasteners[1].GetProperty("command").GetString());
        Equal("size, length, head", fasteners[1].GetProperty("parameters").GetString());
        Equal("垫圈", fasteners[2].GetProperty("title").GetString());
        Equal("compago.fastener.washer", fasteners[2].GetProperty("command").GetString());
        var washerParameters = fasteners[2].GetProperty("parameters").GetString()!.Split(", ");
        foreach (var selector in new[] { "family", "nominal_mm", "grade", "tooth_side", "tab_width_mm", "teeth", "type", "size" })
            True(washerParameters.Contains(selector), $"垫圈表缺少 {selector}");
        var bearings = await ReadPageProtocol(archive, "compago.ui.data category=" + filter.GetProperty("options")[3].GetString());
        Equal(1, bearings.GetArrayLength());
        Equal("轴承", bearings[0].GetProperty("title").GetString());
        Equal("compago.bearing.generate", bearings[0].GetProperty("command").GetString());
        Equal("type, size, closure", bearings[0].GetProperty("parameters").GetString());
        var seals = await ReadPageProtocol(archive, "compago.ui.data category=密封件");
        Equal(2, seals.GetArrayLength());
        Equal("compago.seal.generate", seals[0].GetProperty("command").GetString());
        Equal("type, size", seals[0].GetProperty("parameters").GetString());
        Equal("O 型圈", seals[1].GetProperty("title").GetString());
        Equal("compago.seal.o_ring", seals[1].GetProperty("command").GetString());
        Equal("series, size", seals[1].GetProperty("parameters").GetString());
        await ExpectRejection(archive, "compago.seal.o_ring series=G size=16x3.55", "G 系列未收录");
        await ExpectRejection(archive, "compago.seal.generate type=S size=40x48x5", "规格可选");
        var profiles = await ReadPageProtocol(archive, "compago.ui.data category=型材");
        Equal(2, profiles.GetArrayLength());
        Equal("铝型材", profiles[0].GetProperty("title").GetString());
        Equal("compago.profile.aluminum", profiles[0].GetProperty("command").GetString());
        Equal("section, length_mm", profiles[0].GetProperty("parameters").GetString());
        Equal("角码", profiles[1].GetProperty("title").GetString());
        Equal("compago.profile.bracket", profiles[1].GetProperty("command").GetString());
        Equal("model", profiles[1].GetProperty("parameters").GetString());
        await ExpectRejection(archive, "compago.profile.bracket model=4040", "TPFE-408-4040");
        await ExpectRejection(archive, "compago.profile.bracket model=TPFE-408-4040 length_mm=38.5", "未知参数");
        await ExpectRejection(archive, "compago.profile.aluminum section=4040 length_mm=300", "eu_j4040ge");
        await ExpectRejection(archive, "compago.profile.aluminum section=gb_4040 length_mm=0", "50–6000");
        await ExpectRejection(archive, "compago.profile.aluminum section=eu_j4040ge length_mm=6001", "50–6000");
        await ExpectRejection(archive, "compago.profile.aluminum section=gb_4040 length_mm=300 slot_mm=8.2", "未知参数");
        var renderers = await ReadPageProtocol(archive, "compago.ui.data category=渲染");
        Equal(1, renderers.GetArrayLength());
        Equal("compago.render.views", renderers[0].GetProperty("command").GetString());
        Equal("step_path, hidden_lines", renderers[0].GetProperty("parameters").GetString());
        await ExpectRejection(archive, "compago.render.views step_path=relative.step", "绝对路径");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_roller size=25x52x15 closure=open", "magneto_en");
        await ExpectRejection(archive, "compago.bearing.generate type=flanged_miniature_ball size=4x10.3x2.5 closure=open", "4x9x2.5");
        await ExpectRejection(archive, "compago.bearing.generate type=instrument_precision_ball size=0.6x2x0.8 closure=shield", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=magneto_en size=8x24x8 closure=open", "8x24x7");
        await ExpectRejection(archive, "compago.bearing.generate type=double_row_deep_groove_ball size=25x52x15 closure=open", "25x52x18");
        await ExpectRejection(archive, "compago.bearing.generate type=cylindrical_roller_nn size=25x52x15 closure=open", "100x140x40");
        await ExpectRejection(archive, "compago.bearing.generate type=cylindrical_roller_nnu size=100x140x40 closure=seal", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_needle_roller size=25x42x11 closure=open", "25x42x4");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_cylindrical_roller size=25x42x11 closure=seal", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_spherical_roller size=25x52x18 closure=open", "60x130x42");
        await ExpectRejection(archive, "compago.bearing.generate type=spherical_roller size=25x52x15 closure=open", "25x52x18");
        await ExpectRejection(archive, "compago.bearing.generate type=double_row_angular_contact_ball size=25x52x15 closure=open", "25x52x20.6");
        await ExpectRejection(archive, "compago.bearing.generate type=self_aligning_ball size=25x52x15 closure=shield", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=tapered_roller size=25x52x15 closure=open", "25x52x16.25");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_ball size=25x42x17 closure=open", "25x42x11");
        await ExpectRejection(archive, "compago.bearing.generate type=needle_roller size=25x42x17 closure=seal", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=needle_roller_rna size=20x37x17 closure=open", "25x37x17");
        await ExpectRejection(archive, "compago.bearing.generate type=needle_roller_hk size=25x37x17 closure=open", "25x32x12");
        await ExpectRejection(archive, "compago.bearing.generate type=needle_roller_k size=25x30x17 closure=seal", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=deep_groove_ball size=25x52x16 closure=open", "25x52x15");
        await ExpectRejection(archive, "compago.bearing.generate type=deep_groove_ball size=25x52x15 closure=single", "shield");
        await ExpectRejection(archive, "compago.bearing.generate type=angular_contact_ball size=25x52x15 closure=shield", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=cylindrical_roller size=10x26x8 closure=open", "25x52x15");
        var washerOptions = await ReadPageProtocol(archive, "compago.fastener.washer type=lock_countersunk_serrated");
        Equal("M3,M4,M5,M6,M8,M10,M12", string.Join(",", washerOptions.GetProperty("sizes")
            .EnumerateArray().Select(value => value.GetString())));
        var splitWasher = await ReadPageProtocol(archive, "compago.fastener.washer family=toothed seat=countersunk tooth_form=serrated");
        Equal("lock_countersunk_serrated", splitWasher.GetProperty("type").GetString());
        var choices = await ReadPageProtocol(archive, "compago.fastener.washer family=plain series=normal grade=A edge=plain nominal_mm=10");
        Equal(2, choices.GetProperty("options").GetProperty("edition").GetArrayLength());
        await ExpectRejection(archive, "compago.fastener.washer family=plain teeth=20 nominal_mm=10", "没有标准规格");
        await ExpectRejection(archive, "compago.fastener.washer type=lock_countersunk_serrated nominal_mm=7", "M8");
        await ExpectRejection(archive, "compago.fastener.washer type=flat nominal_mm=10 size=M8", "不一致");
        await ExpectRejection(archive, "compago.fastener.washer size=M2 type=large", "可选 M3");
        await ExpectRejection(archive, "compago.fastener.washer size=M64 type=spring", "M48");
        await ExpectRejection(archive, "compago.fastener.washer size=M7 type=flat", "M8");
        await ExpectRejection(archive, "compago.fastener.screw size=M3 length=20 head=hex_flange", "M5");
        await ExpectRejection(archive, "compago.fastener.screw size=M6 length=6 head=countersunk", "12");
        await ExpectRejection(archive, "compago.fastener.screw size=M6 length=17 head=cap", "16");
        await ExpectRejection(archive, "compago.fastener.nut size=M10 type=thin pitch_mm=1.25", "未知参数");
        await ExpectRejection(archive, "compago.fastener.nut size=M10x1.1 type=thin", "M10x1.25");
        await ExpectRejection(archive, "compago.fastener.nut size=M10x1.25 type=C", "请选 size=M10");
        await ExpectRejection(archive, "compago.fastener.nut size=M10 type=B", "type=A");
        await ExpectRejection(archive, "compago.fastener.nut size=M0.6 type=A", "type=micro");
        await ExpectRejection(archive, "compago.fastener.nut size=M18 type=high", "M18x1.5");
        await ExpectRejection(archive, "compago.fastener.nut size=M20x2 type=flange", "M20x1.5");
        await ExpectRejection(archive, "compago.fastener.nut size=M18x1.5 type=nylon", "M20x1.5");
    }
    finally
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}

// 调已发布宿主的 `HistoryVulcan.Cli.exe --probe`：宿主根目录在构建时写进本程序集（见 csproj 的 HistoryVulcanHostRoot）。
static async Task<JsonElement> ReadPageProtocol(string package, string command)
{
    var probe = await Probe(package, command);
    True(probe.GetProperty("success").GetBoolean(), probe.GetRawText());
    var result = probe.GetProperty("data").GetProperty("result");
    True(result.GetProperty("success").GetBoolean(), result.GetRawText());
    return result.GetProperty("data");
}

static async Task ExpectRejection(string package, string command, string hint)
{
    var probe = await Probe(package, command);
    True(!probe.GetProperty("success").GetBoolean(), "应拒绝表外规格：" + command);
    var message = probe.GetProperty("data").GetProperty("result").GetProperty("message").GetString();
    True(message?.Contains(hint, StringComparison.Ordinal) == true, "提示应包含可用规格：" + message);
}

static async Task<JsonElement> Probe(string package, string? command = null)
{
    var hostRoot = Assembly.GetExecutingAssembly()
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(item => item.Key == "HistoryVulcanHostRoot")?.Value;
    if (string.IsNullOrEmpty(hostRoot))
        throw new InvalidOperationException("构建时没有写入 HistoryVulcanHostRoot。");
    var cli = Path.Combine(hostRoot, "HistoryVulcan.Cli.exe");
    True(File.Exists(cli), $"找不到宿主命令行：{cli}（宿主 5.9.0 起提供 --probe）");

    var start = new ProcessStartInfo(cli)
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        StandardOutputEncoding = Encoding.UTF8,
    };
    foreach (var argument in new[] { "--probe", package, "--format", "json" })
        start.ArgumentList.Add(argument);
    if (command is not null)
    {
        start.ArgumentList.Add("--cli");
        start.ArgumentList.Add(command);
    }

    using var process = Process.Start(start)!;
    var output = await process.StandardOutput.ReadToEndAsync();
    var error = await process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    True(output.TrimStart().StartsWith('{'), $"--probe 没有输出 JSON（退出码 {process.ExitCode}）：{output}{error}");
    using var document = JsonDocument.Parse(output);
    return document.RootElement.Clone();
}

static JsonElement ReadManifest(string path)
{
    using var document = JsonDocument.Parse(File.ReadAllText(path));
    return document.RootElement.Clone();
}

// 与 eng/Build-*Package.ps1 同一格式：大写十六进制、两个空格、正斜杠路径、无 BOM。
// 与宿主实际 nupkg 相同：nuspec 与模块有效载荷平铺，不带运行区状态或数据。
static void WriteNugetPackage(string package, string archive, string version)
{
    File.WriteAllText(Path.Combine(package, CompagoIdentity.Name + ".nuspec"), $"""
        <?xml version="1.0" encoding="utf-8"?>
        <package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
          <metadata><id>{CompagoIdentity.Name}</id><version>{version}</version>
          <authors>HistoryVulcan</authors><description>{CompagoIdentity.Name}</description></metadata>
        </package>
        """, new UTF8Encoding(false));
    ZipFile.CreateFromDirectory(package, archive);
}

static void True(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"期望 {expected}，实际 {actual}");
}
