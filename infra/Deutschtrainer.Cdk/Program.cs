using Amazon.CDK;
using Cdklabs.CdkNag;
using Deutschtrainer.Cdk;

var app = new App();

string? Ctx(string key) => app.Node.TryGetContext(key) as string;

var stage = Ctx("stage") ?? throw new InvalidOperationException("Missing context: -c stage=<dev|prod>");
var githubSubjectPrefix = Ctx("githubSubjectPrefix") ?? throw new InvalidOperationException("Missing context: githubSubjectPrefix");

// Account comes from the active credentials (your SSO profile locally, the OIDC role in CI).
// It is never committed to the repo.
var env = new Amazon.CDK.Environment
{
    Account = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_ACCOUNT"),
    Region = Stacks.Region,
};

// Account-level stack, deployed by hand once (chicken-and-egg: it creates the role CI deploys with).
// Only synthesised when the alert email is passed, so the email never has to live in GitHub:
//   cdk deploy Deutschtrainer-Bootstrap -c alertEmail=you@example.com
var alertEmail = Ctx("alertEmail");
if (alertEmail is not null)
{
    _ = new BootstrapStack(app, Stacks.Bootstrap, new BootstrapStackProps
    {
        Env = env,
        GitHubSubjectPrefix = githubSubjectPrefix,
        AlertEmail = alertEmail,
        Description = "Deutschtrainer account bootstrap: GitHub OIDC roles and budget alert",
    });
}

var data = new DataStack(app, Stacks.Data(stage), new DataStackProps
{
    Env = env,
    Stage = stage,
    Description = $"Deutschtrainer data ({stage})",
});

_ = new ApiStack(app, Stacks.Api(stage), new ApiStackProps
{
    Env = env,
    Stage = stage,
    Table = data.Table,
    ApiAssetPath = Ctx("apiAssetPath") ?? throw new InvalidOperationException("Missing context: apiAssetPath"),
    Description = $"Deutschtrainer API ({stage})",
});

Tags.Of(app).Add("project", "deutschtrainer");
// cdk-nag v3 runs as a CDK policy-validation plugin: any unacknowledged finding fails `cdk synth`.
Validations.Of(app).AddPlugins(new AwsSolutionsChecks(app, new NagPackProps { Verbose = true }));

app.Synth();
