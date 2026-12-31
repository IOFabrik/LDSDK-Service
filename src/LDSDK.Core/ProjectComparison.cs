using System.Xml;
using System.Xml.Linq;

namespace LDSDK.Core;

// Compares the exploded input of a rebuild with the exploded export of the new ACD.
internal static class ProjectComparison
{
    private const string Content = "RSLogix5000Content";
    private const string Main = Content + "/RSLogix5000Content.xml";
    private static readonly string[] SafetyState =
        ["SafetyLocked", "SafetySignature", "SafetyLockPassword", "SafetyUnlockPassword"];

    internal static SortedDictionary<string, FileDigest> Inventory(string root) => new(
        Directory.EnumerateFiles(Path.Combine(root, Content), "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(root, path).Replace('\\', '/'), GenerationPipeline.HashFile),
        StringComparer.Ordinal);

    // Differences are files whose readable content changed. Unchecked names
    // content that the SDK re-encodes or drops, so a comparison proves nothing.
    internal static (List<string> Differences, List<string> Unchecked) Compare(
        string input, SortedDictionary<string, FileDigest> before, string output, SortedDictionary<string, FileDigest> after)
    {
        List<string> differences = [], notChecked = [];
        if (HasSafetyState(Path.Combine(input, Main))) notChecked.Add("safetyLock");
        foreach (var path in before.Keys.Union(after.Keys).Order(StringComparer.Ordinal))
        {
            if (before.TryGetValue(path, out var left) && after.TryGetValue(path, out var right))
            {
                if (left == right) continue;
                if (path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                    && SameReadableContent(Path.Combine(input, path), Path.Combine(output, path), out var encoded))
                {
                    if (encoded) notChecked.Add(path);
                    continue;
                }
            }
            differences.Add(path);
        }
        return (differences, notChecked);
    }

    private static bool SameReadableContent(string left, string right, out bool encoded)
    {
        var (a, hidden) = Readable(left);
        var (b, otherHidden) = Readable(right);
        encoded = hidden != otherHidden;
        return XNode.DeepEquals(a, b);
    }

    private static (XDocument Document, string Encoded) Readable(string path)
    {
        var document = XDocument.Load(path, LoadOptions.PreserveWhitespace);
        document.Root?.Element("Controller")?.Attribute("ProjectCreationDate")?.Remove(); // New for every ACD.
        foreach (var name in SafetyState)
            document.Root?.Element("Controller")?.Element("SafetyInfo")?.Attribute(name)?.Remove();
        var text = document.Descendants("EncodedData").SelectMany(element => element.Nodes().OfType<XText>()).ToList();
        var encoded = string.Concat(text.Select(node => node.Value));
        text.ForEach(node => node.Remove());
        return (document, encoded);
    }

    private static bool HasSafetyState(string main)
    {
        var safety = XDocument.Load(main).Root?.Element("Controller")?.Element("SafetyInfo");
        return safety != null && ((string?)safety.Attribute("SafetyLocked") == "true"
            || SafetyState.Skip(1).Any(name => !string.IsNullOrEmpty((string?)safety.Attribute(name))));
    }
}
