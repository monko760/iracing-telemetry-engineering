namespace IRacingStudio.Core.Session;

public sealed class YamlNode
{
    public string? Scalar { get; init; }
    public Dictionary<string, YamlNode>? Map { get; init; }
    public List<YamlNode>? List { get; init; }

    public bool IsMap => Map != null;
    public bool IsList => List != null;

    public YamlNode? this[string key] =>
        Map != null && Map.TryGetValue(key, out var value) ? value : null;

    public string? GetScalar(string key) => this[key]?.Scalar;

    public YamlNode? GetPath(params string[] path)
    {
        YamlNode? current = this;
        foreach (var part in path)
        {
            current = current?[part];
            if (current == null)
            {
                return null;
            }
        }

        return current;
    }

    public string? GetPathScalar(params string[] path) => GetPath(path)?.Scalar;

    public Dictionary<string, string> Flatten(string prefix = "")
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        FlattenInto(prefix, result);
        return result;
    }

    private void FlattenInto(string prefix, Dictionary<string, string> result)
    {
        if (Scalar != null && Map == null && List == null)
        {
            if (!string.IsNullOrEmpty(prefix))
            {
                result[prefix] = Scalar;
            }

            return;
        }

        if (Map != null)
        {
            foreach (var (key, value) in Map)
            {
                var next = string.IsNullOrEmpty(prefix) ? key : $"{prefix}.{key}";
                value.FlattenInto(next, result);
            }
        }

        if (List != null)
        {
            for (var i = 0; i < List.Count; i++)
            {
                List[i].FlattenInto($"{prefix}[{i}]", result);
            }
        }
    }
}
