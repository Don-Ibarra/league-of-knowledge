using Testcontainers.PostgreSql;

namespace LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;

/// <summary>PostgreSQL 17 real en Docker, igual al del compose (spec §10.5).</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _contenedor.GetConnectionString();

    public Task InitializeAsync() => _contenedor.StartAsync();

    public Task DisposeAsync() => _contenedor.DisposeAsync().AsTask();
}
