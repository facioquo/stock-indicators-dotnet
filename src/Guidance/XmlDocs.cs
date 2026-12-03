using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>The XML documentation file shipped beside one library assembly.</summary>
internal sealed partial class XmlDocs
{
    private readonly Dictionary<string, List<XElement>> _members;

    private XmlDocs(Dictionary<string, List<XElement>> members) => _members = members;

    // Reads the file, or returns null when the package ships none.
    internal static XmlDocs? Load(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        Dictionary<string, List<XElement>> members = new(StringComparer.Ordinal);

        foreach (XElement member in XDocument.Load(path).Descendants("member"))
        {
            if ((string?)member.Attribute("name") is not { } name)
            {
                continue;
            }

            // Methods are keyed without their parameter list, so overloads share a key.
            string key = name.StartsWith("M:", StringComparison.Ordinal) ? MethodKey(name) : name;

            if (!members.TryGetValue(key, out List<XElement>? list))
            {
                members[key] = list = [];
            }

            list.Add(member);
        }

        return new XmlDocs(members);
    }

    // The entry for method, matched by declaring type, name, and parameter names.
    internal XElement? For(MethodInfo method)
    {
        string key = $"M:{method.DeclaringType?.FullName}.{method.Name}";
        string[] names = [.. method.GetParameters().Select(p => p.Name ?? string.Empty)];

        return _members.TryGetValue(key, out List<XElement>? overloads)
            ? overloads.FirstOrDefault(o => o.Elements("param").Select(p => (string?)p.Attribute("name") ?? string.Empty).SequenceEqual(names))
                ?? (overloads.Count == 1 ? overloads[0] : null)
            : null;
    }

    internal IReadOnlyList<XElement> ForMethods(string typeFullName, string name) =>
        _members.TryGetValue($"M:{typeFullName}.{name}", out List<XElement>? overloads) ? overloads : [];

    internal XElement? ForMember(string id) =>
        _members.TryGetValue(id, out List<XElement>? list) ? list[0] : null;

    // The element's text with references and code reduced to their names.
    internal static string Text(XElement? element)
    {
        if (element is null)
        {
            return string.Empty;
        }

        StringBuilder text = new();

        foreach (XNode node in element.Nodes())
        {
            text.Append(node switch {
                XText t => t.Value,
                XElement { Name.LocalName: "c" } c => $"`{c.Value}`",
                XElement { Name.LocalName: "paramref" or "typeparamref" } r => $"`{(string?)r.Attribute("name")}`",
                XElement { Name.LocalName: "see" } s when s.Attribute("langword") is { } word => $"`{word.Value}`",
                XElement { Name.LocalName: "see" or "seealso" } s when s.Attribute("cref") is { } cref => $"`{CrefName(cref.Value)}`",
                XElement e => Text(e),
                _ => string.Empty,
            });
        }

        return Whitespace().Replace(text.ToString(), " ").Trim();
    }

    // "T:FacioQuo.Stock.Indicators.RsiResult" -> "RsiResult"; "M:A.B.C(System.Int32)" -> "C".
    internal static string CrefName(string cref)
    {
        string name = cref.Length > 2 && cref[1] == ':' ? cref[2..] : cref;
        int paren = name.IndexOf('(', StringComparison.Ordinal);
        name = paren >= 0 ? name[..paren] : name;
        return name[(name.LastIndexOf('.') + 1)..].Split('`')[0];
    }

    private static string MethodKey(string name)
    {
        int paren = name.IndexOf('(', StringComparison.Ordinal);
        string key = paren >= 0 ? name[..paren] : name;
        int arity = key.IndexOf("``", StringComparison.Ordinal);
        return arity >= 0 ? key[..arity] : key;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
