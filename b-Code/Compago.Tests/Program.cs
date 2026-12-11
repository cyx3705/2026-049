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

if (args is ["--dimensions-candidate", var dimensionsCandidate])
{
    await TestSplitDimensions(dimensionsCandidate);
    Console.WriteLine("PASS Compago split dimensions and STEP readback");
    return;
}

TestVersionsAgree();
Console.WriteLine("PASS Compago identity and version");
await TestExportRead();
Console.WriteLine("PASS Compago STEP chunk transfer");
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

static async Task TestExportRead()
{
    var directory = Directory.CreateTempSubdirectory("compago-test-exports-");
    try
    {
        var exports = directory.CreateSubdirectory("exports");
        var name = $"gear-{Guid.NewGuid():N}.step";
        var content = System.Security.Cryptography.RandomNumberGenerator.GetBytes(ExportReadCommand.ChunkBytes + 19);
        await File.WriteAllBytesAsync(Path.Combine(exports.FullName, name), content);
        await File.WriteAllBytesAsync(Path.Combine(directory.FullName, name), content);

        var first = await ExportReadCommand.ReadAsync(directory.FullName, name, "0", default);
        True(first.Success, first.Message);
        var firstChunk = JsonSerializer.SerializeToElement(first.Data);
        Equal(0L, firstChunk.GetProperty("offset").GetInt64());
        Equal((long)content.Length, firstChunk.GetProperty("length").GetInt64());
        Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content)),
            firstChunk.GetProperty("sha256").GetString());
        var firstBytes = firstChunk.GetProperty("bytes").GetBytesFromBase64();
        Equal(ExportReadCommand.ChunkBytes, firstBytes.Length);

        var second = await ExportReadCommand.ReadAsync(directory.FullName, name,
            ExportReadCommand.ChunkBytes.ToString(System.Globalization.CultureInfo.InvariantCulture), default);
        True(second.Success, second.Message);
        var secondChunk = JsonSerializer.SerializeToElement(second.Data);
        Equal((long)firstBytes.Length, secondChunk.GetProperty("offset").GetInt64());
        Equal((long)content.Length, secondChunk.GetProperty("length").GetInt64());
        True(firstBytes.Concat(secondChunk.GetProperty("bytes").GetBytesFromBase64()).SequenceEqual(content),
            "分块下载必须与已发布文件逐字节相同。");

        foreach (var candidate in new[] { "../" + name, @"..\" + name, "gear.step", $"missing-{Guid.NewGuid():N}.step" })
            True(!(await ExportReadCommand.ReadAsync(directory.FullName, candidate, "0", default)).Success,
                $"不应提供文件 {candidate}。");
        True(!(await ExportReadCommand.ReadAsync(directory.FullName, name, "-1", default)).Success, "拒绝负偏移。");
        True(!(await ExportReadCommand.ReadAsync(directory.FullName, name, "9999999999", default)).Success,
            "拒绝超出文件的偏移。");
    }
    finally
    {
        directory.Delete(recursive: true);
    }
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
                     "Compago.HexNut.Model.dll",
                     "Compago.Parts.dll",
                     "Compago.ModelApi.dll",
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
        Equal(31, module.GetProperty("commandCount").GetInt32());
        await ExpectRejection(archive, "compago.export.read file=../gear.step offset=0", "STEP 文件名");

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

        var categories = filter.GetProperty("options").EnumerateArray().Select(option => option.GetString()).ToArray();
        True(categories.Contains("传动件") && !categories.Contains("轴承") && !categories.Contains("轴承座"),
            "丝杆、丝杆螺母、轴承和轴承座应归在传动件。");
        var fasteners = await ReadPageProtocol(archive, "compago.ui.data category=紧固件");
        Equal(6, fasteners.GetArrayLength());
        Equal("compago.fastener.ring", fasteners[5].GetProperty("command").GetString());
        Equal("type, nominal_mm", fasteners[5].GetProperty("parameters").GetString());
        await ExpectRejection(archive, "compago.fastener.ring type=e_ring nominal_mm=200", "规格可选");
        await ExpectRejection(archive, "compago.fastener.ring type=e_ring nominal_mm=2.5 size=2.5", "未知参数");
        await ExpectRejection(archive, "compago.fastener.ring type=shaft_a nominal_mm=2.5", "规格可选");
        Equal("compago.fastener.key", fasteners[3].GetProperty("command").GetString());
        Equal("type, width_mm, height_mm, arc_diameter_mm, shaft_diameter_mm, teeth, minor_diameter_mm, major_diameter_mm, length",
            fasteners[3].GetProperty("parameters").GetString());
        Equal("compago.fastener.pin", fasteners[4].GetProperty("command").GetString());
        await ExpectRejection(archive, "compago.fastener.key type=woodruff width_mm=4 height_mm=7.5 arc_diameter_mm=19 length=40", "省略");
        await ExpectRejection(archive, "compago.fastener.key type=spline teeth=6 minor_diameter_mm=23 major_diameter_mm=27 width_mm=6 length=40", "6x23x26x6");
        await ExpectRejection(archive, "compago.fastener.key type=parallel_a width_mm=8 height_mm=7 teeth=6 length=40", "不适用尺寸 teeth");
        await ExpectRejection(archive, "compago.fastener.key type=woodruff width_mm=4 height_mm=7.5", "缺少尺寸 arc_diameter_mm");
        await ExpectRejection(archive, "compago.fastener.pin type=cylindrical size=6 length=250", "30");
        Equal("螺母", fasteners[0].GetProperty("title").GetString());
        Equal("compago.fastener.nut", fasteners[0].GetProperty("command").GetString());
        Equal(0, (await ReadPageProtocol(archive, "compago.ui.data category=unknown")).GetArrayLength());
        Equal("diameter_mm, pitch_mm, type", fasteners[0].GetProperty("parameters").GetString());
        Equal("螺钉", fasteners[1].GetProperty("title").GetString());
        Equal("compago.fastener.screw", fasteners[1].GetProperty("command").GetString());
        Equal("size, length, head", fasteners[1].GetProperty("parameters").GetString());
        Equal("垫圈", fasteners[2].GetProperty("title").GetString());
        Equal("compago.fastener.washer", fasteners[2].GetProperty("command").GetString());
        Equal("type, nominal_mm", fasteners[2].GetProperty("parameters").GetString());
        var seals = await ReadPageProtocol(archive, "compago.ui.data category=密封件");
        Equal(2, seals.GetArrayLength());
        Equal("compago.seal.generate", seals[0].GetProperty("command").GetString());
        Equal("type, inner_mm, outer_mm, groove_length_mm", seals[0].GetProperty("parameters").GetString());
        Equal("O 型圈", seals[1].GetProperty("title").GetString());
        Equal("compago.seal.o_ring", seals[1].GetProperty("command").GetString());
        Equal("series, inner_mm, cross_section_mm", seals[1].GetProperty("parameters").GetString());
        await ExpectRejection(archive, "compago.seal.generate type=S inner_mm=40 outer_mm=32 groove_length_mm=10", "规格可选");
        await ExpectRejection(archive, "compago.seal.o_ring series=G inner_mm=25 cross_section_mm=-2.65", "必须是有限正数");
        await ExpectRejection(archive, "compago.seal.o_ring series=G inner_mm=16 cross_section_mm=3.55", "G 系列未收录");
        var profiles = await ReadPageProtocol(archive, "compago.ui.data category=型材");
        Equal(5, profiles.GetArrayLength());
        Equal("铝型材", profiles[0].GetProperty("title").GetString());
        Equal("compago.profile.aluminum", profiles[0].GetProperty("command").GetString());
        Equal("section, length_mm", profiles[0].GetProperty("parameters").GetString());
        Equal("角码", profiles[1].GetProperty("title").GetString());
        Equal("compago.profile.bracket", profiles[1].GetProperty("command").GetString());
        Equal("model, hardware", profiles[1].GetProperty("parameters").GetString());
        Equal("T 型螺母", profiles[2].GetProperty("title").GetString());
        Equal("compago.profile.t_nut", profiles[2].GetProperty("command").GetString());
        Equal("type, series, slot_mm, thread_mm", profiles[2].GetProperty("parameters").GetString());
        Equal("地脚", profiles[3].GetProperty("title").GetString());
        Equal("compago.profile.leveling_foot", profiles[3].GetProperty("command").GetString());
        Equal("base_diameter_mm, thread_mm, thread_length_mm", profiles[3].GetProperty("parameters").GetString());
        Equal("机台", profiles[4].GetProperty("title").GetString());
        Equal("compago.profile.machine_frame", profiles[4].GetProperty("command").GetString());
        Equal("length_mm, width_mm, height_mm, mode, bay_length_mm, bay_ratio, tabletop_screw_head", profiles[4].GetProperty("parameters").GetString());
        var transmission = await ReadPageProtocol(archive, "compago.ui.data category=传动件");
        Equal(13, transmission.GetArrayLength());
        Equal("compago.transmission.lead_screw", transmission[0].GetProperty("command").GetString());
        Equal("diameter_mm, pitch_mm, length_mm, starts, hand, end_style", transmission[0].GetProperty("parameters").GetString());
        Equal("compago.transmission.lead_screw_nut", transmission[1].GetProperty("command").GetString());
        Equal("outside_mm, length_mm", transmission[1].GetProperty("parameters").GetString());
        Equal("链轮", transmission[2].GetProperty("title").GetString());
        Equal("compago.transmission.sprocket", transmission[2].GetProperty("command").GetString());
        Equal("chain, teeth, strands, hub_type, bore_mm, keyway", transmission[2].GetProperty("parameters").GetString());
        Equal("链条", transmission[3].GetProperty("title").GetString());
        Equal("compago.transmission.chain", transmission[3].GetProperty("command").GetString());
        Equal("chain, strands, links, path, closed", transmission[3].GetProperty("parameters").GetString());
        Equal("带轮", transmission[4].GetProperty("title").GetString());
        Equal("compago.transmission.pulley", transmission[4].GetProperty("command").GetString());
        Equal("section, diameter_mm, grooves, width_mm, structure, crowned, hub_type, bore_mm, keyway", transmission[4].GetProperty("parameters").GetString());
        Equal("传动带", transmission[5].GetProperty("title").GetString());
        Equal("compago.transmission.belt", transmission[5].GetProperty("command").GetString());
        Equal("section, length_mm, grooves, width_mm, thickness_mm, pulley_diameter_mm, path, closed",
            transmission[5].GetProperty("parameters").GetString());
        Equal("同步轮", transmission[6].GetProperty("title").GetString());
        Equal("compago.transmission.timing_pulley", transmission[6].GetProperty("command").GetString());
        Equal("section, teeth, width_mm, flange, structure, hub_type, bore_mm, keyway", transmission[6].GetProperty("parameters").GetString());
        Equal("同步带", transmission[7].GetProperty("title").GetString());
        Equal("compago.transmission.timing_belt", transmission[7].GetProperty("command").GetString());
        Equal("section, teeth, width_mm, path, closed", transmission[7].GetProperty("parameters").GetString());
        Equal("联轴器", transmission[8].GetProperty("title").GetString());
        Equal("compago.transmission.coupling", transmission[8].GetProperty("command").GetString());
        Equal("model, bore1_mm, bore2_mm, bore_type, keyway", transmission[8].GetProperty("parameters").GetString());
        Equal("齿轮", transmission[9].GetProperty("title").GetString());
        Equal("compago.transmission.gear", transmission[9].GetProperty("command").GetString());
        Equal("type, module_mm, teeth, width_mm, helix_angle_deg, hand, mate_teeth, outer_diameter_mm, height_mm, profile_shift, structure, hub_type, bore_mm, keyway", transmission[9].GetProperty("parameters").GetString());
        Equal("轴承", transmission[10].GetProperty("title").GetString());
        Equal("compago.bearing.generate", transmission[10].GetProperty("command").GetString());
        Equal("type, bore_mm, outside_mm, width_mm, closure", transmission[10].GetProperty("parameters").GetString());
        Equal("轴承座", transmission[11].GetProperty("title").GetString());
        Equal("compago.support.twin_bearing", transmission[11].GetProperty("command").GetString());
        Equal("model, include_bearing, end_cover", transmission[11].GetProperty("parameters").GetString());
        Equal("轴", transmission[12].GetProperty("title").GetString());
        Equal("compago.transmission.shaft", transmission[12].GetProperty("command").GetString());
        Equal("segments, bore_mm, start_chamfer_mm, end_chamfer_mm, keyways, shoulder_fillets", transmission[12].GetProperty("parameters").GetString());
        await ExpectRejection(archive, "compago.transmission.shaft segments=20x25,,30x50", "第 2 段");
        await ExpectRejection(archive, "compago.transmission.shaft segments=20x0", "长度");
        await ExpectRejection(archive, "compago.transmission.shaft segments=20:8x25 bore_mm=8", "壁厚");
        await ExpectRejection(archive, "compago.transmission.shaft segments=20x4 start_chamfer_mm=2 end_chamfer_mm=2", "过短");
        await ExpectRejection(archive, "compago.transmission.shaft segments=10:30x5 start_chamfer_mm=1", "45° 倒角");
        await ExpectRejection(archive, "compago.transmission.shaft segments=20x25,30x50 keyways=20:12:5:2", "同一圆柱面");
        await ExpectRejection(archive, "compago.transmission.shaft segments=20x25 bore_mm=16 keyways=4:12:5:2", "槽底到通孔");
        await ExpectRejection(archive, "compago.transmission.shaft segments=30x50 keyways=4:12:5:2:355,6:12:6:2:5", "重叠");
        await ExpectRejection(archive, "compago.transmission.shaft segments=20x25,20x50 shoulder_fillets=1:1", "没有轴肩");
        await ExpectRejection(archive, "compago.transmission.shaft segments=20x25,30x50 shoulder_fillets=1:5", "圆角过大");
        await ExpectRejection(archive, "compago.transmission.shaft segments=30x25,20x4,30x25 shoulder_fillets=1:2,2:2", "没有留出足够轴段");
        await ExpectRejection(archive, "compago.transmission.gear type=worm module_mm=2 teeth=24", "type");
        await ExpectRejection(archive, "compago.transmission.gear type=spur module_mm=2.3 teeth=24", "GB/T 1357-2008");
        await ExpectRejection(archive, "compago.transmission.gear type=spur module_mm=2 teeth=8", "10–150");
        await ExpectRejection(archive, "compago.transmission.gear type=spur module_mm=2 teeth=24 helix_angle_deg=15", "helical");
        await ExpectRejection(archive, "compago.transmission.gear type=helical module_mm=2 teeth=24 helix_angle_deg=40", "5°–35°");
        await ExpectRejection(archive, "compago.transmission.gear type=spur module_mm=2 teeth=24 hand=left", "helical");
        await ExpectRejection(archive, "compago.transmission.gear type=spur module_mm=2 teeth=24 mate_teeth=30", "bevel");
        await ExpectRejection(archive, "compago.transmission.gear type=internal module_mm=2 teeth=16", "24–160");
        await ExpectRejection(archive, "compago.transmission.gear type=rack module_mm=2 teeth=10 keyway=true", "keyway");
        await ExpectRejection(archive, "compago.transmission.gear type=spur module_mm=2 teeth=14 bore_mm=25", "最小壁厚限制");
        await ExpectRejection(archive, "compago.support.twin_bearing model=BAD", "model");
        await ExpectRejection(archive, "compago.support.twin_bearing model=UCP205 end_cover=half", "end_cover");
        await ExpectRejection(archive, "compago.support.twin_bearing model=BK12 end_cover=closed", "支持 end_cover");
        await ExpectRejection(archive, "compago.transmission.coupling model=BAD", "model");
        await ExpectRejection(archive, "compago.transmission.coupling model=LM85 bore_type=Z", "bore_type");
        await ExpectRejection(archive, "compago.transmission.coupling model=LM50 bore1_mm=30", "允许轴孔范围为");
        await ExpectRejection(archive, "compago.transmission.coupling model=GY1 bore2_mm=-5", "必须是有限正数");
        await ExpectRejection(archive, "compago.transmission.timing_belt section=SPA teeth=40", "section");
        await ExpectRejection(archive, "compago.transmission.timing_belt section=5M teeth=4", "6–600");
        await ExpectRejection(archive, "compago.transmission.timing_belt section=5M teeth=40 width_mm=2", "width_mm");
        await ExpectRejection(archive, "compago.transmission.timing_belt section=5M teeth=40 path=\"0,0\"", "至少需要 2 个坐标点");
        await ExpectRejection(archive, "compago.transmission.timing_belt section=5M teeth=40 path=\"0,0;50,0\"", "不足以布置 40 齿");
        await ExpectRejection(archive, "compago.transmission.timing_pulley section=SPA teeth=24", "section");
        await ExpectRejection(archive, "compago.transmission.timing_pulley section=5M teeth=10", "12–150");
        await ExpectRejection(archive, "compago.transmission.timing_pulley section=5M teeth=24 flange=both", "flange");
        await ExpectRejection(archive, "compago.transmission.timing_pulley section=MXL teeth=12 bore_mm=4 keyway=true", "6–200 mm");
        await ExpectRejection(archive, "compago.transmission.timing_pulley section=5M teeth=14 bore_mm=25", "最小壁厚限制");
        await ExpectRejection(archive, "compago.transmission.belt section=5M", "section");
        await ExpectRejection(archive, "compago.transmission.belt section=SPA grooves=13", "grooves");
        await ExpectRejection(archive, "compago.transmission.belt section=SPA width_mm=40", "FLAT");
        await ExpectRejection(archive, "compago.transmission.belt section=FLAT thickness_mm=0", "thickness_mm");
        await ExpectRejection(archive, "compago.transmission.belt section=R6 pulley_diameter_mm=20", "pulley_diameter_mm");
        await ExpectRejection(archive, "compago.transmission.belt section=R6 length_mm=1", "半径");
        await ExpectRejection(archive, "compago.transmission.belt section=PK length_mm=150 path=\"0,0;100,0\"", "实际长度");
        await ExpectRejection(archive, "compago.transmission.belt section=FLAT path=\"0,0;60,0;0,0\" closed=false", "首尾");
        await ExpectRejection(archive, "compago.transmission.belt section=SPA path=\"M 40,-50 L 40,0 A 25,25 0 0 1 40,50\"", "相切");
        await ExpectRejection(archive, "compago.transmission.pulley section=HTD5M diameter_mm=100", "section");
        await ExpectRejection(archive, "compago.transmission.pulley section=SPA diameter_mm=60", "90–2000");
        await ExpectRejection(archive, "compago.transmission.pulley section=FLAT diameter_mm=125 grooves=2", "FLAT");
        await ExpectRejection(archive, "compago.transmission.pulley section=SPA diameter_mm=125 width_mm=40", "FLAT");
        await ExpectRejection(archive, "compago.transmission.pulley section=PK diameter_mm=80 crowned=true", "FLAT");
        await ExpectRejection(archive, "compago.transmission.pulley section=PH diameter_mm=20 bore_mm=4 keyway=true", "6–200 mm");
        await ExpectRejection(archive, "compago.transmission.pulley section=A diameter_mm=80 bore_mm=55", "最小壁厚限制");
        await ExpectRejection(archive, "compago.transmission.chain chain=08C links=10", "chain");
        await ExpectRejection(archive, "compago.transmission.chain chain=08B strands=4", "strands");
        await ExpectRejection(archive, "compago.transmission.chain chain=08B links=1", "2–400");
        await ExpectRejection(archive, "compago.transmission.chain chain=08B closed=true", "未传入 path");
        await ExpectRejection(archive, "compago.transmission.chain chain=08B path=\"0,0\"", "至少需要 2 个坐标点");
        await ExpectRejection(archive, "compago.transmission.chain chain=08B links=15 path=\"0,0;100,0;100,50;0,50;Z\"", "偶数");
        await ExpectRejection(archive, "compago.transmission.chain chain=08B links=20 path=\"0,0;50,0\"", "不足以摆放 20 节");
        await ExpectRejection(archive, "compago.transmission.sprocket chain=08C teeth=20", "chain");
        await ExpectRejection(archive, "compago.transmission.sprocket chain=08B teeth=8", "9–120");
        await ExpectRejection(archive, "compago.transmission.sprocket chain=08B teeth=20 strands=4", "strands");
        await ExpectRejection(archive, "compago.transmission.sprocket chain=08B teeth=20 hub_type=d", "hub_type");
        await ExpectRejection(archive, "compago.transmission.sprocket chain=04B teeth=9 bore_mm=4 keyway=true", "6–200 mm");
        await ExpectRejection(archive, "compago.transmission.sprocket chain=08B teeth=12 bore_mm=40", "超出链轮最小壁厚限制");
        await ExpectRejection(archive, "compago.transmission.lead_screw_nut outside_mm=18", "outside_mm");
        await ExpectRejection(archive, "compago.transmission.lead_screw_nut length_mm=12", "length_mm");
        await ExpectRejection(archive, "compago.transmission.lead_screw diameter_mm=16 pitch_mm=2 length_mm=40", "Tr16×4");
        await ExpectRejection(archive, "compago.transmission.lead_screw diameter_mm=16 pitch_mm=4 length_mm=4", "length_mm");
        await ExpectRejection(archive, "compago.transmission.lead_screw diameter_mm=16 pitch_mm=4 length_mm=1000.1", "length_mm");
        await ExpectRejection(archive, "compago.transmission.lead_screw diameter_mm=16 pitch_mm=4 length_mm=40 starts=3", "starts");
        await ExpectRejection(archive, "compago.transmission.lead_screw diameter_mm=16 pitch_mm=4 length_mm=40 hand=both", "hand");
        await ExpectRejection(archive, "compago.transmission.lead_screw diameter_mm=16 pitch_mm=4 length_mm=40 size=Tr16x4", "未知参数");
        await ExpectRejection(archive, "compago.transmission.lead_screw diameter_mm=18 pitch_mm=4 length_mm=300 end_style=mounted", "Tr16×4");
        await ExpectRejection(archive, "compago.transmission.lead_screw diameter_mm=16 pitch_mm=4 length_mm=70.9 end_style=mounted", "71–1000");
        await ExpectRejection(archive, "compago.profile.machine_frame length_mm=2100 width_mm=850 height_mm=900 tabletop_screw_head=round", "tabletop_screw_head");
        await ExpectRejection(archive, "compago.profile.machine_frame length_mm=350 width_mm=850 height_mm=900", "400–6000");
        await ExpectRejection(archive, "compago.profile.machine_frame length_mm=2100 width_mm=850 height_mm=900 mode=fixed_bay bay_ratio=1.5", "请省略 bay_ratio");
        await ExpectRejection(archive, "compago.profile.machine_frame length_mm=2100 width_mm=850 height_mm=900 mode=proportional bay_length_mm=800", "请省略 bay_length_mm");
        await ExpectRejection(archive, "compago.profile.leveling_foot base_diameter_mm=45 thread_mm=10 thread_length_mm=68", "40、50、60");
        await ExpectRejection(archive, "compago.profile.leveling_foot base_diameter_mm=60 thread_mm=14 thread_length_mm=68", "8、10、12、16");
        await ExpectRejection(archive, "compago.profile.leveling_foot base_diameter_mm=40 thread_mm=8 thread_length_mm=98", "43、68");
        await ExpectRejection(archive, "compago.profile.t_nut type=eu series=40 thread_mm=6", "slot_mm=8");
        await ExpectRejection(archive, "compago.profile.t_nut type=gb series=20 thread_mm=4", "30、40");
        await ExpectRejection(archive, "compago.profile.t_nut type=gb series=40 slot_mm=10 thread_mm=6", "slot_mm 可选 8");
        await ExpectRejection(archive, "compago.profile.t_nut type=eu series=30 thread_mm=8", "thread_mm 可选 4、5、6");
        await ExpectRejection(archive, "compago.profile.bracket model=4040", "TPFE-408-4040");
        await ExpectRejection(archive, "compago.profile.bracket model=TPFE-408-4040 length_mm=38.5", "未知参数");
        await ExpectRejection(archive, "compago.profile.bracket model=TPDB-206-2020 hardware=gb", "hardware 可选 eu");
        await ExpectRejection(archive, "compago.profile.bracket model=TPFE-408-4040 hardware=true", "hardware");
        await ExpectRejection(archive, "compago.profile.aluminum section=4040 length_mm=300", "eu_j4040ge");
        await ExpectRejection(archive, "compago.profile.aluminum section=gb_4040 length_mm=0", "50–6000");
        await ExpectRejection(archive, "compago.profile.aluminum section=eu_j4040ge length_mm=6001", "50–6000");
        await ExpectRejection(archive, "compago.profile.aluminum section=gb_4040 length_mm=300 slot_mm=8.2", "未知参数");
        var renderers = await ReadPageProtocol(archive, "compago.ui.data category=渲染");
        Equal(1, renderers.GetArrayLength());
        Equal("compago.render.views", renderers[0].GetProperty("command").GetString());
        Equal("step_path, hidden_lines", renderers[0].GetProperty("parameters").GetString());
        await ExpectRejection(archive, "compago.render.views step_path=relative.step", "绝对路径");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_roller bore_mm=25 outside_mm=52 width_mm=15 closure=open", "magneto_en");
        await ExpectRejection(archive, "compago.bearing.generate type=flanged_miniature_ball bore_mm=4 outside_mm=10.3 width_mm=2.5 closure=open", "4x9x2.5");
        await ExpectRejection(archive, "compago.bearing.generate type=instrument_precision_ball bore_mm=0.6 outside_mm=2 width_mm=0.8 closure=shield", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=magneto_en bore_mm=8 outside_mm=24 width_mm=8 closure=open", "8x24x7");
        await ExpectRejection(archive, "compago.bearing.generate type=double_row_deep_groove_ball bore_mm=25 outside_mm=52 width_mm=15 closure=open", "25x52x18");
        await ExpectRejection(archive, "compago.bearing.generate type=cylindrical_roller_nn bore_mm=25 outside_mm=52 width_mm=15 closure=open", "100x140x40");
        await ExpectRejection(archive, "compago.bearing.generate type=cylindrical_roller_nnu bore_mm=100 outside_mm=140 width_mm=40 closure=seal", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_needle_roller bore_mm=25 outside_mm=42 width_mm=11 closure=open", "25x42x4");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_cylindrical_roller bore_mm=25 outside_mm=42 width_mm=11 closure=seal", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_spherical_roller bore_mm=25 outside_mm=52 width_mm=18 closure=open", "60x130x42");
        await ExpectRejection(archive, "compago.bearing.generate type=spherical_roller bore_mm=25 outside_mm=52 width_mm=15 closure=open", "25x52x18");
        await ExpectRejection(archive, "compago.bearing.generate type=double_row_angular_contact_ball bore_mm=25 outside_mm=52 width_mm=15 closure=open", "25x52x20.6");
        await ExpectRejection(archive, "compago.bearing.generate type=self_aligning_ball bore_mm=25 outside_mm=52 width_mm=15 closure=shield", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=tapered_roller bore_mm=25 outside_mm=52 width_mm=15 closure=open", "25x52x16.25");
        await ExpectRejection(archive, "compago.bearing.generate type=thrust_ball bore_mm=25 outside_mm=42 width_mm=17 closure=open", "25x42x11");
        await ExpectRejection(archive, "compago.bearing.generate type=needle_roller bore_mm=25 outside_mm=42 width_mm=17 closure=seal", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=needle_roller_rna bore_mm=20 outside_mm=37 width_mm=17 closure=open", "25x37x17");
        await ExpectRejection(archive, "compago.bearing.generate type=needle_roller_hk bore_mm=25 outside_mm=37 width_mm=17 closure=open", "25x32x12");
        await ExpectRejection(archive, "compago.bearing.generate type=needle_roller_k bore_mm=25 outside_mm=30 width_mm=17 closure=seal", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=deep_groove_ball bore_mm=25 outside_mm=52 width_mm=16 closure=open", "25x52x15");
        await ExpectRejection(archive, "compago.bearing.generate type=deep_groove_ball bore_mm=25 outside_mm=52 width_mm=15 closure=single", "shield");
        await ExpectRejection(archive, "compago.bearing.generate type=angular_contact_ball bore_mm=25 outside_mm=52 width_mm=15 closure=shield", "可选 open");
        await ExpectRejection(archive, "compago.bearing.generate type=cylindrical_roller bore_mm=10 outside_mm=26 width_mm=8 closure=open", "25x52x15");
        var washerOptions = await ReadPageProtocol(archive, "compago.fastener.washer type=lock_countersunk_serrated");
        Equal("M3,M4,M5,M6,M8,M10,M12", string.Join(",", washerOptions.GetProperty("sizes")
            .EnumerateArray().Select(value => value.GetString())));
        var tabWasher = await ReadPageProtocol(archive, "compago.fastener.washer type=lock_long_tab");
        True(tabWasher.GetProperty("nominal_mm").EnumerateArray().Any(option => option.GetDecimal() == 2.5m),
            "单耳止动垫圈应列出 2.5 mm 规格。");
        await ExpectRejection(archive, "compago.fastener.washer type=lock_internal_tooth teeth=20 nominal_mm=2.5", "未知参数");
        await ExpectRejection(archive, "compago.fastener.washer type=lock_internal_tooth size=M2.5", "未知参数");
        await ExpectRejection(archive, "compago.fastener.washer type=flat bore_mm=2.95 nominal_mm=2.5", "未知参数");
        await ExpectRejection(archive, "compago.fastener.washer type=lock_countersunk_serrated nominal_mm=7", "M8");
        await ExpectRejection(archive, "compago.fastener.washer type=flat nominal_mm=10 size=M8", "未知参数");
        await ExpectRejection(archive, "compago.fastener.washer type=large nominal_mm=2", "可选 M3");
        await ExpectRejection(archive, "compago.fastener.washer type=spring nominal_mm=64", "M48");
        await ExpectRejection(archive, "compago.fastener.washer type=flat nominal_mm=7", "M8");
        await ExpectRejection(archive, "compago.fastener.screw size=M3 length=20 head=hex_flange", "M5");
        await ExpectRejection(archive, "compago.fastener.screw size=M6 length=6 head=countersunk", "12");
        await ExpectRejection(archive, "compago.fastener.screw size=M6 length=17 head=cap", "16");
        await ExpectRejection(archive, "compago.fastener.nut diameter_mm=10 pitch_mm=1.1 type=thin", "M10x1.25");
        await ExpectRejection(archive, "compago.fastener.nut diameter_mm=10 pitch_mm=1.25 type=C", "请填 diameter_mm=10 并省略 pitch_mm");
        await ExpectRejection(archive, "compago.fastener.nut diameter_mm=10 type=B", "type=A");
        await ExpectRejection(archive, "compago.fastener.nut diameter_mm=0.6 type=A", "type=micro");
        await ExpectRejection(archive, "compago.fastener.nut diameter_mm=18 type=high", "M18x1.5");
        await ExpectRejection(archive, "compago.fastener.nut diameter_mm=20 pitch_mm=2 type=flange", "M20x1.5");
        await ExpectRejection(archive, "compago.fastener.nut diameter_mm=18 pitch_mm=1.5 type=nylon", "M20x1.5");
    }
    finally
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}

static async Task TestSplitDimensions(string package)
{
    var cases = new (string Name, string Common, string Expected, string Dimensions)[]
    {
        ("compago.bearing.generate", "type=deep_groove_ball closure=shield", "25x52x15", "bore_mm=25 outside_mm=52 width_mm=15"),
        ("compago.bearing.generate", "type=needle_roller_k closure=open", "25x30x17", "bore_mm=25 outside_mm=30 width_mm=17"),
        ("compago.fastener.key", "type=parallel_a length=40", "8x7", "width_mm=8 height_mm=7"),
        ("compago.fastener.key", "type=woodruff", "4x7.5x19", "width_mm=4 height_mm=7.5 arc_diameter_mm=19"),
        ("compago.fastener.key", "type=tangential", "60", "shaft_diameter_mm=60"),
        ("compago.fastener.key", "type=spline length=30", "6x23x26x6", "teeth=6 minor_diameter_mm=23 major_diameter_mm=26 width_mm=6"),
        ("compago.fastener.nut", "type=thin", "M10x1.25", "diameter_mm=10 pitch_mm=1.25"),
        ("compago.fastener.nut", "type=thin", "M10x1.5", "diameter_mm=10 pitch_mm=1.5"),
        ("compago.fastener.nut", "type=micro", "M0.6x0.15", "diameter_mm=0.6"),
        ("compago.seal.generate", "type=FC", "40x48x5", "inner_mm=40 outer_mm=48 groove_length_mm=5"),
        ("compago.seal.generate", "type=S", "40x32x10", "inner_mm=32 outer_mm=40 groove_length_mm=10"),
        ("compago.seal.o_ring", "series=G", "25x2.65", "inner_mm=25 cross_section_mm=2.65"),
        ("compago.seal.o_ring", "series=A", "16x3.55", "inner_mm=16 cross_section_mm=3.55"),
    };

    foreach (var (name, common, expected, dimensions) in cases.DistinctBy(item => item.Name))
    {
        var command = (await ReadPageProtocol(package, "vulcan.command.show name=" + name)).GetProperty("command");
        var parameters = command.GetProperty("parameters").EnumerateArray().ToArray();
        True(parameters.All(item => item.GetProperty("name").GetString() != "size"),
            name + " 指令定义仍包含 size。");
        foreach (var param in parameters.Where(item => item.GetProperty("type").GetString() is "double" or "int"))
            Equal(0, param.GetProperty("allowedValues").GetArrayLength());
        await ExpectRejection(package, $"{name} {common} {dimensions} size={expected}", "未知参数");
        await ExpectRejection(package, $"{name} {common} size={expected}", "未知参数");
    }

    foreach (var (name, common, expected, dimensions) in cases)
    {
        var command = $"{name} {common} {dimensions}";
        var result = await ReadPageProtocol(package, command);
        var specification = result.GetProperty("specification");
        var catalogField = name == "compago.fastener.nut" ? "thread" : "size";
        Equal(expected, specification.GetProperty(catalogField).GetString());
        True(Path.GetExtension(result.GetProperty("step_path").GetString()) == ".step", command);
        Console.WriteLine($"PASS {command}");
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
