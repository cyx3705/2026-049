using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using HistoryVulcan.Core.Commands;

internal sealed class PreviewFailure(string message, string log) : Exception(message)
{
    internal string Log { get; } = log;
}

internal sealed class RenderPipeline
{
    private readonly SourceWorkspace workspace;
    private readonly string package;
    private readonly string engine;
    private readonly string moduleAssembly;
    private readonly string modelBuild;
    private readonly string infrastructureArtifacts;
    private readonly string outputs;
    private readonly string hostRoot = typeof(RenderPipeline).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(item => item.Key == "HistoryVulcanHostRoot").Value!;
    private readonly SemaphoreSlim gate = new(1);
    private string? engineRevision;
    private string? moduleRevision;
    private (string Project, string Source)? partsRevision;

    internal RenderPipeline(SourceWorkspace workspace, string nativeDirectory)
    {
        this.workspace = workspace;
        nativeDirectory = Path.GetFullPath(nativeDirectory);
        if (!File.Exists(Path.Combine(nativeDirectory, "compago_occt.dll")))
            throw new ArgumentException("The native directory does not contain compago_occt.dll.");
        var work = Path.Combine(workspace.Root, "build", "compago", "workbench", "session-" + Guid.NewGuid().ToString("N"));
        package = Path.Combine(work, "package");
        engine = Path.Combine(package, "engine");
        moduleAssembly = Path.Combine(package, "Compago.dll");
        modelBuild = Path.Combine(work, "model-build");
        infrastructureArtifacts = Path.Combine(work, "infrastructure-artifacts");
        outputs = Path.Combine(work, "outputs");
        Directory.CreateDirectory(engine);
        foreach (var path in Directory.EnumerateFiles(nativeDirectory, "*.dll"))
        {
            var name = Path.GetFileName(path);
            if (name != "Compago.Engine.dll")
                File.Copy(path, Path.Combine(engine, name));
        }
    }

    internal Task<Field[]> Parameters(string id, CancellationToken requestAborted) =>
        WithBuild(async (revision, log, token) =>
        {
            var model = ModelCatalog.Resolve(id);
            await BuildModule(revision, log, token);
            await BuildParts(revision, log, token);
            using var session = new PreviewModule(moduleAssembly, package, outputs);
            return ModelCatalog.Fields(model, session.Resolve(model.CommandName), workspace.Root);
        }, requestAborted);

    internal Task<object> Generate(RenderRequest request, CancellationToken requestAborted)
    {
        var model = ModelCatalog.Resolve(request.Model);
        return WithBuild<object>(async (revision, log, token) =>
        {
            var watch = Stopwatch.StartNew();
            await BuildModule(revision, log, token);
            if (engineRevision != revision)
            {
                await Run(["build", workspace.EngineProject, "-c", "Release", "-o", engine, "--nologo",
                    "-p:NuGetAudit=false", "-p:UseArtifactsOutput=true", $"-p:ArtifactsPath={infrastructureArtifacts}"], "编译生成器", log, token);
                engineRevision = revision;
                partsRevision = null;
            }
            var sourceRevision = await BuildParts(revision, log, token);

            var outputId = Guid.NewGuid().ToString("N");
            var folder = Path.Combine(outputs, outputId);
            using var session = new PreviewModule(moduleAssembly, package, folder);
            var command = session.Resolve(model.CommandName);
            var values = PreviewModule.Bind(model, command, request.Values, workspace.Root);
            log.AppendLine($"[{command.Name}]");
            var result = await command.Handler(new CommandContext(command, values, "Compago Workbench", null, token));
            log.AppendLine(result.Message);
            if (!result.Success)
                throw new PreviewFailure(result.Message, log.ToString());
            var data = JsonSerializer.SerializeToElement(result.Data);
            var preview = model.RendersViews ? "views.png" : "preview.stl";
            if (model.RendersViews)
            {
                var image = OutputPath(data, "image_path", folder, log);
                File.Copy(image, Path.Combine(folder, preview));
            }
            else
            {
                var step = Path.Combine(folder, "model.step");
                File.Move(OutputPath(data, "step_path", folder, log), step);
                await Run([Path.Combine(engine, "Compago.Engine.dll"), "--mesh-step", step, Path.Combine(folder, preview)],
                    "生成三维网格", log, token);
            }
            var report = data.TryGetProperty("specification", out var detail) ? detail : data;
            await File.WriteAllTextAsync(Path.Combine(folder, "report.json"), report.GetRawText(), token);
            return new { id = outputId, revision = revision + ":" + sourceRevision, preview, durationMs = watch.ElapsedMilliseconds, log = log.ToString() };
        }, requestAborted, model.PreviewTimeoutMinutes);
    }

    private static string OutputPath(JsonElement data, string key, string folder, StringBuilder log)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(key, out var field)
            || field.ValueKind != JsonValueKind.String || field.GetString() is not { } path
            || !Path.IsPathFullyQualified(path) || !File.Exists(path))
            throw new PreviewFailure("当前参数没有生成可预览的文件。", log.ToString());
        var relative = Path.GetRelativePath(folder, path);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new PreviewFailure("预览输出不在本次生成目录内。", log.ToString());
        return path;
    }

    private async Task BuildModule(string revision, StringBuilder log, CancellationToken token)
    {
        if (moduleRevision == revision)
            return;
        await Run(["build", workspace.ModuleProject, "-c", "Release", "-o", package, "--nologo",
            "-p:NuGetAudit=false", "-p:UseArtifactsOutput=true", $"-p:ArtifactsPath={infrastructureArtifacts}",
            $"-p:HistoryVulcanHostRoot={hostRoot}"], "编译指令定义", log, token);
        moduleRevision = revision;
        partsRevision = null;
    }

    private async Task<string> BuildParts(string projectRevision, StringBuilder log, CancellationToken token)
    {
        var source = workspace.ReadParts();
        if (partsRevision == (projectRevision, source.Version))
            return source.Version;

        var snapshot = Path.Combine(modelBuild, source.Version);
        foreach (var file in source.Files)
        {
            var path = Path.Combine(snapshot, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, file.Bytes, token);
        }
        await Run(["build", workspace.PartsProject, "-c", "Release", "-o", modelBuild, "--nologo",
            "-p:NuGetAudit=false", "-p:UseArtifactsOutput=true", $"-p:ArtifactsPath={Path.Combine(modelBuild, "artifacts")}",
            $"-p:CompagoPartsSource={snapshot}", $"-p:CompagoHexNutSource={Path.Combine(snapshot, "HexNut.cs")}"],
            "编译零件模型", log, token);

        foreach (var assembly in new[] { "Compago.Parts.dll", "Compago.HexNut.Model.dll" })
        {
            var compiled = Path.Combine(modelBuild, assembly);
            var bytes = await File.ReadAllBytesAsync(compiled, token);
            foreach (var directory in new[] { package, engine })
            {
                var destination = Path.Combine(directory, assembly);
                if (!File.Exists(destination) || !File.ReadAllBytes(destination).AsSpan().SequenceEqual(bytes))
                    File.Copy(compiled, destination, overwrite: true);
            }
        }
        partsRevision = (projectRevision, source.Version);
        return source.Version;
    }

    private async Task<T> WithBuild<T>(Func<string, StringBuilder, CancellationToken, Task<T>> action,
        CancellationToken requestAborted, int timeoutMinutes = 3)
    {
        await gate.WaitAsync(requestAborted);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
        deadline.CancelAfter(TimeSpan.FromMinutes(timeoutMinutes));
        var log = new StringBuilder();
        try
        {
            return await action(workspace.ProjectRevision(), log, deadline.Token);
        }
        catch (OperationCanceledException) when (!requestAborted.IsCancellationRequested)
        {
            throw new PreviewFailure($"预览超过 {timeoutMinutes} 分钟。", log.ToString());
        }
        finally
        {
            gate.Release();
        }
    }

    internal IResult Output(Guid id, string file)
    {
        var folder = Path.Combine(outputs, id.ToString("N"));
        var path = file switch
        {
            "model.step" or "report.json" or "preview.stl" or "views.png" => Path.Combine(folder, file),
            _ => null,
        };
        if (path is null || !File.Exists(path))
            return Results.NotFound();
        return file switch
        {
            "model.step" => Results.File(path, "application/step", "compago-preview.step"),
            "report.json" => Results.File(path, "application/json"),
            "views.png" => Results.File(path, "image/png"),
            _ => Results.File(path, "model/stl"),
        };
    }

    private async Task Run(string[] args, string stage, StringBuilder log, CancellationToken token)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workspace.Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.Environment["PATH"] = engine + Path.PathSeparator + start.Environment["PATH"];
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        log.AppendLine($"[{stage}]");
        using var child = Process.Start(start) ?? throw new PreviewFailure("无法启动 dotnet。", log.ToString());
        var output = child.StandardOutput.ReadToEndAsync();
        var errors = child.StandardError.ReadToEndAsync();
        try
        {
            await child.WaitForExitAsync(token);
        }
        catch (OperationCanceledException)
        {
            if (!child.HasExited)
                child.Kill(entireProcessTree: true);
            throw;
        }
        log.AppendLine(await output).AppendLine(await errors);
        if (child.ExitCode != 0)
            throw new PreviewFailure($"{stage}失败。", log.ToString());
    }
}
