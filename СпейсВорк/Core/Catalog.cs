using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace SpaceWork.Core;

internal static class Catalog
{
    private sealed record CatalogJson(RateJson[] Rates, SpaceJson[] Spaces);
    private sealed record RateJson(string Name, long HourlyPriceKopecks);
    private sealed record SpaceJson(string Name, string Kind, int Capacity, double MapX, double MapY, string Rate);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static string Name(string? value)
    {
        var name = value?.Trim() ?? "";
        if (name.Length is < 1 or > 100 || name.Any(char.IsControl) || name.IndexOfAny(['<', '>']) >= 0)
            throw new PracticeException("Введите имя или название длиной до 100 символов без угловых скобок.");
        return name;
    }

    internal static void SaveRate(SqliteConnection db, SqliteTransaction tx, Rate rate)
    {
        if (rate.HourlyPriceKopecks is < 0 or > 100000000)
            throw new PracticeException("Цена за час должна быть от 0 до 1 000 000 рублей.");
        var args = rate with { Name = Name(rate.Name) };
        var count = db.Execute(rate.Id == 0
            ? "INSERT INTO rates(name,hourly_price_kopecks) VALUES (@Name,@HourlyPriceKopecks)"
            : "UPDATE rates SET name=@Name,hourly_price_kopecks=@HourlyPriceKopecks WHERE id=@Id", args, tx);
        if (count != 1) throw new PracticeException("Тариф не найден.", 404);
    }

    internal static void SaveSpace(SqliteConnection db, SqliteTransaction tx, long id, string name, string kind,
        int capacity, double mapX, double mapY, long rateId)
    {
        name = Name(name);
        if (kind is not ("desk" or "meeting_room") || capacity < 1)
            throw new PracticeException("Проверьте тип и вместимость места.");
        if (!(mapX >= 0 && mapX <= 100 && mapY >= 0 && mapY <= 100))
            throw new PracticeException("Координаты карты должны быть от 0 до 100.");
        var count = db.Execute(id == 0
            ? """
              INSERT INTO spaces(name,kind,capacity,map_x,map_y,rate_id)
              VALUES (@name,@kind,@capacity,@mapX,@mapY,@rateId)
              """
            : """
              UPDATE spaces SET name=@name,kind=@kind,capacity=@capacity,map_x=@mapX,map_y=@mapY,
                  rate_id=@rateId WHERE id=@id
              """, new { id, name, kind, capacity, mapX, mapY, rateId }, tx);
        if (count != 1) throw new PracticeException("Место не найдено.", 404);
    }

    internal static ImportResult Load(SqliteConnection db, SqliteTransaction tx, string json)
    {
        CatalogJson? data;
        try
        {
            data = JsonSerializer.Deserialize<CatalogJson>(json ?? "", Options);
        }
        catch (JsonException)
        {
            throw new PracticeException("Проверьте формат JSON и обязательные поля каталога.");
        }
        if (data == null || data.Rates.Length == 0 || data.Spaces.Length == 0 ||
            data.Rates.Any(r => r == null) || data.Spaces.Any(s => s == null))
            throw new PracticeException("В файле нужны тарифы и места.");

        var rateIds = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        const string findRate = "SELECT id FROM rates WHERE name=@name";
        foreach (var rate in data.Rates)
        {
            string name = Name(rate.Name);
            if (rateIds.ContainsKey(name)) throw new PracticeException("Повторяется название тарифа.");
            long id = db.ExecuteScalar<long>(findRate, new { name }, tx);
            SaveRate(db, tx, new Rate(id, name, rate.HourlyPriceKopecks));
            rateIds.Add(name, db.ExecuteScalar<long>(findRate, new { name }, tx));
        }
        foreach (var space in data.Spaces)
        {
            string name = Name(space.Name);
            if (!names.Add(name)) throw new PracticeException("Повторяется название места.");
            if (!rateIds.TryGetValue(Name(space.Rate), out long rateId))
                throw new PracticeException("Тариф для места отсутствует в файле.");
            long id = db.ExecuteScalar<long>("SELECT id FROM spaces WHERE name=@name", new { name }, tx);
            SaveSpace(db, tx, id, name, space.Kind, space.Capacity, space.MapX, space.MapY, rateId);
        }
        return new ImportResult(data.Rates.Length, data.Spaces.Length);
    }
}
