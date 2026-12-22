namespace IRacingStudio.Core.Session;

/// <summary>
/// Parses the iRacing session-info YAML subset, including non-standard ';' comments.
/// </summary>
public static class SessionYamlParser
{
    public static YamlNode Parse(string yaml)
    {
        var lines = Preprocess(yaml);
        var index = 0;
        var root = ParseMap(lines, ref index, -1);
        return root;
    }

    private static List<(int Indent, string Text)> Preprocess(string yaml)
    {
        var result = new List<(int, string)>();
        using var reader = new StringReader(yaml.Replace("\r\n", "\n"));
        while (reader.ReadLine() is { } raw)
        {
            var stripped = StripComment(raw);
            if (string.IsNullOrWhiteSpace(stripped))
            {
                continue;
            }

            var indent = 0;
            while (indent < stripped.Length && stripped[indent] == ' ')
            {
                indent++;
            }

            result.Add((indent, stripped[indent..].TrimEnd()));
        }

        return result;
    }

    private static string StripComment(string line)
    {
        var inQuote = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                inQuote = !inQuote;
            }
            else if (!inQuote && c == ';')
            {
                return line[..i];
            }
        }

        return line;
    }

    private static YamlNode ParseMap(List<(int Indent, string Text)> lines, ref int index, int parentIndent)
    {
        var map = new Dictionary<string, YamlNode>(StringComparer.Ordinal);
        while (index < lines.Count)
        {
            var (indent, text) = lines[index];
            if (indent <= parentIndent)
            {
                break;
            }

            if (IsListItem(text))
            {
                break;
            }

            var colon = FindKeyColon(text);
            if (colon < 0)
            {
                index++;
                continue;
            }

            var key = text[..colon].Trim();
            var rest = text[(colon + 1)..].Trim();
            index++;

            if (rest.Length > 0)
            {
                map[key] = new YamlNode { Scalar = Unquote(rest) };
                continue;
            }

            if (index < lines.Count && IsChildOf(lines[index], indent))
            {
                var childText = lines[index].Text;
                if (childText.StartsWith("- ", StringComparison.Ordinal) || childText == "-")
                {
                    map[key] = ParseList(lines, ref index, indent);
                }
                else
                {
                    map[key] = ParseMap(lines, ref index, indent);
                }
            }
            else
            {
                map[key] = new YamlNode { Scalar = "" };
            }
        }

        return new YamlNode { Map = map };
    }

    private static YamlNode ParseList(List<(int Indent, string Text)> lines, ref int index, int parentIndent)
    {
        var list = new List<YamlNode>();
        while (index < lines.Count)
        {
            var (indent, text) = lines[index];
            // iRacing often writes list markers at the same indent as the parent key.
            if (indent < parentIndent)
            {
                break;
            }

            if (!IsListItem(text))
            {
                break;
            }

            var itemText = text == "-" ? "" : text[2..].Trim();
            index++;

            if (itemText.Length == 0)
            {
                if (index < lines.Count && lines[index].Indent > indent)
                {
                    list.Add(ParseMap(lines, ref index, indent));
                }
                else
                {
                    list.Add(new YamlNode { Scalar = "" });
                }

                continue;
            }

            var colon = FindKeyColon(itemText);
            if (colon < 0)
            {
                list.Add(new YamlNode { Scalar = Unquote(itemText) });
                continue;
            }

            var map = new Dictionary<string, YamlNode>(StringComparer.Ordinal);
            var key = itemText[..colon].Trim();
            var rest = itemText[(colon + 1)..].Trim();
            if (rest.Length > 0)
            {
                map[key] = new YamlNode { Scalar = Unquote(rest) };
            }
            else if (index < lines.Count && lines[index].Indent > indent)
            {
                map[key] = lines[index].Text.StartsWith("- ", StringComparison.Ordinal)
                    ? ParseList(lines, ref index, indent)
                    : ParseMap(lines, ref index, indent);
            }
            else
            {
                map[key] = new YamlNode { Scalar = "" };
            }

            if (index < lines.Count && lines[index].Indent > indent &&
                !lines[index].Text.StartsWith("- ", StringComparison.Ordinal))
            {
                var nested = ParseMap(lines, ref index, indent);
                if (nested.Map != null)
                {
                    foreach (var pair in nested.Map)
                    {
                        map[pair.Key] = pair.Value;
                    }
                }
            }

            list.Add(new YamlNode { Map = map });
        }

        return new YamlNode { List = list };
    }

    private static bool IsListItem(string text) =>
        text.StartsWith("- ", StringComparison.Ordinal) || text == "-";

    private static bool IsChildOf((int Indent, string Text) line, int parentIndent) =>
        line.Indent > parentIndent || (line.Indent == parentIndent && IsListItem(line.Text));

    private static int FindKeyColon(string text)
    {
        var inQuote = false;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '"')
            {
                inQuote = !inQuote;
            }
            else if (!inQuote && text[i] == ':')
            {
                return i;
            }
        }

        return -1;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
        {
            return value[1..^1];
        }

        return value;
    }
}
