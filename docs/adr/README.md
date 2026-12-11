# Architecture Decision Records

One decision per file, named `NNNN-short-title.md`, with the sections Context / Decision / Consequences / Alternatives. To change a decision, add a new ADR that supersedes the old one, and set the old one's status to `Superseded by ADR-NNNN`. Don't rewrite history.

| ADR | Title | Status |
|---|---|---|
| [0001](0001-serverless-aws-instead-of-the-home-ubuntu-server.md) | Serverless AWS instead of the home Ubuntu server | Accepted |
| [0002](0002-dotnet-10-on-lambda-with-aspnet-core-hosting.md) | .NET 10 on Lambda with ASP.NET Core hosting | Accepted |
| [0003](0003-dynamodb-single-table-instead-of-rds-aurora.md) | DynamoDB single-table instead of RDS/Aurora | Accepted |
| [0004](0004-telegram-webhook-api-gateway-sqs-instead-of-long-polling.md) | Telegram webhook (API Gateway → SQS) instead of long polling | Accepted |
| [0005](0005-s3-vectors-instead-of-opensearch-serverless-for-the-knowledge-base.md) | S3 Vectors instead of OpenSearch Serverless for the Knowledge Base | Accepted |
| [0006](0006-amazon-bedrock-instead-of-the-direct-anthropic-api.md) | Amazon Bedrock instead of the direct Anthropic API | Accepted |
| [0007](0007-pre-generate-exercises-nightly.md) | Pre-generate exercises nightly | Accepted |
| [0008](0008-deterministic-grammar-checking-from-static-tables.md) | Deterministic grammar checking from static tables | Accepted |
| [0009](0009-github-actions-with-oidc-as-the-primary-ci-cd.md) | GitHub Actions with OIDC as the primary CI/CD | Accepted |
| [0010](0010-aws-cdk-in-csharp.md) | AWS CDK in C# | Accepted |
| [0011](0011-pwa-instead-of-a-native-ios-app.md) | PWA instead of a native iOS app | Accepted |
| [0012](0012-port-fsrs-6-from-py-fsrs.md) | Port FSRS-6 from py-fsrs into Domain | Accepted |
| [0013](0013-local-dev-environment-on-intel-mac-with-macos-13.md) | Local development on an Intel Mac with macOS 13; CI does the rest | Superseded by 0014 |
| [0014](0014-local-dev-environment-on-windows-11-with-docker-desktop.md) | Local development on Windows 11 with Docker Desktop (WSL 2); CI does the rest | Accepted |
