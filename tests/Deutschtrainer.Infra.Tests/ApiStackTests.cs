using Amazon.CDK.Assertions;

namespace Deutschtrainer.Infra.Tests;

[Collection(nameof(StackCollection))]
public sealed class ApiStackTests(StackFixture fx)
{
    [Fact]
    public void Lambda_runs_dotnet10_on_arm64_with_1024_MB()
    {
        fx.ApiTemplate.HasResourceProperties("AWS::Lambda::Function", new Dictionary<string, object>
        {
            ["FunctionName"] = "deutschtrainer-dev-api",
            ["Runtime"] = "dotnet10",
            ["Architectures"] = new[] { "arm64" },
            ["Handler"] = "Deutschtrainer.Api",
            ["MemorySize"] = 1024,
        });
    }

    [Fact]
    public void Every_log_group_has_a_retention()
    {
        var groups = fx.ApiTemplate.FindResources("AWS::Logs::LogGroup");
        Assert.NotEmpty(groups);
        foreach (var (name, group) in groups)
        {
            var json = System.Text.Json.JsonSerializer.Serialize(group);
            Assert.True(json.Contains("\"RetentionInDays\":14", StringComparison.Ordinal), $"{name} has no 14-day retention");
        }
    }

    [Fact]
    public void Http_api_has_default_stage_with_access_logs_and_throttling()
    {
        fx.ApiTemplate.ResourceCountIs("AWS::ApiGatewayV2::Api", 1);
        fx.ApiTemplate.HasResourceProperties("AWS::ApiGatewayV2::Api", Match.ObjectLike(new Dictionary<string, object>
        {
            ["ProtocolType"] = "HTTP",
        }));
        fx.ApiTemplate.HasResourceProperties("AWS::ApiGatewayV2::Stage", Match.ObjectLike(new Dictionary<string, object>
        {
            ["StageName"] = "$default",
            ["AutoDeploy"] = true,
            ["AccessLogSettings"] = Match.ObjectLike(new Dictionary<string, object>()),
            ["DefaultRouteSettings"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["ThrottlingRateLimit"] = 20,
            }),
        }));
    }

    [Fact]
    public void No_IAM_statement_uses_a_wildcard_action()
    {
        foreach (var template in new[] { fx.ApiTemplate, fx.BootstrapTemplate })
        {
            var json = System.Text.Json.JsonSerializer.Serialize(template.ToJSON());
            Assert.DoesNotContain("\"Action\":\"*\"", json, StringComparison.Ordinal);
            Assert.DoesNotContain(":*\"", json.Replace("log-stream:*\"", "", StringComparison.Ordinal)
                .Replace("\"logs:", "", StringComparison.Ordinal), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Outputs_the_api_url()
    {
        fx.ApiTemplate.HasOutput("ApiUrl", new Dictionary<string, object>());
    }
}
