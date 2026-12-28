using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Deutschtrainer.Application.Reviews;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Infrastructure.Dynamo;

public sealed class DynamoSkillRepository(IAmazonDynamoDB client, string tableName) : ISkillRepository
{
    /// <summary>DynamoDB's limit of actions in one transaction.</summary>
    private const int MaxTransactionItems = 100;

    public async Task<IReadOnlyList<SkillState>> GetDueAsync(
        string userId, DateTimeOffset now, int limit, CancellationToken cancellationToken)
    {
        var response = await client.QueryAsync(new QueryRequest
        {
            TableName = tableName,
            IndexName = SkillItems.DueIndex,
            KeyConditionExpression = $"{SkillItems.DueIndexPk} = :pk AND {SkillItems.DueIndexSk} < :upper",
            ExpressionAttributeValues = new Dictionary<string, AttributeValue>
            {
                [":pk"] = SkillItems.DuePk(userId),
                [":upper"] = SkillItems.DueUpperBound(now),
            },
            Limit = limit,
        }, cancellationToken).ConfigureAwait(false);

        return [.. (response.Items ?? []).Select(SkillItems.FromItem)];
    }

    public async Task<SkillState?> GetAsync(string userId, SkillId skillId, CancellationToken cancellationToken)
    {
        var response = await client.GetItemAsync(new GetItemRequest
        {
            TableName = tableName,
            Key = SkillItems.Key(userId, skillId),
            ConsistentRead = true,
        }, cancellationToken).ConfigureAwait(false);

        return response.Item is { Count: > 0 } item ? SkillItems.FromItem(item) : null;
    }

    public async Task<IReadOnlySet<SkillId>> GetIdsAsync(string userId, CancellationToken cancellationToken)
    {
        var ids = new HashSet<SkillId>();
        Dictionary<string, AttributeValue>? startKey = null;
        do
        {
            var response = await client.QueryAsync(new QueryRequest
            {
                TableName = tableName,
                KeyConditionExpression = $"{SkillItems.Pk} = :pk AND begins_with({SkillItems.Sk}, :prefix)",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":pk"] = SkillItems.UserPk(userId),
                    [":prefix"] = SkillItems.S(SkillItems.SkillPrefix),
                },
                ProjectionExpression = SkillItems.Sk,
                ConsistentRead = true,
                ExclusiveStartKey = startKey,
            }, cancellationToken).ConfigureAwait(false);

            ids.UnionWith((response.Items ?? []).Select(i => SkillItems.IdFromSk(i[SkillItems.Sk].S)));
            startKey = response.LastEvaluatedKey;
        }
        while (startKey is { Count: > 0 });

        return ids;
    }

    public async Task CreateAsync(string userId, IReadOnlyList<SkillState> skills, CancellationToken cancellationToken)
    {
        // Transactions rather than BatchWriteItem: a batch write can't carry conditions, so it could reset progress.
        foreach (var chunk in skills.Chunk(MaxTransactionItems))
        {
            await TryWriteAsync(
            [
                .. chunk.Select(skill => new TransactWriteItem
                {
                    Put = new Put
                    {
                        TableName = tableName,
                        Item = SkillItems.ToItem(userId, skill),
                        ConditionExpression = $"attribute_not_exists({SkillItems.Pk})",
                    },
                }),
            ], cancellationToken).ConfigureAwait(false);
        }
    }

    public Task<bool> SaveReviewAsync(
        string userId, SkillState reviewed, ReviewLogEntry log, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reviewed);
        ArgumentNullException.ThrowIfNull(log);

        return TryWriteAsync(
        [
            new TransactWriteItem
            {
                // Update, not Put: attributes this code doesn't know about survive.
                Update = new Update
                {
                    TableName = tableName,
                    Key = SkillItems.Key(userId, reviewed.Id),
                    UpdateExpression = "SET #fsrs = :fsrs, #version = :version, #dueSk = :dueSk",
                    ConditionExpression = "#version = :expected",
                    ExpressionAttributeNames = new Dictionary<string, string>
                    {
                        ["#fsrs"] = SkillItems.Fsrs,
                        ["#version"] = SkillItems.Version,
                        ["#dueSk"] = SkillItems.DueIndexSk,
                    },
                    ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                    {
                        [":fsrs"] = SkillItems.ToFsrsMap(reviewed.Card),
                        [":version"] = SkillItems.N(reviewed.Version),
                        [":expected"] = SkillItems.N(reviewed.Version - 1),
                        [":dueSk"] = SkillItems.DueSk(reviewed),
                    },
                },
            },
            new TransactWriteItem { Put = new Put { TableName = tableName, Item = SkillItems.ToItem(userId, log) } },
        ], cancellationToken);
    }

    /// <summary>Returns <see langword="false"/> if a condition failed or another write to the same items was in flight.</summary>
    private async Task<bool> TryWriteAsync(List<TransactWriteItem> items, CancellationToken cancellationToken)
    {
        try
        {
            await client.TransactWriteItemsAsync(
                new TransactWriteItemsRequest { TransactItems = items }, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (TransactionCanceledException e) when (IsLostRace(e))
        {
            return false;
        }
    }

    /// <summary>Every other cancellation reason (throttling, validation) is a real error and must surface.</summary>
    private static bool IsLostRace(TransactionCanceledException e)
    {
        string[] codes = [.. (e.CancellationReasons ?? []).Select(r => r.Code).Where(c => c is not (null or "None"))];
        return codes.Length > 0 && codes.All(c => c is "ConditionalCheckFailed" or "TransactionConflict");
    }
}
