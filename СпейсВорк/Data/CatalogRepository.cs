using Dapper;
using Microsoft.Data.Sqlite;
using SpaceWork.Models;

namespace SpaceWork.Data;

/// <summary>Читает каталог рабочих мест и переговорных из SQLite.</summary>
public sealed class CatalogRepository
{
    private readonly string _connectionString;

    public CatalogRepository(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();
    }

    /// <summary>Возвращает места вместе с их почасовыми тарифами.</summary>
    public async Task<IReadOnlyList<Space>> GetSpacesAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT s.name AS Name,
                   s.kind AS Kind,
                   s.capacity AS Capacity,
                   r.name AS RateName,
                   r.hourly_price_kopecks AS HourlyPriceKopecks
            FROM spaces AS s
            JOIN rates AS r ON r.id = s.rate_id
            ORDER BY s.kind, s.name
            """;

        using var connection = new SqliteConnection(_connectionString);
        var command = new CommandDefinition(sql, cancellationToken: cancellationToken);
        var spaces = await connection.QueryAsync<Space>(command);
        return spaces.AsList();
    }
}
