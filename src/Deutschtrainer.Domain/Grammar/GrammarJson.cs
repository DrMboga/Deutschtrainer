using System.Text.Json.Serialization;

namespace Deutschtrainer.Domain.Grammar;

// Shapes of the JSON resources in Resources/. Source-generated (de)serialisation keeps Domain AOT-safe.

internal sealed record ConjugationsJson(int Version, string[] Persons, VerbJson[] Verbs);

internal sealed record VerbJson(
    string Key,
    string Infinitive,
    string Kind,
    [property: JsonPropertyName("PRAES")] string[]? Praesens,
    [property: JsonPropertyName("PRAET")] string[]? Praeteritum);

/// <summary>kind/article → case → cells in the order M, F, N, PL.</summary>
internal sealed record ArticlesJson(int Version, Dictionary<string, Dictionary<string, string?[]>> Articles);

internal sealed record AdjectiveEndingsJson(int Version, Dictionary<string, Dictionary<string, string[]>> Endings);

internal sealed record PrepositionsJson(int Version, PrepositionJson[] Fixed, PrepositionJson[] TwoWay);

internal sealed record PrepositionJson(string Key, string? Word, string? Case);

internal sealed record TemplatesJson(int Version, TemplateAdverbsJson Adverbs, Dictionary<string, string[]> Subjects, Dictionary<string, string[]> Complements);

internal sealed record TemplateAdverbsJson(
    [property: JsonPropertyName("PRAES")] string[] Praesens,
    [property: JsonPropertyName("PRAET")] string[] Praeteritum);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip)]
[JsonSerializable(typeof(ConjugationsJson))]
[JsonSerializable(typeof(ArticlesJson))]
[JsonSerializable(typeof(AdjectiveEndingsJson))]
[JsonSerializable(typeof(PrepositionsJson))]
[JsonSerializable(typeof(TemplatesJson))]
internal sealed partial class GrammarJsonContext : JsonSerializerContext;
