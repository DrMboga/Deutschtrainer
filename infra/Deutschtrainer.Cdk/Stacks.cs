namespace Deutschtrainer.Cdk;

internal static class Stacks
{
    public const string Region = "eu-central-1";
    public const string Bootstrap = "Deutschtrainer-Bootstrap";

    /// <summary>Default qualifier of the CDKToolkit bootstrap stack (cdk-hnb659fds-*-roles).</summary>
    public const string CdkQualifier = "hnb659fds";

    public static string Data(string stage) => $"Deutschtrainer-{stage}-Data";

    /// <summary>DynamoDB table name. It includes the stage because dev and prod share one account.</summary>
    public static string Table(string stage) => $"Deutschtrainer-{stage}";

    public static string Api(string stage) => $"Deutschtrainer-{stage}-Api";
}
