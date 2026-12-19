using System.IO.Compression;
using System.Xml.Linq;
using Dapper;
using Microsoft.Data.Sqlite;
using Moq;
using SpaceWork.Core;
using Xunit;

namespace SpaceWork.Tests;

public sealed class BookingTests : IDisposable
{
    private static readonly DateTime Start = new(2027, 1, 15, 14, 0, 0);
    private const string Password = "Practice-123";
    private readonly SqliteConnection _anchor;
    private readonly Workspace _database;
    private readonly Session _admin;
    private readonly Session _client;
    private readonly Space _room;
    private readonly Mock<TimeProvider> _clock = new();

    public BookingTests()
    {
        var path = "file:test-" + Guid.NewGuid().ToString("N");
        _anchor = new SqliteConnection($"Data Source={path};Mode=Memory;Cache=Shared;Pooling=False");
        _anchor.Open();
        _clock.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero));
        _database = new Workspace(path, _clock.Object);
        _database.Initialize(Password);
        _admin = _database.Login("admin@spacework.local", Password);
        _database.Register("Клиент", "user@example.test", Password);
        _client = _database.Login("USER@example.test", Password);
        _room = _client.Spaces(Start, Start.AddHours(1)).First(s => s.Kind == "meeting_room");
    }

    [Theory]
    [InlineData(60, 50000)]
    [InlineData(90, 75000)]
    [InlineData(1, 833)]
    [InlineData(2, 1667)]
    public void PriceIsRoundedToKopecksOnce(int minutes, long expected)
    {
        var end = Start.AddMinutes(minutes);
        var quote = _client.Preview(_room.Id, Start, end);

        var booking = _client.Book(_room.Id, Start, end);

        Assert.Equal(expected, quote.TotalKopecks);
        Assert.Equal(expected, booking.TotalKopecks);
        Assert.Equal(0, quote.DiscountPercent);
        Assert.Equal(minutes, quote.Minutes);
        Assert.Equal(32, booking.PassCode!.Length);
    }

    [Fact]
    public void MembershipUsesVisitDateAndBestDiscount()
    {
        var day = DateOnly.FromDateTime(Start);
        var plan = Assert.Single(_admin.Plans());
        _admin.Issue(_client.User.Id, plan.Id, day.AddDays(-29));
        _admin.SavePlan(new Plan(0, "Однодневный", 1, 25));
        _admin.Issue(_client.User.Id, _admin.Plans().Last().Id, day);

        var booking = _client.Book(_room.Id, Start, Start.AddHours(2));
        var tomorrow = _client.Preview(_room.Id, Start.AddDays(1), Start.AddDays(1).AddHours(1));

        Assert.Equal(25, booking.DiscountPercent);
        Assert.Equal(75000, booking.TotalKopecks);
        Assert.Equal(0, tomorrow.DiscountPercent);
        Assert.Equal(2, _client.Memberships().Count);
        Assert.Throws<PracticeException>(() => _admin.Issue(_client.User.Id, plan.Id, day));
    }

    [Fact]
    public void DiscountUsesMoscowDayEvenAroundMidnight()
    {
        var start = new DateTime(2027, 1, 14, 21, 0, 0, DateTimeKind.Utc);
        _admin.Issue(_client.User.Id, _admin.Plans().Single().Id, new DateOnly(2027, 1, 15));

        var booking = _client.Book(_room.Id, start, start.AddHours(2));

        Assert.Equal(Start.Date, booking.Start);
        Assert.Equal(90000, booking.TotalKopecks);
        Assert.Equal(10, booking.DiscountPercent);
    }

    [Fact]
    public void ConflictLeavesNoPassAndAdjacentIntervalsAreAllowed()
    {
        _client.Book(_room.Id, Start, Start.AddHours(1));
        var overlapping = Start.AddMinutes(30);

        var exception = Assert.Throws<PracticeException>(() =>
            _admin.Book(_room.Id, overlapping, overlapping.AddHours(1)));
        _client.Book(_room.Id, Start.AddHours(1), Start.AddHours(2));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal(2, _anchor.ExecuteScalar<int>("SELECT COUNT(*) FROM passes"));
        var spaces = _client.Spaces(Start, Start.AddMinutes(10));
        Assert.Single(spaces, s => !s.IsFree);
    }

    [Fact]
    public void CancellationReleasesPlaceAndInvalidatesPass()
    {
        var booking = _client.Book(_room.Id, Start, Start.AddHours(1));

        _client.Cancel(booking.Id);

        var cancelled = Assert.Single(_client.Bookings());
        Assert.Null(cancelled.PassCode);
        Assert.Equal("cancelled", cancelled.Status);
        Assert.Equal(0, _anchor.ExecuteScalar<int>("SELECT COUNT(*) FROM passes"));
        Assert.Equal(new[] { "created", "status_changed" },
            _anchor.Query<string>("SELECT action FROM booking_history ORDER BY id"));
        Assert.Throws<PracticeException>(() => _client.Cancel(booking.Id));
        Assert.All(_client.Spaces(Start, Start.AddHours(1)), s => Assert.True(s.IsFree));
    }

    [Fact]
    public void CompletedBookingCannotBeCancelledThroughApi()
    {
        var booking = _client.Book(_room.Id, Start, Start.AddHours(1));
        _clock.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero));

        var error = Assert.Throws<PracticeException>(() => _client.Cancel(booking.Id));

        Assert.Equal(409, error.StatusCode);
        Assert.Equal("confirmed", _client.Bookings().Single().Status);
        Assert.Equal(404, Assert.Throws<PracticeException>(() => _admin.Cancel(-1)).StatusCode);
    }

    [Fact]
    public void DailyBackupIsNotReplacedByNextLogin()
    {
        var name = Guid.NewGuid().ToString("N");
        var file = Path.Combine(AppContext.BaseDirectory, name + ".db");
        var snapshot = Path.Combine(AppContext.BaseDirectory, "backups", name + "-2027-01-01.db");
        try
        {
            var db = new Workspace(file, _clock.Object);
            db.Initialize(Password);
            var admin = db.Login("admin@spacework.local", Password);
            admin.BackupForToday();

            admin.Book(_room.Id, Start, Start.AddHours(1));
            admin.BackupForToday();

            using var copy = new SqliteConnection($"Data Source={snapshot};Pooling=False;Mode=ReadOnly");
            Assert.Equal(0, copy.ExecuteScalar<int>("SELECT COUNT(*) FROM bookings"));
            Assert.Single(admin.Bookings());
            Assert.Equal(403, Assert.Throws<PracticeException>(_client.BackupForToday).StatusCode);
        }
        finally
        {
            File.Delete(file);
            File.Delete(snapshot);
        }
    }

    [Fact]
    public void InvalidTimesAndUnknownSpacesFailBeforeSaving()
    {
        var error = Assert.Throws<PracticeException>(() => _client.Book(-1, Start, Start.AddHours(1)));

        Assert.Equal(404, error.StatusCode);
        Assert.Throws<PracticeException>(() => _client.Book(_room.Id, Start, Start));
        Assert.Throws<PracticeException>(() => _client.Book(_room.Id, Start.AddSeconds(1), Start.AddHours(1)));
        Assert.Throws<PracticeException>(() => _client.Book(_room.Id, Start.AddMonths(-1), Start));
        Assert.Empty(_admin.Bookings());
    }

    [Fact]
    public void ClientCannotSeeOrCancelOtherBookingsOrEditCatalog()
    {
        var other = _admin.Book(_room.Id, Start, Start.AddMinutes(30));

        var denied = Assert.Throws<PracticeException>(() => _client.Cancel(other.Id));

        Assert.Equal(403, denied.StatusCode);
        Assert.Empty(_client.Bookings());
        Assert.Throws<PracticeException>(() => _client.Clients());
        Assert.Throws<PracticeException>(() => _client.ExportReport());
        Assert.Throws<PracticeException>(() => _client.Import("{}"));
        Assert.Throws<PracticeException>(() => _client.SaveRate(new Rate(0, "Свой", 1)));
    }

    [Fact]
    public void CredentialsAndAdminRoleAreProtected()
    {
        _database.Initialize();

        var denied = Assert.Throws<PracticeException>(() => _database.Login("user@example.test", "wrong"));

        Assert.Equal(401, denied.StatusCode);
        Assert.False(_database.NeedsAdmin);
        Assert.True(_admin.User.IsAdmin);
        Assert.False(_client.User.IsAdmin);
        Assert.Single(_admin.Clients());
        Assert.Throws<PracticeException>(() => _database.Register("Ещё", "new@example.test", Password, true));
        Assert.Throws<PracticeException>(() => _database.Register("Иван", "user@example.test", Password));
        Assert.Throws<PracticeException>(() => _database.Register("Иван", "x@example.test", "1"));
        Assert.Throws<PracticeException>(() => _database.Register("Иван", "почта", Password));
        Assert.Throws<PracticeException>(() => _database.Register("<b>", "x@example.test", Password));
        Assert.All(_anchor.Query<string>("SELECT password_hash FROM users"), hash => Assert.DoesNotContain(Password, hash));
    }

    [Fact]
    public void ImportIsIdempotentAndInvalidDataRollsBack()
    {
        const string data = """
            {"rates":[{"name":"Новый","hourly_price_kopecks":40000}],
             "spaces":[{"name":"Стол 7","kind":"desk","capacity":1,"map_x":5,"map_y":40,"rate":"Новый"}]}
            """;
        _admin.Import(data);

        var result = _admin.Import(data);
        var invalid = data.Replace("40000", "60000").Replace("desk", "unknown");
        Assert.Throws<PracticeException>(() => _admin.Import(invalid));

        Assert.Equal(new ImportResult(1, 1), result);
        Assert.Equal(9, _client.Spaces(Start, Start.AddHours(1)).Count);
        Assert.Equal(40000, _admin.Rates().Single(r => r.Name == "Новый").HourlyPriceKopecks);
        Assert.Throws<PracticeException>(() => _admin.Import("not json"));
        Assert.Throws<PracticeException>(() => _admin.Import("{}"));
    }

    [Fact]
    public void ChangingCatalogDoesNotRecalculatePreviousBookings()
    {
        var booking = _client.Book(_room.Id, Start, Start.AddHours(1));
        var rate = _admin.Rates().Single(r => r.Id == _room.RateId);

        _admin.SaveRate(rate with { HourlyPriceKopecks = 60000 });
        _admin.SaveSpace(_room.Id, _room.Name, _room.Kind, 5, 65, 30, rate.Id);
        var next = _client.Preview(_room.Id, Start.AddHours(1), Start.AddHours(2));

        Assert.Equal(60000, next.TotalKopecks);
        Assert.Equal(booking.TotalKopecks, _client.Bookings().Single().TotalKopecks);
        Assert.Throws<PracticeException>(() => _admin.SaveRate(new Rate(0, "Ошибка", -1)));
        Assert.Throws<PracticeException>(() => _admin.SavePlan(new Plan(0, "Ошибка", 1, 110)));
        Assert.Throws<PracticeException>(() => _admin.SaveSpace(0, "Ошибка", "desk", 1, 150, 25, rate.Id));
    }

    [Fact]
    public void ExcelAndBackupContainSavedBooking()
    {
        var booking = _client.Book(_room.Id, Start, Start.AddHours(1));
        var file = Path.Combine(AppContext.BaseDirectory, $"{Guid.NewGuid():N}.db");

        try
        {
            _admin.Backup(file);
            using var db = new SqliteConnection($"Data Source={file};Pooling=False;Mode=ReadOnly");
            using var report = new ZipArchive(new MemoryStream(_admin.ExportReport()));
            using var entry = report.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var sheet = XDocument.Load(entry);

            Assert.Equal(booking.TotalKopecks, db.ExecuteScalar<long>("SELECT total_kopecks FROM bookings"));
            Assert.Contains(_room.Name, sheet.ToString());
            Assert.DoesNotContain(booking.PassCode!, sheet.ToString());
            Assert.Throws<PracticeException>(() => _admin.Backup(file));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task SimultaneousRequestsOnlyCreateOneBooking()
    {
        string file = Path.Combine(AppContext.BaseDirectory, $"{Guid.NewGuid():N}.db");
        try
        {
            var database = new Workspace(file, _clock.Object);
            database.Initialize(Password);
            var admin = database.Login("admin@spacework.local", Password);
            using var ready = new Barrier(2);
            int Reserve()
            {
                ready.SignalAndWait(TimeSpan.FromSeconds(5));
                try
                {
                    admin.Book(_room.Id, Start, Start.AddHours(1));
                    return 201;
                }
                catch (PracticeException error) { return error.StatusCode; }
            }

            var results = await Task.WhenAll(Task.Run(Reserve), Task.Run(Reserve));

            Assert.Equal(new[] { 201, 409 }, results.Order());
            Assert.Single(admin.Bookings());
        }
        finally
        {
            File.Delete(file);
        }
    }

    public void Dispose() => _anchor.Dispose();
}
