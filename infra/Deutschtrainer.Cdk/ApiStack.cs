using Amazon.CDK;
using Amazon.CDK.AWS.Apigatewayv2;
using Amazon.CDK.AWS.DynamoDB;
using Amazon.CDK.AWS.IAM;
using Amazon.CDK.AWS.Lambda;
using Amazon.CDK.AWS.Logs;
using Amazon.CDK.AwsApigatewayv2Integrations;
using Constructs;

namespace Deutschtrainer.Cdk;

public sealed class ApiStackProps : StackProps
{
    public required string Stage { get; init; }

    public required ITable Table { get; init; }

    /// <summary>Folder with the output of <c>dotnet publish -r linux-arm64</c> for Deutschtrainer.Api.</summary>
    public required string ApiAssetPath { get; init; }
}

public sealed class ApiStack : Stack
{
    public Function Function { get; }
    public HttpApi Api { get; }

    public ApiStack(Construct scope, string id, ApiStackProps props) : base(scope, id, props)
    {
        var name = $"deutschtrainer-{props.Stage}-api";

        // Explicit log group: retention defaults to "never expire" otherwise.
        var logGroup = new LogGroup(this, "ApiLogGroup", new LogGroupProps
        {
            LogGroupName = $"/aws/lambda/{name}",
            Retention = RetentionDays.TWO_WEEKS,
            RemovalPolicy = RemovalPolicy.DESTROY,
        });

        // Own execution role instead of the AWSLambdaBasicExecutionRole managed policy (cdk-nag IAM4).
        var role = new Role(this, "ApiFunctionRole", new RoleProps
        {
            AssumedBy = new ServicePrincipal("lambda.amazonaws.com"),
            Description = $"Execution role of {name}",
        });
        // logs:CreateLogStream + logs:PutLogEvents on this log group only.
        // Don't hand-build the ARN: the CloudFormation Arn attribute of a log group already ends in ":*",
        // so "{LogGroupArn}:log-stream:*" matches nothing and every log write is silently denied.
        logGroup.GrantWrite(role);
        Validations.Of(role).Acknowledge(new Acknowledgment
        {
            Id = "AwsSolutions-IAM5",
            Reason = "Log stream names are created at runtime; the wildcard is scoped to this function's own log group.",
        });

        // Exactly what the review use cases call. TransactWriteItems has no action of its own: it is authorised
        // as PutItem + UpdateItem. Not table.Grant…: that also allows "<table>/index/*" (cdk-nag IAM5).
        role.AddToPolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "ReviewTable",
            Actions = ["dynamodb:GetItem", "dynamodb:PutItem", "dynamodb:UpdateItem", "dynamodb:Query"],
            Resources = [props.Table.TableArn],
        }));
        role.AddToPolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "DueIndex",
            Actions = ["dynamodb:Query"],
            Resources = [$"{props.Table.TableArn}/index/{DataStack.DueIndex}"],
        }));

        Function = new Function(this, "ApiFunction", new FunctionProps
        {
            FunctionName = name,
            Runtime = Runtime.DOTNET_10,
            Architecture = Architecture.ARM_64,
            // Executable-assembly mode: the handler is just the assembly name (case-sensitive on Linux).
            Handler = "Deutschtrainer.Api",
            Code = Code.FromAsset(props.ApiAssetPath),
            MemorySize = 1024,
            Timeout = Duration.Seconds(15),
            Role = role,
            LogGroup = logGroup,
            Environment = new Dictionary<string, string>
            {
                ["ASPNETCORE_ENVIRONMENT"] = props.Stage == "prod" ? "Production" : "Development",
                ["DEUTSCHTRAINER_STAGE"] = props.Stage,
                ["DEUTSCHTRAINER_TABLE"] = props.Table.TableName,
            },
        });

        var accessLogs = new LogGroup(this, "HttpApiAccessLogs", new LogGroupProps
        {
            Retention = RetentionDays.TWO_WEEKS,
            RemovalPolicy = RemovalPolicy.DESTROY,
        });

        // HTTP API (v2) with a catch-all route: ASP.NET Core does the routing inside the Lambda.
        Api = new HttpApi(this, "HttpApi", new HttpApiProps
        {
            ApiName = name,
            DefaultIntegration = new HttpLambdaIntegration("ApiIntegration", Function),
            CreateDefaultStage = false,
        });
        var stage = new HttpStage(this, "DefaultStage", new HttpStageProps
        {
            HttpApi = Api,
            StageName = "$default",
            AutoDeploy = true,
            Throttle = new ThrottleSettings { RateLimit = 20, BurstLimit = 40 },
        });

        // Access logs via the L1 escape hatch: a C# class implementing the L2 IAccessLogSettings
        // interface is not marshalled through jsii, so the setting would silently be dropped.
        var cfnStage = (CfnStage)stage.Node.DefaultChild!;
        cfnStage.AccessLogSettings = new CfnStage.AccessLogSettingsProperty
        {
            DestinationArn = accessLogs.LogGroupArn,
            Format = AccessLogFormat,
        };

        if (Api.Node.TryFindChild("DefaultRoute") is IConstruct route)
        {
            Validations.Of(route).Acknowledge(new Acknowledgment
            {
                Id = "AwsSolutions-APIG4",
                Reason = "Phase 0 exposes only /health. The Cognito JWT authorizer arrives with the review endpoints later in Phase 1 (SPEC §10).",
            });
        }

        _ = new CfnOutput(this, "ApiUrl", new CfnOutputProps { Value = Api.ApiEndpoint });
        _ = new CfnOutput(this, "FunctionName", new CfnOutputProps { Value = Function.FunctionName });
    }

    /// <summary>One JSON object per request, using HTTP API <c>$context</c> variables (they differ from REST API ones).</summary>
    private const string AccessLogFormat =
        """{"requestId":"$context.requestId","ip":"$context.identity.sourceIp","requestTime":"$context.requestTime","routeKey":"$context.routeKey","status":"$context.status","protocol":"$context.protocol","responseLength":"$context.responseLength","integrationLatency":"$context.integrationLatency","integrationError":"$context.integrationErrorMessage"}""";
}
