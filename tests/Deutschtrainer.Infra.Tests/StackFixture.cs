using Amazon.CDK;
using Amazon.CDK.Assertions;
using Cdklabs.CdkNag;
using Deutschtrainer.Cdk;

namespace Deutschtrainer.Infra.Tests;

/// <summary>Synthesises all stacks once (jsii start-up is slow) with cdk-nag applied, like the real app.</summary>
public sealed class StackFixture : IDisposable
{
    public const string SubjectPrefix = "repo:DrMboga@25281756/Deutschtrainer@1490054433";
    private readonly string _assetDir;

    public BootstrapStack Bootstrap { get; }
    public DataStack Data { get; }
    public ApiStack Api { get; }
    public Template BootstrapTemplate { get; }
    public Template DataTemplate { get; }
    public Template ApiTemplate { get; }

    public StackFixture()
    {
        // The Lambda asset only needs to exist for synthesis; contents are irrelevant here.
        _assetDir = Directory.CreateTempSubdirectory("dt-api-asset").FullName;
        File.WriteAllText(Path.Combine(_assetDir, "Deutschtrainer.Api.dll"), "placeholder");

        var app = new App();
        var env = new Amazon.CDK.Environment { Account = "123456789012", Region = Stacks.Region };

        Bootstrap = new BootstrapStack(app, Stacks.Bootstrap, new BootstrapStackProps
        {
            Env = env, GitHubSubjectPrefix = SubjectPrefix, AlertEmail = "alerts@example.com",
        });
        Data = new DataStack(app, Stacks.Data("dev"), new DataStackProps { Env = env, Stage = "dev" });
        Api = new ApiStack(app, Stacks.Api("dev"), new ApiStackProps
        {
            Env = env, Stage = "dev", Table = Data.Table, ApiAssetPath = _assetDir,
        });

        Validations.Of(app).AddPlugins(new AwsSolutionsChecks(app));
        app.Synth();

        BootstrapTemplate = Template.FromStack(Bootstrap);
        DataTemplate = Template.FromStack(Data);
        ApiTemplate = Template.FromStack(Api);
    }

    public void Dispose() => Directory.Delete(_assetDir, recursive: true);
}

[CollectionDefinition(nameof(StackCollection))]
public sealed class StackCollection : ICollectionFixture<StackFixture>;
