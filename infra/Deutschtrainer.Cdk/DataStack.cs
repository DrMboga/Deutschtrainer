using Amazon.CDK;
using Amazon.CDK.AWS.DynamoDB;
using Constructs;

namespace Deutschtrainer.Cdk;

public sealed class DataStackProps : StackProps
{
    public required string Stage { get; init; }
}

/// <summary>The stateful part, kept apart from the API so that the API stack can be destroyed without losing data.</summary>
public sealed class DataStack : Stack
{
    public const string DueIndex = "GSI1";

    public Table Table { get; }

    public DataStack(Construct scope, string id, DataStackProps props) : base(scope, id, props)
    {
        Table = new Table(this, "Table", new TableProps
        {
            TableName = Stacks.Table(props.Stage),
            PartitionKey = Key("PK"),
            SortKey = Key("SK"),
            BillingMode = BillingMode.PAY_PER_REQUEST,
            TimeToLiveAttribute = "ttl",
            PointInTimeRecoverySpecification = new PointInTimeRecoverySpecification { PointInTimeRecoveryEnabled = true },
            // RETAIN covers "the stack is deleted"; deletion protection covers "someone calls DeleteTable".
            RemovalPolicy = RemovalPolicy.RETAIN,
            DeletionProtection = true,
        });

        // Sparse index: only items that have GSI1PK/GSI1SK appear in it, i.e. skills waiting for review.
        Table.AddGlobalSecondaryIndex(new GlobalSecondaryIndexProps
        {
            IndexName = DueIndex,
            PartitionKey = Key("GSI1PK"),
            SortKey = Key("GSI1SK"),
            ProjectionType = ProjectionType.ALL,
        });
    }

    private static Amazon.CDK.AWS.DynamoDB.Attribute Key(string name) => new() { Name = name, Type = AttributeType.STRING };
}
