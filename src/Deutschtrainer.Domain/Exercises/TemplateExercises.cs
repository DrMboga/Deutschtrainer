using Deutschtrainer.Domain.Grammar;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Domain.Exercises;

/// <summary>A prompt with one gap (<c>___</c>) for one skill.</summary>
/// <param name="SkillId">The skill the gap drills.</param>
/// <param name="Prompt">The sentence with the gap, e.g. "Gestern ___ ich nicht kommen."</param>
/// <param name="Hint">What to put in the gap, e.g. "können, Präteritum".</param>
/// <param name="Expected">The correct answer from the tables.</param>
public sealed record TemplateExercise(SkillId SkillId, string Prompt, string Hint, string Expected);

/// <summary>
/// Template sentences, the fallback when no pre-generated exercise exists (ADR-0007, SPEC F1).
/// Only CONJ skills have templates in Phase 1.
/// </summary>
public sealed class TemplateExercises
{
    public const string Gap = "___";

    private readonly TemplatesJson _templates;
    private readonly GrammarTables _tables;

    private TemplateExercises(TemplatesJson templates, GrammarTables tables)
    {
        _templates = templates;
        _tables = tables;
    }

    public static TemplateExercises Current { get; } =
        new(GrammarTables.ReadResource("templates.json", GrammarJsonContext.Default.TemplatesJson), GrammarTables.Current);

    /// <summary>How many different sentences exist for a CONJ skill.</summary>
    public int VariantCount(GrammarSkill skill)
    {
        var (verb, person, tense) = ParseConj(skill);
        return Adverbs(tense).Length * _templates.Subjects[person.Code()].Length * _templates.Complements[verb.Key].Length;
    }

    /// <summary>
    /// A sentence for <paramref name="skill"/>. The same <paramref name="variant"/> always gives the same sentence;
    /// pass a random or rotating number to vary it.
    /// </summary>
    public TemplateExercise Create(GrammarSkill skill, int variant)
    {
        var (verb, person, tense) = ParseConj(skill);
        var adverbs = Adverbs(tense);
        var subjects = _templates.Subjects[person.Code()];
        var complements = _templates.Complements[verb.Key];

        var n = Math.Abs(variant % (adverbs.Length * subjects.Length * complements.Length));
        var adverb = adverbs[n % adverbs.Length];
        var subject = subjects[n / adverbs.Length % subjects.Length];
        var complement = complements[n / (adverbs.Length * subjects.Length)];

        return new TemplateExercise(
            skill.Id,
            $"{adverb} {Gap} {subject} {complement}.",
            $"{verb.Infinitive}, {tense.GermanName()}",
            skill.Expected);
    }

    private string[] Adverbs(Tense tense) =>
        tense == Tense.Praesens ? _templates.Adverbs.Praesens : _templates.Adverbs.Praeteritum;

    private (Verb Verb, Person Person, Tense Tense) ParseConj(GrammarSkill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (skill.Id.Type != SkillType.Conj)
        {
            throw new NotSupportedException($"No template sentences for {skill.Id.Type.Code()} skills yet.");
        }

        var parts = skill.Id.Parts;
        return (_tables.Verb(parts[0]), GrammarCodes.Parse<Person>(parts[1]), GrammarCodes.Parse<Tense>(parts[2]));
    }
}
