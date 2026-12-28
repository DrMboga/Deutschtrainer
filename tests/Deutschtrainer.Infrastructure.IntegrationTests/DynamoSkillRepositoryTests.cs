using Amazon.DynamoDBv2.Model;
using Deutschtrainer.Application.Reviews;
using Deutschtrainer.Domain.Fsrs;
using Deutschtrainer.Domain.Skills;
using Deutschtrainer.Infrastructure.Dynamo;

namespace Deutschtrainer.Infrastructure.IntegrationTests;

public sealed class DynamoSkillRepositoryTests(DynamoFixture fx)
{
    private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 28, 19, 30, 0, TimeSpan.Zero).AddTicks(1234567);
    private static readonly SkillId[] Ids = [.. SkillCatalog.Current.Seedable.Select(s => s.Id)];

    private readonly DynamoSkillRepository _repository = new(fx.Client, DynamoFixture.TableName);

    // Tests share the table; every test gets its own user, i.e. its own partition.
    private readonly string _user = Guid.NewGuid().ToString();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static SkillState New(SkillId id, DateTimeOffset due) => new(id, FsrsCard.New(due), 0);

    private static ReviewLogEntry Log(SkillId id) =>
        new(id, Now, Rating.Good, true, TimeSpan.FromMilliseconds(2345), ReviewChannel.Pwa);

    private async Task<List<Dictionary<string, AttributeValue>>> LogItemsAsync() =>
        (await fx.Client.QueryAsync(new QueryRequest
        {
            TableName = DynamoFixture.TableName,
            KeyConditionExpression = "PK = :pk AND begins_with(SK, :rev)",
            ExpressionAttributeValues = new() { [":pk"] = new() { S = $"USER#{_user}" }, [":rev"] = new() { S = "REV#" } },
        }, Ct)).Items ?? [];

    [Fact]
    public async Task New_and_reviewed_skills_round_trip_exactly()
    {
        var created = New(Ids[0], Now);
        await _repository.CreateAsync(_user, [created], Ct);
        Assert.Equal(created, await _repository.GetAsync(_user, Ids[0], Ct));

        // Easy goes straight to the Review state, where Step is null.
        var reviewed = new SkillState(Ids[0], new FsrsScheduler().Review(created.Card, Rating.Easy, Now), 1);
        Assert.Null(reviewed.Card.Step);
        Assert.True(await _repository.SaveReviewAsync(_user, reviewed, Log(Ids[0]), Ct));
        Assert.Equal(reviewed, await _repository.GetAsync(_user, Ids[0], Ct));
    }

    [Fact]
    public async Task Missing_skill_is_null_and_a_new_user_has_nothing()
    {
        Assert.Null(await _repository.GetAsync(_user, Ids[0], Ct));
        Assert.Empty(await _repository.GetIdsAsync(_user, Ct));
        Assert.Empty(await _repository.GetDueAsync(_user, Now, 20, Ct));
    }

    [Fact]
    public async Task All_114_skills_can_be_created_at_once()
    {
        await _repository.CreateAsync(_user, [.. Ids.Select(id => New(id, Now))], Ct);

        Assert.Equal(114, Ids.Length);
        Assert.True((await _repository.GetIdsAsync(_user, Ct)).SetEquals(Ids));
    }

    [Fact]
    public async Task Create_never_overwrites_progress()
    {
        var progressed = New(Ids[0], Now) with { Version = 7 };
        await _repository.CreateAsync(_user, [progressed], Ct);

        await _repository.CreateAsync(_user, [New(Ids[0], Now.AddDays(1))], Ct);

        Assert.Equal(progressed, await _repository.GetAsync(_user, Ids[0], Ct));
    }

    [Fact]
    public async Task Due_query_is_inclusive_ordered_limited_and_per_user()
    {
        await _repository.CreateAsync(_user,
        [
            New(Ids[0], Now),
            New(Ids[1], Now.AddTicks(1)),
            New(Ids[2], Now.AddDays(-1)),
            New(Ids[3], Now.AddHours(-1)),
        ], Ct);
        await _repository.CreateAsync(_user + "-other", [New(Ids[4], Now.AddDays(-9))], Ct);

        var due = await _repository.GetDueAsync(_user, Now, 20, Ct);
        Assert.Equal([Ids[2], Ids[3], Ids[0]], due.Select(s => s.Id));

        var limited = await _repository.GetDueAsync(_user, Now, 2, Ct);
        Assert.Equal([Ids[2], Ids[3]], limited.Select(s => s.Id));
    }

    [Fact]
    public async Task Saved_review_moves_the_skill_in_the_due_index_and_writes_the_log()
    {
        await _repository.CreateAsync(_user, [New(Ids[0], Now)], Ct);

        await _repository.SaveReviewAsync(_user, New(Ids[0], Now.AddDays(2)) with { Version = 1 }, Log(Ids[0]), Ct);

        Assert.Empty(await _repository.GetDueAsync(_user, Now, 20, Ct));
        Assert.Single(await _repository.GetDueAsync(_user, Now.AddDays(2), 20, Ct));
        var log = Assert.Single(await LogItemsAsync());
        Assert.EndsWith("#" + Ids[0].Value, log["SK"].S, StringComparison.Ordinal);
        Assert.Equal("3", log["rating"].N);
        Assert.Equal("2345", log["latencyMs"].N);
        Assert.Equal("pwa", log["channel"].S);
        Assert.True(log["correct"].BOOL);
    }

    [Fact]
    public async Task Outdated_version_saves_neither_the_skill_nor_the_log()
    {
        var current = New(Ids[0], Now) with { Version = 5 };
        await _repository.CreateAsync(_user, [current], Ct);

        Assert.False(await _repository.SaveReviewAsync(_user, New(Ids[0], Now.AddDays(1)) with { Version = 5 }, Log(Ids[0]), Ct));

        Assert.Equal(current, await _repository.GetAsync(_user, Ids[0], Ct));
        Assert.Empty(await LogItemsAsync());
    }

    [Fact]
    public async Task Only_one_of_several_parallel_submits_wins()
    {
        await _repository.CreateAsync(_user, [New(Ids[0], Now)], Ct);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => _repository.SaveReviewAsync(
            _user, New(Ids[0], Now.AddDays(i + 1)) with { Version = 1 }, Log(Ids[0]), Ct)));

        Assert.Single(results, saved => saved);
        Assert.Single(await LogItemsAsync());
    }
}
