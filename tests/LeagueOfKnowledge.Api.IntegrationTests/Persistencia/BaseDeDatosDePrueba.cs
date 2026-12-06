using LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;
using LeagueOfKnowledge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeagueOfKnowledge.Api.IntegrationTests.Persistencia;

/// <summary>
/// Una base nueva por test dentro del mismo contenedor, con la migración aplicada: los tests no comparten datos
/// (todas las partidas sintéticas tienen a la misma cuenta analizada).
/// </summary>
public sealed class BaseDeDatosDePrueba
{
    private readonly string _connectionString;

    private BaseDeDatosDePrueba(string connectionString) => _connectionString = connectionString;

    public static async Task<BaseDeDatosDePrueba> CrearAsync(PostgresFixture postgres)
    {
        var builder = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = $"lok_{Guid.NewGuid():N}" };
        var baseDeDatos = new BaseDeDatosDePrueba(builder.ConnectionString);
        await using var contexto = baseDeDatos.NuevoContexto();
        await contexto.Database.MigrateAsync();
        return baseDeDatos;
    }

    /// <summary>Un contexto nuevo por operación, como un scope por request: lo leído no viene del change tracker.</summary>
    public LeagueOfKnowledgeDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<LeagueOfKnowledgeDbContext>().UseNpgsql(_connectionString).Options);
}
