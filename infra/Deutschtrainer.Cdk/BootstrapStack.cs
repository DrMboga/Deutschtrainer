using Amazon.CDK;
using Amazon.CDK.AWS.Budgets;
using Amazon.CDK.AWS.IAM;
using Constructs;

namespace Deutschtrainer.Cdk;

public sealed class BootstrapStackProps : StackProps
{
    /// <summary>
    /// Prefix of the GitHub OIDC <c>sub</c> claim, without the trailing context. GitHub issues immutable subjects
    /// that pin the owner and repo IDs, e.g. <c>repo:Owner@123/Repo@456</c>: a deleted and re-created repo with the
    /// same name gets new IDs and cannot assume the roles. Check with <c>gh api repos/OWNER/REPO/actions/oidc/customization/sub</c>.
    /// </summary>
    public required string GitHubSubjectPrefix { get; init; }

    public required string AlertEmail { get; init; }

    /// <summary>Monthly budget in USD (SPEC §6).</summary>
    public double BudgetUsd { get; init; } = 5;
}

/// <summary>
/// Account-level resources a human deploys once with admin rights:
/// the GitHub OIDC identity provider, the CI roles, and the cost alert.
/// </summary>
public sealed class BootstrapStack : Stack
{
    public const string GitHubOidcHost = "token.actions.githubusercontent.com";
    public const string DeployRoleName = "deutschtrainer-github-deploy-dev";
    public const string PrDiffRoleName = "deutschtrainer-github-pr-diff";

    public Role DeployRole { get; }
    public Role PrDiffRole { get; }

    public BootstrapStack(Construct scope, string id, BootstrapStackProps props) : base(scope, id, props)
    {
        // The IAM OIDC provider tells STS to trust JWTs signed by GitHub Actions.
        // L1 on purpose: the L2 OpenIdConnectProvider uses a custom-resource Lambda; the native resource needs none.
        var provider = new CfnOIDCProvider(this, "GitHubOidcProvider", new CfnOIDCProviderProps
        {
            Url = $"https://{GitHubOidcHost}",
            ClientIdList = ["sts.amazonaws.com"],
        });

        // Merge to main → job runs in GitHub Environment "dev" → may deploy.
        DeployRole = GitHubRole("GitHubDeployDevRole", DeployRoleName, provider, props.GitHubSubjectPrefix,
            subject: "environment:dev",
            description: "GitHub Actions (environment dev) deploys CDK stacks via the CDK bootstrap roles",
            cdkRoles: ["deploy", "file-publishing", "image-publishing", "lookup"]);

        // Pull requests → read-only lookup role, enough for `cdk diff --method=template`.
        PrDiffRole = GitHubRole("GitHubPrDiffRole", PrDiffRoleName, provider, props.GitHubSubjectPrefix,
            subject: "pull_request",
            description: "GitHub Actions (pull requests) runs cdk diff via the read-only CDK lookup role",
            cdkRoles: ["lookup"]);

        _ = new CfnBudget(this, "MonthlyCostBudget", new CfnBudgetProps
        {
            Budget = new CfnBudget.BudgetDataProperty
            {
                BudgetName = "deutschtrainer-monthly",
                BudgetType = "COST",
                TimeUnit = "MONTHLY",
                BudgetLimit = new CfnBudget.SpendProperty { Amount = props.BudgetUsd, Unit = "USD" },
            },
            NotificationsWithSubscribers = new object[]
            {
                Alert("ACTUAL", 80, props.AlertEmail),
                Alert("ACTUAL", 100, props.AlertEmail),
                Alert("FORECASTED", 100, props.AlertEmail),
            },
        });

        _ = new CfnOutput(this, "DeployRoleArn", new CfnOutputProps { Value = DeployRole.RoleArn });
        _ = new CfnOutput(this, "PrDiffRoleArn", new CfnOutputProps { Value = PrDiffRole.RoleArn });
    }

    private Role GitHubRole(string id, string roleName, CfnOIDCProvider provider, string subjectPrefix,
        string subject, string description, string[] cdkRoles)
    {
        var principal = new WebIdentityPrincipal(provider.AttrArn, new Dictionary<string, object>
        {
            // Both conditions are exact matches: no wildcards, so no other repo, branch or event can assume the role.
            ["StringEquals"] = new Dictionary<string, object>
            {
                [$"{GitHubOidcHost}:aud"] = "sts.amazonaws.com",
                [$"{GitHubOidcHost}:sub"] = $"{subjectPrefix}:{subject}",
            },
        });

        var role = new Role(this, id, new RoleProps
        {
            RoleName = roleName,
            AssumedBy = principal,
            Description = description,
            MaxSessionDuration = Duration.Hours(1),
        });

        // The only permission: assume the specific CDK bootstrap roles. Those do the real work.
        role.AddToPolicy(new PolicyStatement(new PolicyStatementProps
        {
            Sid = "AssumeCdkBootstrapRoles",
            Actions = ["sts:AssumeRole", "sts:TagSession"],
            Resources = cdkRoles
                .Select(r => $"arn:{Aws.PARTITION}:iam::{Aws.ACCOUNT_ID}:role/cdk-{Stacks.CdkQualifier}-{r}-role-{Aws.ACCOUNT_ID}-{Aws.REGION}")
                .ToArray(),
        }));

        return role;
    }

    private static CfnBudget.NotificationWithSubscribersProperty Alert(string type, double percent, string email) => new()
    {
        Notification = new CfnBudget.NotificationProperty
        {
            NotificationType = type,
            ComparisonOperator = "GREATER_THAN",
            Threshold = percent,
            ThresholdType = "PERCENTAGE",
        },
        Subscribers = new object[] { new CfnBudget.SubscriberProperty { SubscriptionType = "EMAIL", Address = email } },
    };
}
