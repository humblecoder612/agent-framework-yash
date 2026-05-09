namespace Microsoft.Agents.AI.Prompting;

public sealed record ModelProfile(string Id);

public static class Models
{
    public static readonly ModelProfile Gpt41     = new("gpt-4.1");
    public static readonly ModelProfile Gpt41Mini = new("gpt-4.1-mini");
    public static readonly ModelProfile Gpt54     = new("gpt-5.4");
    public static readonly ModelProfile Gpt54Mini = new("gpt-5.4-mini");

    public static readonly IReadOnlyList<ModelProfile> All = new[]
    {
        Gpt41, Gpt41Mini, Gpt54, Gpt54Mini,
    };
}
