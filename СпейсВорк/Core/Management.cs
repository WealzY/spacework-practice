using Dapper;
using Microsoft.Data.Sqlite;

namespace SpaceWork.Core;

public sealed partial class Session
{
    private void RequireAdmin()
    {
        if (!User.IsAdmin) throw new PracticeException("Требуются права администратора.", 403);
    }

    /// <summary>Показывает доступные тарифы на аренду.</summary>
    public List<Rate> Rates()
    {
        using var db = _workspace.Open();
        return db.Query<Rate>("SELECT id, name, hourly_price_kopecks AS HourlyPriceKopecks FROM rates ORDER BY id").AsList();
    }

    /// <summary>Добавляет тариф или меняет стоимость для новых бронирований.</summary>
    public void SaveRate(Rate rate)
    {
        RequireAdmin();
        _workspace.Write((db, tx) =>
        {
            Catalog.SaveRate(db, tx, rate);
            return true;
        });
    }

    /// <summary>Добавляет место или меняет его данные и положение на карте.</summary>
    public void SaveSpace(long id, string name, string kind, int capacity, double mapX, double mapY, long rateId)
    {
        RequireAdmin();
        _workspace.Write((db, tx) =>
        {
            Catalog.SaveSpace(db, tx, id, name, kind, capacity, mapX, mapY, rateId);
            return true;
        });
    }

    /// <summary>Обновляет весь переданный каталог в одной транзакции.</summary>
    public ImportResult Import(string json)
    {
        RequireAdmin();
        return _workspace.Write((db, tx) => Catalog.Load(db, tx, json));
    }

    /// <summary>Список клиентов для выдачи абонемента.</summary>
    public List<User> Clients()
    {
        RequireAdmin();
        using var db = _workspace.Open();
        return db.Query<(long Id, string Name, string Email)>("""
            SELECT u.id, u.name, u.email FROM users u
            JOIN roles r ON r.id=u.role_id WHERE r.name='client' ORDER BY u.name
            """).Select(row => new User(row.Id, row.Name, row.Email, false)).ToList();
    }

    /// <summary>Возвращает условия абонементов.</summary>
    public List<Plan> Plans()
    {
        using var db = _workspace.Open();
        return db.Query<(long Id, string Name, int Days, int Discount)>("""
            SELECT id,name,duration_days,discount_percent FROM membership_plans ORDER BY id
            """).Select(p => new Plan(p.Id, p.Name, p.Days, p.Discount)).ToList();
    }

    /// <summary>Сохраняет тип абонемента и размер скидки.</summary>
    public void SavePlan(Plan plan)
    {
        RequireAdmin();
        if (plan.DurationDays is < 1 or > 3650 || plan.DiscountPercent is < 0 or > 100)
            throw new PracticeException("Срок должен быть от 1 до 3650 дней, скидка от 0 до 100 %.");
        var args = plan with { Name = Catalog.Name(plan.Name) };
        int count = _workspace.Write((db, tx) => db.Execute(plan.Id == 0
            ? "INSERT INTO membership_plans(name,duration_days,discount_percent) VALUES (@Name,@DurationDays,@DiscountPercent)"
            : "UPDATE membership_plans SET name=@Name,duration_days=@DurationDays,discount_percent=@DiscountPercent WHERE id=@Id",
            args, tx));
        if (count == 0) throw new PracticeException("Вид абонемента не найден.", 404);
    }

    /// <summary>Выдаёт клиенту абонемент. Первый и последний день включены.</summary>
    public void Issue(long userId, long planId, DateOnly startsOn)
    {
        RequireAdmin();
        _workspace.Write((db, tx) =>
        {
            var days = db.ExecuteScalar<int>("SELECT duration_days FROM membership_plans WHERE id=@planId", new { planId }, tx);
            if (days < 1) throw new PracticeException("Вид абонемента не найден.", 404);
            if (startsOn.DayNumber > DateOnly.MaxValue.DayNumber - days + 1)
                throw new PracticeException("Проверьте дату начала абонемента.");
            var start = startsOn.ToString("yyyy-MM-dd");
            var end = startsOn.AddDays(days - 1).ToString("yyyy-MM-dd");
            if (!db.ExecuteScalar<bool>("""
                SELECT EXISTS(SELECT 1 FROM users u JOIN roles r ON r.id=u.role_id
                              WHERE u.id=@userId AND r.name='client')
                """, new { userId }, tx))
                throw new PracticeException("Клиент не найден.", 404);
            if (db.ExecuteScalar<bool>("""
                SELECT EXISTS(SELECT 1 FROM memberships WHERE user_id=@userId AND plan_id=@planId
                              AND starts_on<=@end AND ends_on>=@start)
                """, new { userId, planId, start, end }, tx))
                throw new PracticeException("Такой абонемент уже есть на выбранные даты.", 409);
            return db.Execute("""
                INSERT INTO memberships(user_id,plan_id,starts_on,ends_on) VALUES (@userId,@planId,@start,@end)
                """, new { userId, planId, start, end }, tx);
        });
    }

    /// <summary>Показывает сроки и скидки по абонементам текущего клиента.</summary>
    public List<Membership> Memberships()
    {
        using var db = _workspace.Open();
        return db.Query<(long Id, string Name, string Start, string End, int Discount)>("""
            SELECT m.id,p.name,m.starts_on,m.ends_on,p.discount_percent FROM memberships m
            JOIN membership_plans p ON p.id=m.plan_id WHERE m.user_id=@Id ORDER BY m.ends_on DESC
            """, new { User.Id }).Select(row => new Membership(row.Id, User.Id, row.Name,
                DateOnly.ParseExact(row.Start, "yyyy-MM-dd"), DateOnly.ParseExact(row.End, "yyyy-MM-dd"),
                row.Discount)).ToList();
    }

    /// <summary>При первом входе администратора за день сохраняет снимок рядом с базой.</summary>
    public void BackupForToday()
    {
        RequireAdmin();
        using var db = _workspace.Open();
        var path = db.DataSource;
        if (string.IsNullOrEmpty(path)) return;
        var folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "backups");
        var day = _workspace.Clock.GetUtcNow().AddHours(3);
        var file = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(path)}-{day:yyyy-MM-dd}.db");
        if (File.Exists(file)) return;
        Directory.CreateDirectory(folder);
        Backup(file);
    }

    /// <summary>Создаёт независимую согласованную копию файла SQLite.</summary>
    public void Backup(string destinationPath)
    {
        RequireAdmin();
        string path = Path.GetFullPath(destinationPath);
        if (File.Exists(path)) throw new PracticeException("Выберите новое имя для резервной копии.");
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var source = _workspace.Open())
            using (var backup = new SqliteConnection(new SqliteConnectionStringBuilder
                   { DataSource = temporary, Pooling = false }.ToString()))
            {
                backup.Open();
                source.BackupDatabase(backup);
            }
            File.Move(temporary, path);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>Формирует отчёт по всем бронированиям в формате XLSX.</summary>
    public byte[] ExportReport()
    {
        RequireAdmin();
        return Report.Create(Bookings());
    }
}
