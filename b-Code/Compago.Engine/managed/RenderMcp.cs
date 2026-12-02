using System.ComponentModel;
using System.Text.Json;

namespace Compago;

internal static class RenderMcp
{
    private const string Tool = "compago_render_views";
    private const string CurrentProtocol = "2025-11-25";
    private static readonly string[] Protocols = ["2024-11-05", "2025-03-26", "2025-06-18", CurrentProtocol];

    internal static async Task RunAsync(TextReader reader, TextWriter writer)
    {
        while (await reader.ReadLineAsync() is string line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            object? response;
            try
            {
                using var request = JsonDocument.Parse(line);
                response = await DispatchAsync(request.RootElement);
            }
            catch (JsonException)
            {
                response = Error(null, -32700, "Invalid JSON.");
            }
            if (response is null) continue;
            await writer.WriteLineAsync(JsonSerializer.Serialize(response));
            await writer.FlushAsync();
        }
    }

    private static async Task<object?> DispatchAsync(JsonElement request)
    {
        if (request.ValueKind != JsonValueKind.Object) return Error(null, -32600, "Invalid request.");
        JsonElement? id = request.TryGetProperty("id", out var idValue) ? idValue.Clone() : null;
        if (id is { ValueKind: not (JsonValueKind.String or JsonValueKind.Number) })
            return Error(null, -32600, "Invalid request ID.");
        if (StringProperty(request, "jsonrpc") != "2.0" || StringProperty(request, "method") is not { } method)
            return Error(id, -32600, "Invalid request.");
        if (id is null) return null;

        request.TryGetProperty("params", out var parameters);
        object result;
        switch (method)
        {
            case "initialize":
                var requestedProtocol = StringProperty(parameters, "protocolVersion");
                result = new
                {
                    protocolVersion = Protocols.Contains(requestedProtocol) ? requestedProtocol : CurrentProtocol,
                    capabilities = new { tools = new { listChanged = false } },
                    serverInfo = new { name = "compago-renderer", version = "1.0.0" },
                };
                break;
            case "ping":
                result = new { };
                break;
            case "tools/list":
                result = new
                {
                    tools = new[]
                    {
                        new
                        {
                            name = Tool, description = "Render four views of a local STEP model with millimetre rulers and return exact overall dimensions.",
                            inputSchema = new
                            {
                                type = "object",
                                properties = new
                                {
                                    step_path = new { type = "string", description = "Absolute path to the local .step or .stp file." },
                                    hidden_lines = new { type = "boolean", @default = true, description = "Show dashed hidden edges in the orthographic views." },
                                },
                                required = new[] { "step_path" },
                                additionalProperties = false,
                            },
                        },
                    },
                };
                break;
            case "tools/call":
                if (StringProperty(parameters, "name") != Tool)
                    return Error(id, -32602, "Unknown Compago tool.");
                parameters.TryGetProperty("arguments", out var arguments);
                result = await CallAsync(arguments);
                break;
            default:
                return Error(id, -32601, "Method not found.");
        }
        return new { jsonrpc = "2.0", id, result };
    }

    private static async Task<object> CallAsync(JsonElement arguments)
    {
        if (StringProperty(arguments, "step_path") is not { } requestedPath)
            return ToolError("step_path is required.");
        if (arguments.EnumerateObject().Any(property => property.Name is not ("step_path" or "hidden_lines")))
            return ToolError("The supported arguments are step_path and hidden_lines.");
        var hidden = true;
        if (arguments.TryGetProperty("hidden_lines", out var hiddenValue))
        {
            if (hiddenValue.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return ToolError("hidden_lines must be a boolean.");
            hidden = hiddenValue.GetBoolean();
        }

        string? directory = null;
        var keep = false;
        try
        {
            var input = RenderViews.ResolveStep(requestedPath);
            if (!EngineWorker.Available(AppContext.BaseDirectory))
                return ToolError("The Compago OCCT engine is missing.");
            directory = Directory.CreateTempSubdirectory("Compago-views-").FullName;
            var (exitCode, error) = await EngineWorker.RunAsync(AppContext.BaseDirectory,
                [RenderViews.Command, input, directory, hidden.ToString()], CancellationToken.None);
            if (exitCode != 0) return ToolError(error);
            var image = await File.ReadAllBytesAsync(Path.Combine(directory, RenderViews.Sheet));
            var report = await RenderViews.ReadReportAsync(directory);
            var metadata = JsonSerializer.Serialize(RenderViews.Result(directory, hidden, report));
            keep = true;
            return new
            {
                content = new object[]
                {
                    new { type = "text", text = metadata },
                    new { type = "image", mimeType = "image/png", data = Convert.ToBase64String(image) },
                },
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                                      or Win32Exception or InvalidOperationException or JsonException)
        {
            return ToolError(error.Message);
        }
        finally
        {
            if (!keep && directory is not null) RenderViews.DeleteStaged(directory);
        }
    }

    private static string? StringProperty(JsonElement obj, string key) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static object Error(JsonElement? id, int code, string message) =>
        new { jsonrpc = "2.0", id, error = new { code, message } };

    private static object ToolError(string text) => new { isError = true, content = new[] { new { type = "text", text } } };
}
