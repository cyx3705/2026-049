var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot"),
});
var root = builder.Configuration["workspace"] ?? throw new ArgumentException("Specify --workspace <Compago root>.");
var native = builder.Configuration["native"] ?? throw new ArgumentException("Specify --native <OCCT runtime directory>.");
var port = builder.Configuration.GetValue("port", 8765);
if (port is < 1024 or > 65535)
    throw new ArgumentOutOfRangeException(nameof(port));
builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 2 * 1024 * 1024);

var workspace = new SourceWorkspace(root);
var pipeline = new RenderPipeline(workspace, native);
var app = builder.Build();
app.UseDefaultFiles();
app.Use(async (context, next) =>
{
    if (context.Request.Host.Host is not ("127.0.0.1" or "localhost"))
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }
    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)
        && context.Request.Headers["X-Compago-Workbench"] != "1")
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.ContentSecurityPolicy =
        "default-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";
    await next(context);
});
app.UseStaticFiles();

app.MapGet("/api/catalog", () => ModelCatalog.All);
app.MapGet("/api/state", () => new { revision = workspace.Revision() });
app.MapGet("/api/source/{name}", (string name) =>
    workspace.Read(name) is { } document ? Results.Ok(document) : Results.NotFound());
app.MapPut("/api/source/{name}", (string name, SourceEdit edit) =>
{
    if (edit.Content is null || string.IsNullOrEmpty(edit.Version))
        return Results.BadRequest(new { error = "缺少源文件内容或版本。" });
    var result = workspace.Save(name, edit);
    return result.Status switch
    {
        SaveStatus.Saved => Results.Ok(result.Document),
        SaveStatus.Conflict => Results.Conflict(new { error = "文件已在外部编辑器中变更。请先重新打开文件，再合并本地修改。" }),
        _ => Results.NotFound(),
    };
});
app.MapGet("/api/parameters/{id}", (string id, HttpContext context) =>
    Preview(() => pipeline.Parameters(id, context.RequestAborted)));
app.MapPost("/api/generate", (RenderRequest request, HttpContext context) =>
    Preview(() => pipeline.Generate(request, context.RequestAborted)));
app.MapGet("/api/output/{id}/{file}", (Guid id, string file) => pipeline.Output(id, file));
app.Run();

static async Task<IResult> Preview<T>(Func<Task<T>> action)
{
    try
    {
        return Results.Ok(await action());
    }
    catch (ArgumentException error)
    {
        return Results.BadRequest(new { error = error.Message });
    }
    catch (PreviewFailure error)
    {
        return Results.UnprocessableEntity(new { error = error.Message, log = error.Log });
    }
}

internal sealed record SourceEdit(string? Content, string? Version);
internal sealed record RenderRequest(string Model, Dictionary<string, string>? Values);
