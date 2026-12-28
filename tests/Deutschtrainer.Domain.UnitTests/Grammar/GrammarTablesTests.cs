using Deutschtrainer.Domain.Grammar;

namespace Deutschtrainer.Domain.UnitTests.Grammar;

public sealed class GrammarTablesTests
{
    private static readonly GrammarTables T = GrammarTables.Current;

    [Fact]
    public void Has_the_ten_drilled_verbs()
    {
        Assert.Equal(
            ["koennen", "muessen", "duerfen", "sollen", "wollen", "moegen", "moechten", "haben", "sein", "werden"],
            T.Verbs.Select(v => v.Key));
    }

    [Fact]
    public void Has_114_conjugation_forms_and_moechten_has_no_praeteritum()
    {
        Assert.Equal(114, T.Verbs.Sum(v => v.Forms.Count));
        Assert.Equal([Tense.Praesens], T.Verb("moechten").Tenses);
        Assert.Null(T.Conjugate("moechten", Tense.Praeteritum, Person.Ich));
        Assert.All(T.Verbs.Where(v => v.Key != "moechten"), v => Assert.Equal([Tense.Praesens, Tense.Praeteritum], v.Tenses));
    }

    [Theory]
    [InlineData("koennen", Tense.Praesens, Person.Du, "kannst")]
    [InlineData("koennen", Tense.Praeteritum, Person.Ihr, "konntet")]
    [InlineData("muessen", Tense.Praesens, Person.Ich, "muss")]
    [InlineData("duerfen", Tense.Praesens, Person.Er, "darf")]
    [InlineData("sollen", Tense.Praeteritum, Person.Wir, "sollten")]
    [InlineData("wollen", Tense.Praesens, Person.Du, "willst")]
    [InlineData("moegen", Tense.Praesens, Person.Ihr, "mögt")]
    [InlineData("moegen", Tense.Praeteritum, Person.Ich, "mochte")]
    [InlineData("moechten", Tense.Praesens, Person.Du, "möchtest")]
    [InlineData("haben", Tense.Praesens, Person.Er, "hat")]
    [InlineData("haben", Tense.Praeteritum, Person.Du, "hattest")]
    [InlineData("sein", Tense.Praesens, Person.Ihr, "seid")]
    [InlineData("sein", Tense.Praeteritum, Person.Ihr, "wart")]
    [InlineData("werden", Tense.Praesens, Person.Du, "wirst")]
    [InlineData("werden", Tense.Praesens, Person.Er, "wird")]
    [InlineData("werden", Tense.Praeteritum, Person.Sie, "wurden")]
    public void Conjugates(string verb, Tense tense, Person person, string expected)
    {
        Assert.Equal(expected, T.Conjugate(verb, tense, person));
    }

    [Fact]
    public void Regularities_hold_for_every_verb()
    {
        foreach (var verb in T.Verbs)
        {
            foreach (var tense in verb.Tenses)
            {
                // wir and sie/Sie share a form in every tense.
                Assert.Equal(verb.Forms[(tense, Person.Wir)], verb.Forms[(tense, Person.Sie)]);
                // du always ends in -st.
                Assert.EndsWith("st", verb.Forms[(tense, Person.Du)], StringComparison.Ordinal);
            }

            // Präteritum: ich = er/sie/es; ihr ends in -t.
            if (verb.Forms.TryGetValue((Tense.Praeteritum, Person.Ich), out var ich))
            {
                Assert.Equal(ich, verb.Forms[(Tense.Praeteritum, Person.Er)]);
                Assert.EndsWith("t", verb.Forms[(Tense.Praeteritum, Person.Ihr)], StringComparison.Ordinal);
            }

            // Präsens wir = infinitive, except sein.
            if (verb.Key != "sein")
            {
                Assert.Equal(verb.Infinitive, verb.Forms[(Tense.Praesens, Person.Wir)]);
            }
        }

        // Modal verbs (and mögen/möchten): Präsens ich = er/sie/es.
        foreach (var verb in T.Verbs.Where(v => v.Kind == "modal" || v.Key == "moegen"))
        {
            Assert.Equal(verb.Forms[(Tense.Praesens, Person.Ich)], verb.Forms[(Tense.Praesens, Person.Er)]);
        }
    }

    [Fact]
    public void Unknown_verb_throws()
    {
        Assert.Throws<KeyNotFoundException>(() => T.Verb("laufen"));
    }

    [Theory]
    [InlineData(ArticleKind.Definite, GrammaticalCase.Nom, Gender.M, "der")]
    [InlineData(ArticleKind.Definite, GrammaticalCase.Akk, Gender.M, "den")]
    [InlineData(ArticleKind.Definite, GrammaticalCase.Dat, Gender.F, "der")]
    [InlineData(ArticleKind.Definite, GrammaticalCase.Dat, Gender.Pl, "den")]
    [InlineData(ArticleKind.Definite, GrammaticalCase.Gen, Gender.N, "des")]
    [InlineData(ArticleKind.Indefinite, GrammaticalCase.Dat, Gender.M, "einem")]
    [InlineData(ArticleKind.Indefinite, GrammaticalCase.Gen, Gender.F, "einer")]
    [InlineData(ArticleKind.Negative, GrammaticalCase.Akk, Gender.M, "keinen")]
    [InlineData(ArticleKind.Negative, GrammaticalCase.Dat, Gender.Pl, "keinen")]
    public void Articles(ArticleKind kind, GrammaticalCase @case, Gender gender, string expected)
    {
        Assert.Equal(expected, T.Article(kind, @case, gender));
    }

    [Fact]
    public void Article_table_has_44_cells_and_no_plural_indefinite()
    {
        Assert.Equal(44, T.Articles.Count());
        Assert.All(Enum.GetValues<GrammaticalCase>(), c => Assert.Null(T.Article(ArticleKind.Indefinite, c, Gender.Pl)));
    }

    [Fact]
    public void Kein_declines_like_ein_in_the_singular()
    {
        foreach (var c in Enum.GetValues<GrammaticalCase>())
        {
            foreach (var g in new[] { Gender.M, Gender.F, Gender.N })
            {
                Assert.Equal("k" + T.Article(ArticleKind.Indefinite, c, g), T.Article(ArticleKind.Negative, c, g));
            }
        }
    }

    [Theory]
    [InlineData(Declension.Weak, GrammaticalCase.Nom, Gender.M, "e")]
    [InlineData(Declension.Weak, GrammaticalCase.Akk, Gender.M, "en")]
    [InlineData(Declension.Weak, GrammaticalCase.Nom, Gender.Pl, "en")]
    [InlineData(Declension.Mixed, GrammaticalCase.Nom, Gender.M, "er")]
    [InlineData(Declension.Mixed, GrammaticalCase.Akk, Gender.N, "es")]
    [InlineData(Declension.Strong, GrammaticalCase.Dat, Gender.M, "em")]
    [InlineData(Declension.Strong, GrammaticalCase.Gen, Gender.M, "en")]
    [InlineData(Declension.Strong, GrammaticalCase.Gen, Gender.Pl, "er")]
    [InlineData(Declension.Strong, GrammaticalCase.Nom, Gender.Pl, "e")]
    public void Adjective_endings(Declension declension, GrammaticalCase @case, Gender gender, string expected)
    {
        Assert.Equal(expected, T.AdjectiveEnding(declension, @case, gender));
    }

    [Fact]
    public void Adjective_table_has_48_cells_and_dative_after_articles_is_always_en()
    {
        Assert.Equal(48, T.AdjectiveEndings.Count());
        foreach (var g in Enum.GetValues<Gender>())
        {
            Assert.Equal("en", T.AdjectiveEnding(Declension.Weak, GrammaticalCase.Dat, g));
            Assert.Equal("en", T.AdjectiveEnding(Declension.Mixed, GrammaticalCase.Dat, g));
        }
    }

    [Fact]
    public void Prepositions_cover_fixed_and_two_way()
    {
        Assert.Equal(21 + (9 * 2), T.Prepositions.Count);
        Assert.Equal(GrammaticalCase.Dat, T.Prepositions.Single(p => p.Key == "mit").Case);
        Assert.Equal(GrammaticalCase.Akk, T.Prepositions.Single(p => p.Key == "fuer").Case);
        Assert.Equal("für", T.Prepositions.Single(p => p.Key == "fuer").Word);
        Assert.Equal(GrammaticalCase.Gen, T.Prepositions.Single(p => p.Key == "wegen").Case);
        Assert.Equal(GrammaticalCase.Akk, T.Prepositions.Single(p => p.Key == "in" && p.Use == PrepositionUse.Motion).Case);
        Assert.Equal(GrammaticalCase.Dat, T.Prepositions.Single(p => p.Key == "in" && p.Use == PrepositionUse.Location).Case);
        Assert.Equal("über", T.Prepositions.First(p => p.Key == "ueber").Word);
    }

    [Fact]
    public void Version_is_positive()
    {
        Assert.True(T.Version >= 4);
    }

    [Fact]
    public void Codes_round_trip_for_every_value()
    {
        AssertRoundTrip<Person>();
        AssertRoundTrip<Tense>();
        AssertRoundTrip<GrammaticalCase>();
        AssertRoundTrip<Gender>();
        AssertRoundTrip<ArticleKind>();
        AssertRoundTrip<Declension>();
        AssertRoundTrip<PrepositionUse>();
        Assert.Throws<FormatException>(() => GrammarCodes.Parse<Person>("es"));
        Assert.Throws<NotSupportedException>(() => GrammarCodes.Parse<DayOfWeek>("MON"));
        Assert.Equal("Präteritum", Tense.Praeteritum.GermanName());
    }

    [Fact]
    public void Code_of_an_undefined_value_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((Person)99).Code());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((Tense)99).Code());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((GrammaticalCase)99).Code());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((Gender)99).Code());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((ArticleKind)99).Code());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((Declension)99).Code());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((PrepositionUse)99).Code());
    }

    private static void AssertRoundTrip<T>() where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            var code = value switch
            {
                Person p => p.Code(),
                Tense t => t.Code(),
                GrammaticalCase c => c.Code(),
                Gender g => g.Code(),
                ArticleKind k => k.Code(),
                Declension d => d.Code(),
                PrepositionUse u => u.Code(),
                _ => throw new NotSupportedException(),
            };
            Assert.Equal(value, GrammarCodes.Parse<T>(code));
        }
    }
}
