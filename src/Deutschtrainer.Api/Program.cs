using Deutschtrainer.Api;

var builder = WebApplication.CreateSlimBuilder(args);

// On Lambda this swaps Kestrel for the API Gateway HTTP API (payload 2.0) adapter.
// Locally (no AWS_LAMBDA_FUNCTION_NAME env var) it is a no-op and Kestrel serves requests.
builder.Services.AddAWSLambdaHosting(LambdaEventSource.HttpApi);

var app = builder.Build();

app.MapHealthEndpoints();

app.Run();

/// <summary>Entry point, exposed for <c>WebApplicationFactory</c> in tests.</summary>
public partial class Program;
