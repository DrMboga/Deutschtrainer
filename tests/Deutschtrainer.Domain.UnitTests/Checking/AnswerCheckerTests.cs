using Deutschtrainer.Domain.Checking;
using Deutschtrainer.Domain.Grammar;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Domain.UnitTests.Checking;

public sealed class AnswerCheckerTests
{
    private static GrammarSkill Skill(SkillId id) => SkillCatalog.Current.Find(id)!;

    private static readonly GrammarSkill Moechtest = Skill(SkillId.Conj("moechten", Person.Du, Tense.Praesens));
    private static readonly GrammarSkill Muss = Skill(SkillId.Conj("muessen", Person.Ich, Tense.Praesens));

    [Theory]
    [InlineData("möchtest", Verdict.Correct)]
    [InlineData("  möchtest ", Verdict.Correct)]
    [InlineData("möchtest", Verdict.Correct)]   // decomposed ö (o + combining diaeresis), as some keyboards send it
    [InlineData("MO\u0308CHTEST", Verdict.Tolerated)]
    [InlineData("e\u0308", Verdict.Wrong)]           // a diaeresis on any other letter is left alone
    [InlineData("moechtest", Verdict.Tolerated)]
    [InlineData("Möchtest", Verdict.Tolerated)]
    [InlineData("MOECHTEST", Verdict.Tolerated)]
    [InlineData("möchtet", Verdict.Wrong)]
    [InlineData("mochtest", Verdict.Wrong)]           // ö is not optional: o is a different vowel
    [InlineData("", Verdict.Wrong)]
    [InlineData("   ", Verdict.Wrong)]
    [InlineData(null, Verdict.Wrong)]
    public void Conjugation_answers(string? answer, Verdict expected)
    {
        var check = AnswerChecker.Check(Moechtest, answer);

        Assert.Equal(expected, check.Verdict);
        Assert.Equal("möchtest", check.Expected);
        Assert.Equal(expected != Verdict.Wrong, check.IsCorrect);
    }

    [Theory]
    [InlineData("muss", Verdict.Correct)]
    [InlineData("muß", Verdict.Tolerated)]            // old spelling folds to the same letters
    [InlineData("mus", Verdict.Wrong)]
    public void Eszett_and_ss(string answer, Verdict expected)
    {
        Assert.Equal(expected, AnswerChecker.Check(Muss, answer).Verdict);
    }

    [Fact]
    public void Inner_whitespace_is_collapsed()
    {
        Assert.Equal("a b", AnswerChecker.Normalise("  a \t  b "));
        Assert.Equal(Verdict.Correct, AnswerChecker.CheckText("eine Entscheidung", "eine   Entscheidung"));
    }

    [Theory]
    [InlineData("en", Verdict.Correct)]
    [InlineData("-en", Verdict.Correct)]
    [InlineData("EN", Verdict.Tolerated)]
    [InlineData("e", Verdict.Wrong)]
    public void Adjective_endings_accept_a_leading_dash(string answer, Verdict expected)
    {
        var skill = Skill(SkillId.AdjEnd(GrammaticalCase.Dat, Gender.F, Declension.Weak));

        Assert.Equal(expected, AnswerChecker.Check(skill, answer).Verdict);
    }

    [Theory]
    [InlineData("DAT", Verdict.Correct)]
    [InlineData("dat", Verdict.Correct)]
    [InlineData("Dativ", Verdict.Correct)]
    [InlineData("dativ.", Verdict.Correct)]
    [InlineData("D", Verdict.Correct)]
    [InlineData("AKK", Verdict.Wrong)]
    [InlineData("Akkusativ", Verdict.Wrong)]
    [InlineData("", Verdict.Wrong)]
    public void Preposition_cases_accept_codes_and_names(string answer, Verdict expected)
    {
        var skill = Skill(SkillId.PrepCase("mit", PrepositionUse.Fixed));

        Assert.Equal(expected, AnswerChecker.Check(skill, answer).Verdict);
    }

    [Fact]
    public void Articles_are_checked_as_text()
    {
        var skill = Skill(SkillId.CaseArt(GrammaticalCase.Dat, Gender.M, ArticleKind.Definite));

        Assert.Equal(Verdict.Correct, AnswerChecker.Check(skill, "dem").Verdict);
        Assert.Equal(Verdict.Tolerated, AnswerChecker.Check(skill, "Dem").Verdict);
        Assert.Equal(Verdict.Wrong, AnswerChecker.Check(skill, "den").Verdict);
    }
}
