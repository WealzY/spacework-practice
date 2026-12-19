using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;

namespace SpaceWork.Core;

/// <summary>Операции с бронированиями от имени вошедшего пользователя.</summary>
public sealed partial class Session
{
    private readonly Workspace _workspace;
    public User User { get; }

    internal Session(Workspace workspace, User user)
    {
        _workspace = workspace;
        User = user;
    }

    private static DateTime Moscow(DateTime input)
    {
        if (input.Year is < 1900 or > 9998) throw new PracticeException("Проверьте год бронирования.");
        var local = input.Kind == DateTimeKind.Unspecified ? input : input.ToUniversalTime().AddHours(3);
        return DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
    }

    private static string ToDatabase(DateTime moscow) =>
        moscow.AddHours(-3).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static DateTime FromDatabase(string value) =>
        DateTime.ParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture).AddHours(3);

    private static void CheckInterval(DateTime start, DateTime end)
    {
        if (start.Ticks % TimeSpan.TicksPerMinute != 0 || end.Ticks % TimeSpan.TicksPerMinute != 0)
            throw new PracticeException("Укажите время с точностью до минуты.");
        if (end <= start || (end - start).TotalMinutes > int.MaxValue)
            throw new PracticeException("Конец брони должен быть позже начала. Проверьте даты.");
    }

    /// <summary>Показывает занятость мест в выбранном интервале по московскому времени.</summary>
    public List<Space> Spaces(DateTime start, DateTime end)
    {
        start = Moscow(start);
        end = Moscow(end);
        CheckInterval(start, end);
        using var db = _workspace.Open();
        var rows = db.Query<(long Id, string Name, string Kind, int Capacity, double X, double Y,
            long RateId, string Rate, long Price, bool Free)>("""
            SELECT s.id,s.name,s.kind,s.capacity,s.map_x,s.map_y,r.id,r.name,r.hourly_price_kopecks,
                   NOT EXISTS (SELECT 1 FROM space_occupancy o WHERE o.space_id=s.id
                               AND o.starts_at < @finish AND o.ends_at > @begin)
            FROM spaces s JOIN rates r ON r.id=s.rate_id ORDER BY s.kind,s.id
            """, new { begin = ToDatabase(start), finish = ToDatabase(end) });
        return rows.Select(s => new Space(s.Id, s.Name, s.Kind, s.Capacity, s.X, s.Y, s.RateId,
            s.Rate, s.Price, s.Free)).ToList();
    }

    private (Quote Price, long? Membership) Calculate(SqliteConnection db, SqliteTransaction tx,
        long spaceId, DateTime start, DateTime end)
    {
        CheckInterval(start, end);
        if (start < _workspace.Clock.GetUtcNow().UtcDateTime.AddHours(3))
            throw new PracticeException("Выберите время начала в будущем.");
        var price = db.ExecuteScalar<long?>("""
            SELECT r.hourly_price_kopecks FROM spaces s JOIN rates r ON r.id=s.rate_id
            WHERE s.id=@spaceId
            """, new { spaceId }, tx) ?? throw new PracticeException("Место не найдено.", 404);

        // Бронь, начинающаяся ровно в момент окончания предыдущей, допустима.
        if (db.ExecuteScalar<bool>("""
            SELECT EXISTS(SELECT 1 FROM bookings WHERE space_id=@spaceId AND status='confirmed'
                          AND starts_at < @finish AND ends_at > @begin)
            """, new { spaceId, begin = ToDatabase(start), finish = ToDatabase(end) }, tx))
            throw new PracticeException("На это время место занято. Выберите другое время.", 409);

        var membership = db.QueryFirstOrDefault<(long? Id, int Discount)>("""
            SELECT m.id,p.discount_percent FROM memberships m
            JOIN membership_plans p ON p.id=m.plan_id
            WHERE m.user_id=@user AND @visit BETWEEN m.starts_on AND m.ends_on
            ORDER BY p.discount_percent DESC, m.id LIMIT 1
            """, new { user = User.Id, visit = start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }, tx);
        int minutes = (int)(end - start).TotalMinutes;
        decimal amount = (decimal)price * minutes * (100 - membership.Discount) / 6000;
        var total = (long)decimal.Round(amount, 0, MidpointRounding.AwayFromZero);
        return (new Quote(minutes, price, membership.Discount, total), membership.Id);
    }

    /// <summary>Проверяет доступность и вычисляет цену до оформления.</summary>
    public Quote Preview(long spaceId, DateTime start, DateTime end)
    {
        using var db = _workspace.Open();
        using var tx = db.BeginTransaction(deferred: true);
        return Calculate(db, tx, spaceId, Moscow(start), Moscow(end)).Price;
    }

    /// <summary>Проверяет занятость, оформляет бронь и создаёт пропуск в одной транзакции.</summary>
    public Booking Book(long spaceId, DateTime start, DateTime end)
    {
        start = Moscow(start);
        end = Moscow(end);
        return _workspace.Write((db, tx) =>
        {
            var (quote, membership) = Calculate(db, tx, spaceId, start, end);
            var id = db.ExecuteScalar<long>("""
                INSERT INTO bookings(user_id, space_id, membership_id, starts_at, ends_at,
                    hourly_price_kopecks, discount_percent, total_kopecks)
                VALUES (@user,@spaceId,@membership,@begin,@finish,@HourlyPriceKopecks,@DiscountPercent,@TotalKopecks)
                RETURNING id
                """, new { user = User.Id, spaceId, membership, begin = ToDatabase(start), finish = ToDatabase(end),
                    quote.HourlyPriceKopecks, quote.DiscountPercent, quote.TotalKopecks }, tx);
            string code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            db.Execute("INSERT INTO passes(booking_id,code) VALUES (@id,@code)", new { id, code }, tx);
            return ReadBookings(db, tx, id).Single();
        });
    }

    private List<Booking> ReadBookings(SqliteConnection db, SqliteTransaction? tx, long? id)
    {
        var rows = db.Query<(long Id, long Client, string Name, string Space, string Start, string End,
            string Status, int Discount, long Total, string? Code)>("""
            SELECT b.id,u.id,u.name,s.name,b.starts_at,b.ends_at,b.status,b.discount_percent,b.total_kopecks,p.code
            FROM bookings b JOIN spaces s ON s.id=b.space_id JOIN users u ON u.id=b.user_id
            LEFT JOIN passes p ON p.booking_id=b.id AND b.status='confirmed'
            WHERE (@id IS NULL OR b.id=@id) AND (@admin OR b.user_id=@client)
            ORDER BY b.starts_at DESC, b.id DESC
            """, new { id, admin = User.IsAdmin, client = User.Id }, tx);
        return rows.Select(row => new Booking(row.Id, row.Client, row.Name, row.Space, FromDatabase(row.Start),
            FromDatabase(row.End), row.Status, row.Discount, row.Total, row.Code)).ToList();
    }

    /// <summary>Администратор видит все брони, клиент видит свои.</summary>
    public List<Booking> Bookings()
    {
        using var db = _workspace.Open();
        return ReadBookings(db, null, null);
    }

    /// <summary>Отменяет бронь и аннулирует её QR-пропуск.</summary>
    public void Cancel(long bookingId)
    {
        _workspace.Write((db, tx) =>
        {
            var booking = db.QuerySingleOrDefault<(long Owner, string End)>(
                "SELECT user_id, ends_at FROM bookings WHERE id=@bookingId", new { bookingId }, tx);
            if (booking.End == null) throw new PracticeException("Бронь не найдена.", 404);
            if (!User.IsAdmin && booking.Owner != User.Id)
                throw new PracticeException("Можно отменить только свою бронь.", 403);
            if (FromDatabase(booking.End) <= _workspace.Clock.GetUtcNow().UtcDateTime.AddHours(3))
                throw new PracticeException("Нельзя отменить завершённое бронирование.", 409);
            var count = db.Execute("""
                UPDATE bookings SET status='cancelled' WHERE id=@bookingId AND status='confirmed'
                """, new { bookingId }, tx);
            if (count == 0) throw new PracticeException("Бронь уже отменена.", 409);
            return db.Execute("DELETE FROM passes WHERE booking_id=@bookingId", new { bookingId }, tx);
        });
    }
}
