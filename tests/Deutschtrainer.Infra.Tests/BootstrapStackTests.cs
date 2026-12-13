using Amazon.CDK.Assertions;
using Deutschtrainer.Cdk;

namespace Deutschtrainer.Infra.Tests;

[Collection(nameof(StackCollection))]
public sealed class BootstrapStackTests(StackFixture fx)
{
    [Fact]
    public void Registers_the_GitHub_OIDC_provider()
    {
        fx.BootstrapTemplate.HasResourceProperties("AWS::IAM::OIDCProvider", new Dictionary<string, object>
        {
            ["Url"] = "https://token.actions.githubusercontent.com",
            ["ClientIdList"] = new[] { "sts.amazonaws.com" },
        });
    }

    [Theory]
    [InlineData(BootstrapStack.DeployRoleName, "environment:dev")]
    [InlineData(BootstrapStack.PrDiffRoleName, "pull_request")]
    public void Role_trusts_only_this_repo_with_an_exact_subject(string roleName, string subject)
    {
        fx.BootstrapTemplate.HasResourceProperties("AWS::IAM::Role", Match.ObjectLike(new Dictionary<string, object>
        {
            ["RoleName"] = roleName,
            ["AssumeRolePolicyDocument"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["Statement"] = new object[]
                {
                    Match.ObjectLike(new Dictionary<string, object>
                    {
                        ["Action"] = "sts:AssumeRoleWithWebIdentity",
                        ["Condition"] = new Dictionary<string, object>
                        {
                            ["StringEquals"] = new Dictionary<string, object>
                            {
                                ["token.actions.githubusercontent.com:aud"] = "sts.amazonaws.com",
                                ["token.actions.githubusercontent.com:sub"] = $"{StackFixture.SubjectPrefix}:{subject}",
                            },
                        },
                    }),
                },
            }),
        }));
    }

    [Fact]
    public void Trust_policies_never_use_StringLike()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(fx.BootstrapTemplate.ToJSON());
        Assert.DoesNotContain("StringLike", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Pr_role_may_assume_only_the_lookup_role()
    {
        var policies = fx.BootstrapTemplate.FindResources("AWS::IAM::Policy");
        var prPolicy = policies.Single(p => System.Text.Json.JsonSerializer.Serialize(p.Value).Contains("GitHubPrDiffRole", StringComparison.Ordinal));
        var json = System.Text.Json.JsonSerializer.Serialize(prPolicy.Value);

        Assert.Contains("cdk-hnb659fds-lookup-role-", json, StringComparison.Ordinal);
        Assert.DoesNotContain("deploy-role", json, StringComparison.Ordinal);
        Assert.DoesNotContain("file-publishing", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Budget_is_five_dollars_monthly_with_three_email_alerts()
    {
        fx.BootstrapTemplate.ResourceCountIs("AWS::Budgets::Budget", 1);
        fx.BootstrapTemplate.HasResourceProperties("AWS::Budgets::Budget", Match.ObjectLike(new Dictionary<string, object>
        {
            ["Budget"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["BudgetType"] = "COST",
                ["TimeUnit"] = "MONTHLY",
                ["BudgetLimit"] = new Dictionary<string, object> { ["Amount"] = 5, ["Unit"] = "USD" },
            }),
        }));

        var budget = fx.BootstrapTemplate.FindResources("AWS::Budgets::Budget").Single().Value;
        var json = System.Text.Json.JsonSerializer.Serialize(budget);
        Assert.Equal(3, json.Split("alerts@example.com").Length - 1);
    }
}
