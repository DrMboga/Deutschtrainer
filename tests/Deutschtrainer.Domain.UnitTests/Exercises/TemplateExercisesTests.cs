using System.Text.RegularExpressions;
using Deutschtrainer.Domain.Exercises;
using Deutschtrainer.Domain.Grammar;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Domain.UnitTests.Exercises;

public sealed class TemplateExercisesTests
{
    private static readonly TemplateExercises Templates = TemplateExercises.Current;

    public static TheoryData<string> SeedableSkills()
    {
        var data = new TheoryData<string>();
        foreach (var skill in SkillCatalog.Current.Seedable)
        {
            data.Add(skill.Id.Value);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SeedableSkills))]
    public void Every_variant_has_one_gap_and_does_not_give_the_answer_away(string skillId)
    {
        var skill = SkillCatalog.Current.Find(SkillId.Parse(skillId))!;
        var count = Templates.VariantCount(skill);
        // 3 adverbs x 3 complements x subjects (3 for er/sie/es and plural sie, 1 otherwise).
        var person = skill.Id.Parts[1];
        Assert.Equal(person is "er" or "sie" ? 27 : 9, count);

        for (var variant = 0; variant < count; variant++)
        {
            var exercise = Templates.Create(skill, variant);

            Assert.Equal(skill.Id, exercise.SkillId);
            Assert.Equal(skill.Expected, exercise.Expected);
            Assert.Single(Regex.Matches(exercise.Prompt, Regex.Escape(TemplateExercises.Gap)));
            Assert.DoesNotMatch($@"\b{Regex.Escape(skill.Expected)}\b", exercise.Prompt.Replace(TemplateExercises.Gap, "", StringComparison.Ordinal));
            Assert.EndsWith(".", exercise.Prompt, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Builds_the_documented_sentence()
    {
        var skill = SkillCatalog.Current.Find(SkillId.Conj("koennen", Person.Ich, Tense.Praeteritum))!;

        var exercise = Templates.Create(skill, 0);

        Assert.Equal("Gestern ___ ich gut schwimmen.", exercise.Prompt);
        Assert.Equal("können, Präteritum", exercise.Hint);
        Assert.Equal("konnte", exercise.Expected);
    }

    [Fact]
    public void Same_variant_gives_the_same_sentence_and_variants_differ()
    {
        var skill = SkillCatalog.Current.Find(SkillId.Conj("haben", Person.Sie, Tense.Praesens))!;

        var prompts = Enumerable.Range(0, Templates.VariantCount(skill)).Select(v => Templates.Create(skill, v).Prompt).ToList();

        Assert.Equal(prompts.Count, prompts.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Templates.Create(skill, 5), Templates.Create(skill, 5));
        Assert.Equal(Templates.Create(skill, 5), Templates.Create(skill, 5 + prompts.Count));
        Assert.Equal(Templates.Create(skill, 5), Templates.Create(skill, -5)); // negative seeds are fine
        Assert.Contains("Im Moment ___ die Kinder großen Hunger.", prompts);
    }

    [Fact]
    public void Non_conj_skills_have_no_templates_yet()
    {
        var skill = SkillCatalog.Current.Find(SkillId.PrepCase("mit", PrepositionUse.Fixed))!;

        Assert.Throws<NotSupportedException>(() => Templates.Create(skill, 0));
    }
}
