namespace Compago;

internal static class StepWriter
{
    internal static void Write(Definition root, string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        using var doc = new StepDocument();
        var definitions = new Dictionary<Definition, int>();
        WriteDefinition(root);
        Native.Check(Native.Write(doc, path));

        int WriteDefinition(Definition definition)
        {
            if (definitions.TryGetValue(definition, out int prior))
                return prior;

            int id = Native.Check(definition is Part part
                ? Native.DefinePart(doc, part.Name, part.Shape)
                : Native.DefineAssembly(doc, definition.Name, 0));
            definitions.Add(definition, id);
            if (definition is Assembly assembly)
            {
                foreach (var instance in assembly.Components)
                {
                    var position = instance.Local;
                    Native.Check(Native.Insert(doc, id, WriteDefinition(instance.Definition),
                        position.X, position.Y, position.Z, position.RotationZ));
                }
            }
            return id;
        }
    }
}
