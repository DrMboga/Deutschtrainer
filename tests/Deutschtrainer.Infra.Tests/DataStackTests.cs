using Amazon.CDK.Assertions;

namespace Deutschtrainer.Infra.Tests;

[Collection(nameof(StackCollection))]
public sealed class DataStackTests(StackFixture fx)
{
    [Fact]
    public void Table_is_on_demand_with_ttl_and_point_in_time_recovery()
    {
        fx.DataTemplate.HasResourceProperties("AWS::DynamoDB::Table", new Dictionary<string, object>
        {
            ["TableName"] = "Deutschtrainer-dev",
            ["BillingMode"] = "PAY_PER_REQUEST",
            ["KeySchema"] = KeySchema("PK", "SK"),
            ["TimeToLiveSpecification"] = new Dictionary<string, object> { ["AttributeName"] = "ttl", ["Enabled"] = true },
            ["PointInTimeRecoverySpecification"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["PointInTimeRecoveryEnabled"] = true,
            }),
        });
    }

    [Fact]
    public void Table_has_the_due_index()
    {
        fx.DataTemplate.HasResourceProperties("AWS::DynamoDB::Table", new Dictionary<string, object>
        {
            ["GlobalSecondaryIndexes"] = new object[]
            {
                new Dictionary<string, object>
                {
                    ["IndexName"] = "GSI1",
                    ["KeySchema"] = KeySchema("GSI1PK", "GSI1SK"),
                    ["Projection"] = new Dictionary<string, object> { ["ProjectionType"] = "ALL" },
                },
            },
        });
    }

    [Fact]
    public void Table_survives_stack_deletion()
    {
        fx.DataTemplate.HasResource("AWS::DynamoDB::Table", new Dictionary<string, object>
        {
            ["DeletionPolicy"] = "Retain",
            ["UpdateReplacePolicy"] = "Retain",
            ["Properties"] = Match.ObjectLike(new Dictionary<string, object> { ["DeletionProtectionEnabled"] = true }),
        });
    }

    private static object[] KeySchema(string partitionKey, string sortKey) =>
    [
        new Dictionary<string, object> { ["AttributeName"] = partitionKey, ["KeyType"] = "HASH" },
        new Dictionary<string, object> { ["AttributeName"] = sortKey, ["KeyType"] = "RANGE" },
    ];
}
