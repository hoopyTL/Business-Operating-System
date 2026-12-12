namespace QTKD.IntegrationTests.Infrastructure;

// Gom nhóm toàn bộ integration tests chạy tuần tự trên cùng một database qtkd_test
[CollectionDefinition(Name)]
public sealed class PostgresIntegrationFixtureDefinition : ICollectionFixture<QtkdWebApplicationFactory>
{
    public const string Name = "PostgresIntegration";
}
