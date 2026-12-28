using Deutschtrainer.Domain.Grammar;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Domain.UnitTests.Skills;

public sealed class SkillTests
{
    private static readonly SkillCatalog Catalog = SkillCatalog.Current;

    [Fact]
    public void Skill_ids_have_the_documented_format()
    {
        Assert.Equal("CONJ#koennen#ich#PRAET", SkillId.Conj("koennen", Person.Ich, Tense.Praeteritum).Value);
        Assert.Equal("CASE_ART#DAT#F#DEF", SkillId.CaseArt(GrammaticalCase.Dat, Gender.F, ArticleKind.Definite).Value);
        Assert.Equal("ADJ_END#DAT#F#WEAK", SkillId.AdjEnd(GrammaticalCase.Dat, Gender.F, Declension.Weak).Value);
        Assert.Equal("PREP_CASE#mit", SkillId.PrepCase("mit", PrepositionUse.Fixed).Value);
        Assert.Equal("PREP_CASE#in#MOTION", SkillId.PrepCase("in", PrepositionUse.Motion).Value);
    }

    [Fact]
    public void Parse_round_trips_and_exposes_type_and_parts()
    {
        var id = SkillId.Parse("CONJ#sein#wir#PRAES");

        Assert.Equal(SkillType.Conj, id.Type);
        Assert.Equal(["sein", "wir", "PRAES"], id.Parts);
        Assert.Equal(SkillId.Conj("sein", Person.Wir, Tense.Praesens), id);
        Assert.Equal("CONJ#sein#wir#PRAES", id.ToString());
        Assert.Equal(SkillType.WordGender, SkillId.Parse("WORD_GENDER#w123").Type);
    }

    [Theory]
    [InlineData("")]
    [InlineData("CONJ")]
    [InlineData("CONJ#")]
    [InlineData("#sein")]
    [InlineData("VERB#sein")]
    [InlineData(null)]
    public void Invalid_ids_are_rejected(string? value)
    {
        Assert.False(SkillId.TryParse(value, out _));
    }

    [Fact]
    public void TryParse_accepts_valid_ids()
    {
        Assert.True(SkillId.TryParse("PREP_CASE#mit", out var id));
        Assert.Equal(SkillType.PrepCase, id.Type);
    }

    [Fact]
    public void Skill_type_codes()
    {
        Assert.Equal("CASE_ART", SkillType.CaseArt.Code());
        Assert.True(SkillType.PrepCase.IsGrammar());
        Assert.False(SkillType.WordRuDe.IsGrammar());
        Assert.All(Enum.GetValues<SkillType>(), t => Assert.Equal(t, SkillTypeCodes.Parse(t.Code())));
    }

    [Fact]
    public void Catalog_contains_every_table_cell_once()
    {
        Assert.Equal(114 + 44 + 48 + 39, Catalog.All.Count);
        Assert.Equal(Catalog.All.Count, Catalog.All.Select(s => s.Id.Value).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(114, Catalog.All.Count(s => s.Id.Type == SkillType.Conj));
    }

    [Fact]
    public void Only_the_114_conj_skills_are_seeded_in_phase_1()
    {
        var seedable = Catalog.Seedable.ToList();

        Assert.Equal(114, seedable.Count);
        Assert.All(seedable, s => Assert.Equal(SkillType.Conj, s.Id.Type));
    }

    [Fact]
    public void Find_returns_the_skill_with_answer_and_cue()
    {
        var conj = Catalog.Find(SkillId.Conj("koennen", Person.Er, Tense.Praeteritum))!;
        var art = Catalog.Find(SkillId.CaseArt(GrammaticalCase.Dat, Gender.F, ArticleKind.Definite))!;
        var adj = Catalog.Find(SkillId.AdjEnd(GrammaticalCase.Nom, Gender.M, Declension.Mixed))!;
        var prep = Catalog.Find(SkillId.PrepCase("auf", PrepositionUse.Location))!;
        var fixedPrep = Catalog.Find(SkillId.PrepCase("mit", PrepositionUse.Fixed))!;

        Assert.Equal(("konnte", "können · er/sie/es · Präteritum"), (conj.Expected, conj.Cue));
        Assert.Equal(("der", "Dativ · feminin · bestimmter Artikel"), (art.Expected, art.Cue));
        Assert.Equal(("er", "Nominativ · maskulin · nach ein/kein"), (adj.Expected, adj.Cue));
        Assert.Equal(("DAT", "auf (wo?)"), (prep.Expected, prep.Cue));
        Assert.Equal("mit", fixedPrep.Cue);
        Assert.Contains(Catalog.All, s => s.Cue == "sein · sie/Sie · Präsens");
        Assert.Contains(Catalog.All, s => s.Cue == "Genitiv · Plural · kein");
        Assert.Contains(Catalog.All, s => s.Cue == "Akkusativ · neutral · unbestimmter Artikel");
        Assert.Contains(Catalog.All, s => s.Cue == "Dativ · Plural · ohne Artikel");
        Assert.Contains(Catalog.All, s => s.Cue == "Genitiv · maskulin · nach der/die/das");
        Assert.Contains(Catalog.All, s => s.Cue == "in (wohin?)");
        Assert.Null(Catalog.Find(SkillId.Conj("moechten", Person.Ich, Tense.Praeteritum)));
    }
}
