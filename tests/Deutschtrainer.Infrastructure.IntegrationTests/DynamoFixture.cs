using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.Runtime;
using Testcontainers.DynamoDb;

[assembly: Trait("Category", "Integration")]
[assembly: AssemblyFixture(typeof(Deutschtrainer.Infrastructure.IntegrationTests.DynamoFixture))]

namespace Deutschtrainer.Infrastructure.IntegrationTests;

/// <summary>DynamoDB Local in Docker, with the same keys and index as DataStack (asserted in DataStackTests).</summary>
public sealed class DynamoFixture : IAsyncLifetime
{
    public const string TableName = "Deutschtrainer-test";

    private readonly DynamoDbContainer _container = new DynamoDbBuilder("amazon/dynamodb-local:3.1.0").Build();

    public IAmazonDynamoDB Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        Client = new AmazonDynamoDBClient(
            new BasicAWSCredentials("local", "local"),
            new AmazonDynamoDBConfig { ServiceURL = _container.GetConnectionString(), AuthenticationRegion = "eu-central-1" });

        await Client.CreateTableAsync(new CreateTableRequest
        {
            TableName = TableName,
            BillingMode = BillingMode.PAY_PER_REQUEST,
            AttributeDefinitions =
            [
                .. new[] { "PK", "SK", "GSI1PK", "GSI1SK" }.Select(n => new AttributeDefinition(n, ScalarAttributeType.S)),
            ],
            KeySchema = Keys("PK", "SK"),
            GlobalSecondaryIndexes =
            [
                new GlobalSecondaryIndex
                {
                    IndexName = "GSI1",
                    KeySchema = Keys("GSI1PK", "GSI1SK"),
                    Projection = new Projection { ProjectionType = ProjectionType.ALL },
                },
            ],
        });
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        await _container.DisposeAsync();
    }

    private static List<KeySchemaElement> Keys(string partitionKey, string sortKey) =>
        [new(partitionKey, KeyType.HASH), new(sortKey, KeyType.RANGE)];
}
