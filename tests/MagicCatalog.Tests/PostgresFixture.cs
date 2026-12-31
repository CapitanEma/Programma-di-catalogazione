using MagicCatalog.Tests;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(PostgresFixture))]

namespace MagicCatalog.Tests;

/// <summary>Un solo server PostgreSQL per tutti i test; ogni test usa un proprio database.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Image = "postgres:18";

    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder(Image).Build();

    public async ValueTask InitializeAsync() => await Container.StartAsync();

    public ValueTask DisposeAsync() => Container.DisposeAsync();
}
