using System.Globalization;
using System.Security.Cryptography;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Modules;

namespace Compago;

internal static class ExportReadCommand
{
    internal const string Name = CompagoIdentity.Domain + ".export.read";
    internal const int ChunkBytes = 512 * 1024;

    internal static CommandDescriptor Create(IModuleEnvironment environment) => new()
    {
        Name = Name,
        CommandClass = "export",
        Summary = "分块读取 Compago 已生成的 STEP 文件",
        Example = Name + " file=shaft-0123456789abcdef0123456789abcdef.step offset=0",
        Readonly = true,
        Parameters =
        [
            new() { Name = "file", Required = true, Description = "生成回执 step_path 中的文件名" },
            new() { Name = "offset", Default = "0", Description = "本块起始字节偏移，默认 0" },
        ],
        Handler = input => ReadAsync(environment.DataDirectory, input.RequireString("file"),
            input.GetString("offset") ?? "0", input.Cancellation),
    };

    internal static async Task<CommandResult> ReadAsync(string dataDirectory, string file, string offsetText,
        CancellationToken cancellation)
    {
        if (!IsPublishedStepName(file))
            return CommandResult.Fail("只能读取生成回执中的 STEP 文件名。");
        if (!long.TryParse(offsetText, NumberStyles.None, CultureInfo.InvariantCulture, out var offset))
            return CommandResult.Fail("offset 必须为非负字节偏移。");

        var exports = Path.Combine(dataDirectory, "exports");
        var path = Path.Combine(exports, file);
        try
        {
            if (File.GetAttributes(exports).HasFlag(FileAttributes.ReparsePoint)
                || (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                return CommandResult.Fail("STEP 导出文件必须位于 Compago 导出目录内，且为普通文件。");

            await using var stream = File.OpenRead(path);
            var length = stream.Length;
            if (offset >= length)
                return CommandResult.Fail("offset 超出 STEP 文件范围。");

            var sha256 = offset == 0
                ? Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellation).ConfigureAwait(false))
                : null;
            stream.Position = offset;
            var bytes = new byte[(int)Math.Min(ChunkBytes, length - offset)];
            await stream.ReadExactlyAsync(bytes, cancellation).ConfigureAwait(false);
            return CommandResult.Ok("已读取 STEP 文件块", new { offset, length, bytes, sha256 });
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return CommandResult.Fail("Compago 导出目录中找不到该 STEP 文件。");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return CommandResult.Fail($"Compago 读取 STEP 失败：{error.Message}");
        }
    }

    private static bool IsPublishedStepName(string name)
        // StepExport publishes <stem>-<32 hex digits>.step. The temporary files have no such stem.
        => name.Length > 38 && name.EndsWith(".step", StringComparison.OrdinalIgnoreCase)
            && name[0] != '.' && name[^38] == '-'
            && Guid.TryParseExact(name.AsSpan(name.Length - 37, 32), "N", out _)
            && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' or '+');
}
