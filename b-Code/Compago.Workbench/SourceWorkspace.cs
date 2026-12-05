using System.Security.Cryptography;
using System.Text;

internal sealed record SourceDocument(string Name, string Content, string Version);
internal sealed record PartSource(string Path, byte[] Bytes);
internal sealed record PartSnapshot(string Version, PartSource[] Files);
internal enum SaveStatus { Saved, Conflict, Missing }

internal sealed class SourceWorkspace
{
    private readonly string source;
    private readonly string modelLibrary;
    private readonly string managed;
    private readonly string module;
    private readonly object editLock = new();

    internal string Root { get; }
    internal string EngineProject { get; }
    internal string ModuleProject { get; }
    internal string PartsProject { get; }

    internal SourceWorkspace(string root)
    {
        Root = Path.GetFullPath(root);
        managed = Path.Combine(Root, "b-Code", "Compago.Engine", "managed");
        module = Path.Combine(Root, "b-Code", "Compago");
        source = Path.Combine(module, "Commands");
        modelLibrary = Path.Combine(Root, "z-零件库");
        EngineProject = Path.Combine(managed, "Compago.Engine.csproj");
        ModuleProject = Path.Combine(module, "Compago.csproj");
        PartsProject = Path.Combine(Root, "b-Code", "Compago.Parts", "Compago.Parts.csproj");
        if (!File.Exists(EngineProject) || !File.Exists(ModuleProject) || !File.Exists(PartsProject)
            || !Directory.Exists(source) || !Directory.Exists(modelLibrary))
            throw new ArgumentException("工作区缺少 Compago 工程或零件库。");
    }

    internal string Revision() => ProjectRevision() + ":" + ReadParts().Version;

    internal string ProjectRevision()
    {
        var modelApi = Path.Combine(Root, "b-Code", "Compago.ModelApi");
        var reports = Path.Combine(managed, "PartReports");
        var inputs = new[] { managed, reports, module, source, modelApi }.SelectMany(directory => Directory.EnumerateFiles(directory))
            .Where(path => Path.GetExtension(path) is ".cs" or ".json" or ".csproj" or ".props")
            .Append(PartsProject)
            .Append(Path.Combine(Root, "b-Code", "Compago.HexNut.Model", "Compago.HexNut.Model.csproj"))
            .Append(Path.Combine(Root, "Directory.Build.props")).Append(Path.Combine(Root, "Directory.Build.user.props"));
        var stamps = inputs.Order(StringComparer.Ordinal).Select(path =>
        {
            var file = new FileInfo(path);
            return file.Exists ? $"{path}:{file.LastWriteTimeUtc.Ticks}:{file.Length}" : path;
        });
        return Hash(Encoding.UTF8.GetBytes(string.Join('\n', stamps)));
    }

    internal PartSnapshot ReadParts()
    {
        lock (editLock)
        {
            var files = Directory.EnumerateFiles(modelLibrary, "*.cs")
                .Concat(Directory.EnumerateFiles(Path.Combine(modelLibrary, "规格"))
                    .Where(path => Path.GetExtension(path) is ".cs" or ".json"))
                .Order(StringComparer.Ordinal).Select(path =>
                    new PartSource(Path.GetRelativePath(modelLibrary, path), File.ReadAllBytes(path)))
                .ToArray();
            var revisions = files.Select(file => file.Path + ":" + Hash(file.Bytes));
            return new(Hash(Encoding.UTF8.GetBytes(string.Join('\n', revisions))), files);
        }
    }

    internal SourceDocument? Read(string name)
    {
        if (Find(name) is not { } file)
            return null;
        var bytes = File.ReadAllBytes(file.FullName);
        return Document(file.Name, bytes);
    }

    internal (SaveStatus Status, SourceDocument? Document) Save(string name, SourceEdit edit)
    {
        lock (editLock)
        {
            if (Find(name) is not { } file)
                return (SaveStatus.Missing, null);
            var previous = File.ReadAllBytes(file.FullName);
            var document = Document(file.Name, previous);
            if (document.Version != edit.Version)
                return (SaveStatus.Conflict, null);

            var content = edit.Content!.Replace("\r\n", "\n", StringComparison.Ordinal);
            if (document.Content.Contains("\r\n", StringComparison.Ordinal))
                content = content.Replace("\n", "\r\n", StringComparison.Ordinal);
            if (content == document.Content)
                return (SaveStatus.Saved, document);

            var temporary = Path.Combine(file.DirectoryName!, $".compago-workbench-{Guid.NewGuid():N}.tmp");
            try
            {
                var bom = previous.AsSpan().StartsWith(Encoding.UTF8.Preamble);
                File.WriteAllText(temporary, content, new UTF8Encoding(bom));
                if (Hash(File.ReadAllBytes(file.FullName)) != edit.Version)
                    return (SaveStatus.Conflict, null);
                File.Move(temporary, file.FullName, overwrite: true);
                return (SaveStatus.Saved, Read(file.Name));
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }

    private FileInfo? Find(string name)
    {
        var model = ModelCatalog.All.FirstOrDefault(item => item.Source == name);
        if (model is null)
            return null;
        var directory = model.RendersViews ? source : modelLibrary;
        if (!Directory.Exists(directory)
            || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
            return null;
        var file = new FileInfo(Path.Combine(directory, name));
        return file.Exists && (file.Attributes & FileAttributes.ReparsePoint) == 0 ? file : null;
    }

    private static SourceDocument Document(string name, byte[] bytes)
    {
        var span = bytes.AsSpan();
        if (span.StartsWith(Encoding.UTF8.Preamble))
            span = span[Encoding.UTF8.Preamble.Length..];
        return new(name, Encoding.UTF8.GetString(span), Hash(bytes));
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
