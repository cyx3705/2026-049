using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

internal static class RenderProbe
{
    internal static async Task RunAsync(string candidate, string fixture, Func<string, string?, Task<JsonElement>> probe)
    {
        var work = Directory.CreateTempSubdirectory("Compago-render-test-");
        try
        {
            candidate = Path.GetFullPath(candidate);
            var path = Path.Combine(work.FullName, "渲染 样件.STP");
            File.Copy(fixture, path);
            var corrupt = Path.Combine(work.FullName, "corrupt.step");
            await File.WriteAllTextAsync(corrupt, "not a STEP");
            var command = "compago.render.views step_path=\"" + path.Replace('\\', '/') + "\"";
            var host = await probe(candidate, command);
            var reply = host.GetProperty("data").GetProperty("result");
            Check(host.GetProperty("success").GetBoolean(), host.GetRawText());
            Check(reply.GetProperty("success").GetBoolean(), reply.GetRawText());
            CheckLayout(reply.GetProperty("data"), hidden: true);

            var package = Path.Combine(work.FullName, "package");
            ZipFile.ExtractToDirectory(candidate, package);
            var responses = await RunMcpAsync(Path.Combine(package, "engine"), path, corrupt);
            Check(responses.Count == 5, "MCP stdout must contain only the five expected replies.");
            Check(responses[1].GetProperty("result").GetProperty("tools")[0].GetProperty("name").GetString()
                  == "compago_render_views", "MCP tool discovery.");
            Check(responses[2].GetProperty("result").GetProperty("isError").GetBoolean(), "Corrupt STEP must fail.");
            var hidden = DecodeResult(responses[3], hidden: true);
            var visible = DecodeResult(responses[4], hidden: false);
            Check(!hidden.SequenceEqual(visible), "Hidden edges must affect the orthographic images.");
            Check(GetPanel(hidden, 1, 0).SequenceEqual(GetPanel(visible, 1, 0)), "ISO must keep visible edges only.");

            var metadata = reply.GetProperty("data");
            var scale = metadata.GetProperty("pixels_per_mm").GetDouble();
            var size = metadata.GetProperty("dimensions_mm");
            var front = InkSize(GetPanel(visible, 0, 1));
            var top = InkSize(GetPanel(visible, 1, 1));
            var right = InkSize(GetPanel(visible, 0, 0));
            Check(Math.Abs(front.Width - top.Width) <= 2, "Front and top must preserve the same X extent.");
            Check(Math.Abs(front.Height - right.Height) <= 2, "Front and right must preserve the same Z extent.");
            Check(Math.Abs(front.Width - size.GetProperty("x").GetDouble() * scale) <= 3
                  && Math.Abs(right.Width - size.GetProperty("y").GetDouble() * scale) <= 3
                  && Math.Abs(front.Height - size.GetProperty("z").GetDouble() * scale) <= 3,
                  "Orthographic bounds in pixels must agree with the STEP dimensions and scale.");
            InkSize(GetPanel(visible, 1, 0));
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static async Task<List<JsonElement>> RunMcpAsync(string engine, string path, string corrupt)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = engine,
        };
        start.ArgumentList.Add(Path.Combine(engine, "Compago.Engine.dll"));
        start.ArgumentList.Add("--render-mcp");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Cannot start MCP server.");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.StandardInput.WriteLineAsync("""
            {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-11-25","capabilities":{},"clientInfo":{"name":"Compago.Tests","version":"1"}}}
            """);
        await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
        await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
        foreach (var request in new[] { (3, corrupt, true), (4, path, true), (5, path, false) })
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0", id = request.Item1, method = "tools/call",
                @params = new { name = "compago_render_views", arguments = new { step_path = request.Item2, hidden_lines = request.Item3 } },
            }));
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        Check(process.ExitCode == 0, await errors);
        var responses = new List<JsonElement>();
        foreach (var line in (await output).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            using var message = JsonDocument.Parse(line);
            responses.Add(message.RootElement.Clone());
        }
        return responses;
    }

    private static byte[] DecodeResult(JsonElement response, bool hidden)
    {
        var content = response.GetProperty("result").GetProperty("content");
        Check(content[1].GetProperty("type").GetString() == "image", "The tool must return native MCP image content.");
        Check(content[1].GetProperty("mimeType").GetString() == "image/png", "MCP image MIME type.");
        using var info = JsonDocument.Parse(content[0].GetProperty("text").GetString()!);
        CheckLayout(info.RootElement, hidden);
        var bytes = Convert.FromBase64String(content[1].GetProperty("data").GetString()!);
        var file = info.RootElement.GetProperty("image_path").GetString()!;
        Check(bytes.SequenceEqual(File.ReadAllBytes(file)), "MCP image payload must match the saved sheet.");
        var sheet = DecodePng(bytes, 1280, 960);
        foreach (var image in info.RootElement.GetProperty("views").EnumerateArray())
        {
            var pixels = DecodePng(File.ReadAllBytes(image.GetProperty("image_path").GetString()!), 640, 480);
            var panel = GetPanel(sheet, image.GetProperty("y_px").GetInt32() / 480, image.GetProperty("x_px").GetInt32() / 640);
            Check(pixels.SequenceEqual(panel), "The individual PNG and corresponding sheet panel must match.");
            var axes = image.GetProperty("coordinate_axes");
            if (axes.GetProperty("horizontal") is { ValueKind: JsonValueKind.Object } horizontal)
                Check(pixels[395 * 640 + PixelOfNearestTick(horizontal)] < 220
                      && pixels[PixelOfNearestTick(axes.GetProperty("vertical")) * 640 + 91] < 220,
                      "Millimetre ticks must be drawn at the reported calibration.");
        }
        return sheet;
    }

    private static int PixelOfNearestTick(JsonElement ruler)
    {
        var midpoint = ruler.GetProperty("center_mm").GetDouble();
        var step = ruler.GetProperty("tick_mm").GetDouble();
        return (int)Math.Round(ruler.GetProperty("center_px").GetDouble()
            + (Math.Round(midpoint / step) * step - midpoint) * ruler.GetProperty("pixels_per_mm").GetDouble());
    }

    private static void CheckLayout(JsonElement meta, bool hidden)
    {
        Check(meta.GetProperty("projection").GetString() == "first_angle", "Projection convention.");
        Check(meta.GetProperty("hidden_lines").GetBoolean() == hidden, "Hidden lines setting.");
        Check(meta.GetProperty("unit").GetString() == "mm", "STEP measurements are in millimetres.");
        var scale = meta.GetProperty("pixels_per_mm").GetDouble();
        Check(scale > 0, "Shared scale.");
        var bounds = meta.GetProperty("bounds_mm");
        var size = meta.GetProperty("dimensions_mm");
        foreach (var axis in new[] { "x", "y", "z" })
            Check(Math.Abs(bounds.GetProperty("max").GetProperty(axis).GetDouble()
                - bounds.GetProperty("min").GetProperty(axis).GetDouble() - size.GetProperty(axis).GetDouble()) < 1e-9,
                "Overall dimensions must match coordinate extrema.");
        var views = meta.GetProperty("views");
        string[] order = ["right", "front", "isometric", "top"];
        Check(views.GetArrayLength() == order.Length, "Four view descriptors.");
        for (var index = 0; index < order.Length; index++)
        {
            var view = views[index];
            Check(view.GetProperty("name").GetString() == order[index]
                  && view.GetProperty("x_px").GetInt32() == index % 2 * 640
                  && view.GetProperty("y_px").GetInt32() == index / 2 * 480, "First-angle panel placement.");
            var axes = view.GetProperty("coordinate_axes");
            if (order[index] == "isometric")
            {
                Check(axes.GetProperty("isometric_axis_tick_mm").GetDouble() > 0, "Calibrated isometric tick.");
                continue;
            }
            CheckRuler(axes.GetProperty("horizontal"), order[index] == "right" ? "Y" : "X", scale, bounds);
            CheckRuler(axes.GetProperty("vertical"), order[index] == "top" ? "Y" : "Z", -scale, bounds);
        }
    }

    private static void CheckRuler(JsonElement ruler, string axis, double scale, JsonElement bounds)
    {
        Check(ruler.GetProperty("axis").GetString() == axis
              && Math.Abs(ruler.GetProperty("pixels_per_mm").GetDouble() - scale) < 1e-9
              && ruler.GetProperty("tick_mm").GetDouble() > 0, "Ruler orientation, scale and tick interval.");
        var key = axis.ToLowerInvariant();
        var middle = (bounds.GetProperty("min").GetProperty(key).GetDouble()
                      + bounds.GetProperty("max").GetProperty(key).GetDouble()) / 2;
        Check(Math.Abs(middle - ruler.GetProperty("center_mm").GetDouble()) < 1e-9,
            "Rulers must use STEP world coordinates.");
    }

    private static byte[] DecodePng(byte[] png, int width, int height)
    {
        Check(png.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }), "PNG signature.");
        Check(BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)) == width &&
              BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) == height, "PNG dimensions.");
        using var idat = new MemoryStream();
        for (var pos = 8; pos + 12 <= png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(pos));
            if (png.AsSpan(pos + 4, 4).SequenceEqual("IDAT"u8)) idat.Write(png, pos + 8, length);
            pos += length + 12;
        }
        idat.Position = 0;
        using var data = new ZLibStream(idat, CompressionMode.Decompress);
        var pixels = new byte[width * height];
        for (var row = 0; row < height; row++)
        {
            Check(data.ReadByte() == 0, "Expected unfiltered PNG scanline.");
            data.ReadExactly(pixels.AsSpan(row * width, width));
        }
        return pixels;
    }

    private static byte[] GetPanel(byte[] sheet, int row, int column)
    {
        var panel = new byte[640 * 480];
        for (var y = 0; y < 480; y++)
            sheet.AsSpan((row * 480 + y) * 1280 + column * 640, 640).CopyTo(panel.AsSpan(y * 640));
        return panel;
    }

    private static (int Width, int Height) InkSize(byte[] panel)
    {
        var bounds = (Left: 640, Right: 0, Top: 480, Bottom: 0);
        for (var y = 80; y < 389; y++)
            for (var x = 97; x < 547; x++)
                if (panel[y * 640 + x] < 190)
                    bounds = (Math.Min(bounds.Left, x), Math.Max(bounds.Right, x),
                        Math.Min(bounds.Top, y), Math.Max(bounds.Bottom, y));
        Check(bounds.Left < bounds.Right && bounds.Top < bounds.Bottom, "Every sample view must contain geometry.");
        return (bounds.Right - bounds.Left + 1, bounds.Bottom - bounds.Top + 1);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
