using System.Globalization;
using System.Runtime.Loader;
using HistoryVulcan.Core.Commands;
using HistoryVulcan.Core.Logging;
using HistoryVulcan.Core.Modules;

internal sealed class PreviewModule : IModuleContext, ICommandRegistrar, IDisposable
{
    private readonly AssemblyLoadContext loader = new(name: null, isCollectible: true);
    private readonly Dictionary<string, CommandDescriptor> commands = new(StringComparer.Ordinal);

    internal PreviewModule(string assemblyPath, string package, string data)
    {
        Environment = new PreviewEnvironment(package, data);
        loader.Resolving += (context, name) =>
        {
            if (name.Name is not ("Compago.Parts" or "Compago.HexNut.Model" or "Compago.ModelApi"))
                return null;
            using var dependency = File.OpenRead(Path.Combine(package, name.Name + ".dll"));
            return context.LoadFromStream(dependency);
        };
        try
        {
            using var file = File.OpenRead(assemblyPath);
            var type = loader.LoadFromStream(file).GetType("Compago.CompagoModule", throwOnError: true)!;
            ((IModuleContextAware)Activator.CreateInstance(type)!).Attach(this);
        }
        catch
        {
            loader.Unload();
            throw;
        }
    }

    internal CommandDescriptor Resolve(string id) =>
        commands.GetValueOrDefault(id) ?? throw new ArgumentException("当前代码中未注册该指令。");

    public IModuleEnvironment Environment { get; }
    public void RegisterCommands(Action<ICommandRegistrar> register) => register(this);
    void ICommandRegistrar.Register(CommandDescriptor command) => commands.Add(command.Name, command);
    public void Dispose() => loader.Unload();

    // The stand-alone workbench invokes registered handlers against its own output directory.
    public ICommandBus Bus => throw new NotSupportedException();
    public IModuleLog Log => throw new NotSupportedException();
    public IDisposable RegisterFrontend(IFrontend frontend) => throw new NotSupportedException();
    public IDisposable Subscribe(string topic, Action<BusEvent> handler) => throw new NotSupportedException();
    public void Publish(string topic, object? payload) => throw new NotSupportedException();

    internal static Dictionary<string, string> Bind(ModelPreset model, CommandDescriptor command, Dictionary<string, string>? submitted,
        string root)
    {
        if (submitted is null or { Count: 0 })
        {
            var fields = ModelCatalog.Fields(model, command, root);
            var mode = fields.FirstOrDefault(field => field.Id == "mode")?.Value;
            submitted = fields.Where(field => field.Mode is null || field.Mode == mode)
                .ToDictionary(field => field.Id, field => field.Value, StringComparer.Ordinal);
        }

        if (model.FixedType is { } fixedType)
            submitted = new Dictionary<string, string>(submitted, StringComparer.OrdinalIgnoreCase) { ["type"] = fixedType };
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, raw) in submitted)
        {
            var parameter = command.Parameters.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"未知参数 {name}。");
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            var value = raw.Trim();
            if (value.Length > 4096 || value.Any(char.IsControl))
                throw new ArgumentException($"{name} 的输入无效。");
            if (parameter.AllowedValues is { Length: > 0 } allowed
                && !allowed.Contains(value, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"{name} 的选项无效。");
            var valid = parameter.Type switch
            {
                ParamType.Int => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
                ParamType.Double => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                    && double.IsFinite(number),
                ParamType.Bool => bool.TryParse(value, out _),
                _ => true,
            };
            if (!valid)
                throw new ArgumentException($"{name} 的参数类型无效。");
            values[parameter.Name] = value;
        }

        foreach (var parameter in command.Parameters)
            if (parameter.Required && parameter.Default is null && !values.ContainsKey(parameter.Name))
                throw new ArgumentException($"缺少参数 {parameter.Name}。");
        return values;
    }

    private sealed record PreviewEnvironment(string PackageDirectory, string DataDirectory) : IModuleEnvironment
    {
        public string ModuleName => "Compago";
        public HostRunMode RunMode => HostRunMode.Probe;
        public string HostVersion => typeof(IModuleContext).Assembly.GetName().Version!.ToString();
    }
}
