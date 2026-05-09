using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Microsoft.Agents.AI.Prompting;

public sealed class Prompt
{
    private static readonly HashSet<string> s_knownModelIds =
        new(Models.All.Select(m => m.Id), StringComparer.Ordinal);

    private static readonly Regex s_varRegex =
        new(@"\{([a-z][a-z0-9_]*)\}", RegexOptions.Compiled);

    private readonly Assembly _asm;
    private readonly string _resPrefix;
    private readonly SectionStyle _style;
    private readonly List<SectionFile> _files;

    public Prompt(string persona, SectionStyle style = SectionStyle.XmlTag, Assembly? assembly = null)
    {
        _asm = assembly ?? Assembly.GetCallingAssembly();
        _style = style;
        _resPrefix = $"{_asm.GetName().Name}.Prompts.{persona.Replace('/', '.')}.";
        _files = LoadFiles();
        ValidateOverrides();
    }

    public string Build(ModelProfile model, IReadOnlyDictionary<string, string>? variables = null)
    {
        var picked = _files
            .GroupBy(f => f.Order)
            .Select(g => g.FirstOrDefault(f => f.ModelId == model.Id)
                      ?? g.First(f => f.ModelId is null))
            .OrderBy(f => f.Order)
            .ToList();

        var sb = new StringBuilder();
        var allKeysUsed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in picked)
        {
            var body = ReadResource(file.Resource);
            body = ApplyVariables(body, variables, allKeysUsed);

            AppendSection(sb, file.SectionName, body.TrimEnd());
            sb.AppendLine();
        }

        if (variables is not null)
        {
            var unused = variables.Keys.Where(k => !allKeysUsed.Contains(k)).ToList();
            if (unused.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Variables supplied but never referenced in prompt: {string.Join(", ", unused)}.");
            }
        }

        return sb.ToString().TrimEnd();
    }

    public IReadOnlyDictionary<string, string> UsedFor(ModelProfile model)
    {
        return _files
            .GroupBy(f => f.Order)
            .Select(g => g.FirstOrDefault(f => f.ModelId == model.Id)
                      ?? g.First(f => f.ModelId is null))
            .OrderBy(f => f.Order)
            .ToDictionary(f => f.SectionName, f => f.Resource, StringComparer.Ordinal);
    }

    private List<SectionFile> LoadFiles()
    {
        var names = _asm.GetManifestResourceNames()
            .Where(n => n.StartsWith(_resPrefix, StringComparison.Ordinal) &&
                        n.EndsWith(".md", StringComparison.Ordinal))
            .ToList();

        if (names.Count == 0)
        {
            throw new InvalidOperationException(
                $"No prompt sections found for resource prefix '{_resPrefix}'. " +
                "Check the persona name and that .md files are marked as EmbeddedResource.");
        }

        return names.Select(Parse).ToList();
    }

    private void ValidateOverrides()
    {
        var defaultsByOrder = _files
            .Where(f => f.ModelId is null)
            .ToDictionary(f => f.Order, f => f.SectionName);

        foreach (var f in _files.Where(f => f.ModelId is not null))
        {
            if (!s_knownModelIds.Contains(f.ModelId!))
            {
                throw new InvalidOperationException(
                    $"Override '{f.Resource}' targets unknown model id '{f.ModelId}'.");
            }
            if (!defaultsByOrder.TryGetValue(f.Order, out var name) || name != f.SectionName)
            {
                throw new InvalidOperationException(
                    $"Override '{f.Resource}' has no matching default section " +
                    $"'{f.Order:D2}_{f.SectionName}.md'.");
            }
        }
    }

    private SectionFile Parse(string resource)
    {
        var file = resource.Substring(_resPrefix.Length);
        var stem = file.Substring(0, file.Length - 3);

        var firstDot = stem.IndexOf('.');
        var left = firstDot < 0 ? stem : stem.Substring(0, firstDot);
        var modelId = firstDot < 0 ? null : stem.Substring(firstDot + 1);

        var us = left.IndexOf('_');
        if (us < 0 || !int.TryParse(left.AsSpan(0, us), out var order))
        {
            throw new InvalidOperationException(
                $"Section file '{file}' must be named NN_section_name.md (e.g. 01_role.md).");
        }
        var name = left.Substring(us + 1);
        return new SectionFile(resource, order, name, modelId);
    }

    private string ReadResource(string name)
    {
        using var stream = _asm.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string ApplyVariables(
        string body,
        IReadOnlyDictionary<string, string>? vars,
        HashSet<string> usedKeys)
    {
        const string OpenSentinel  = "OB";
        const string CloseSentinel = "CB";

        var working = body.Replace("{{", OpenSentinel).Replace("}}", CloseSentinel);

        working = s_varRegex.Replace(working, m =>
        {
            var key = m.Groups[1].Value;
            if (vars is null || !vars.TryGetValue(key, out var value))
            {
                throw new InvalidOperationException(
                    $"Prompt references variable '{{{key}}}' but no value was supplied.");
            }
            usedKeys.Add(key);
            return value;
        });

        return working.Replace(OpenSentinel, "{").Replace(CloseSentinel, "}");
    }

    private void AppendSection(StringBuilder sb, string sectionName, string body)
    {
        switch (_style)
        {
            case SectionStyle.XmlTag:
                sb.Append('<').Append(sectionName).AppendLine(">");
                sb.AppendLine(body);
                sb.Append("</").Append(sectionName).AppendLine(">");
                break;

            case SectionStyle.MarkdownHeader:
                sb.Append("## ").AppendLine(TitleCase(sectionName));
                sb.AppendLine(body);
                break;

            case SectionStyle.None:
                sb.AppendLine(body);
                break;
        }
    }

    private static string TitleCase(string snake)
    {
        var words = snake.Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1));
        return string.Join(' ', words);
    }

    private sealed record SectionFile(string Resource, int Order, string SectionName, string? ModelId);
}
