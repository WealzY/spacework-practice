using System.Net.Mail;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;

namespace SpaceWork.Core;

/// <summary>Открывает базу, подготавливает каталог и проверяет учётные записи.</summary>
public sealed class Workspace
{
    private readonly string _connectionString;
    internal TimeProvider Clock { get; }

    public Workspace(string path, TimeProvider? clock = null)
    {
        Clock = clock ?? TimeProvider.System;
        var options = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            DefaultTimeout = 5,
            Pooling = false
        };
        if (path.StartsWith("file:", StringComparison.Ordinal))
        {
            options.Mode = SqliteOpenMode.Memory;
            options.Cache = SqliteCacheMode.Shared;
        }
        else
        {
            options.DataSource = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(options.DataSource)!);
        }
        _connectionString = options.ToString();
    }

    /// <summary>Оба приложения используют одну базу в папке практики либо путь из окружения.</summary>
    public static string DefaultPath()
    {
        var path = Environment.GetEnvironmentVariable("SPACEWORK_DB");
        if (!string.IsNullOrWhiteSpace(path)) return Path.GetFullPath(path);
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (dir.Parent != null && File.Exists(Path.Combine(dir.FullName, "SpaceWork.sln")))
                return Path.Combine(dir.Parent.FullName, "База данных", "spacework.db");
        }
        return Path.Combine(AppContext.BaseDirectory, "spacework.db");
    }

    internal SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static string Resource(string name)
    {
        using var stream = typeof(Workspace).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Создаёт недостающие таблицы и заполняет только пустой каталог.</summary>
    public void Initialize(string? adminPassword = null)
    {
        using var db = Open();
        db.Execute(Resource("schema.sql"));
        db.Execute(Resource("booking_objects.sql"));
        Write((connection, tx) =>
        {
            connection.Execute("""
                INSERT OR IGNORE INTO roles(name) VALUES ('client'), ('admin');
                INSERT INTO membership_plans(name, duration_days, discount_percent)
                SELECT 'Месячный', 30, 10 WHERE NOT EXISTS (SELECT 1 FROM membership_plans);
                """, transaction: tx);
            if (connection.ExecuteScalar<long>("SELECT COUNT(*) FROM rates", transaction: tx) == 0)
                Catalog.Load(connection, tx, Resource("catalog.json"));
            return true;
        });
        if (!string.IsNullOrEmpty(adminPassword) && NeedsAdmin)
            Register("Администратор", "admin@spacework.local", adminPassword, true);
    }

    // BEGIN IMMEDIATE берёт блокировку записи до проверки пересечений.
    internal T Write<T>(Func<SqliteConnection, SqliteTransaction, T> operation)
    {
        using var db = Open();
        try
        {
            using var tx = db.BeginTransaction(deferred: false);
            var result = operation(db, tx);
            tx.Commit();
            return result;
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 19)
        {
            throw new PracticeException("Запись с такими данными уже существует или нарушает ограничения базы.", 409);
        }
        catch (SqliteException error) when (error.SqliteErrorCode is 5 or 6)
        {
            throw new PracticeException("База занята. Повторите операцию.", 503);
        }
    }

    private const string HasAdminSql = """
        SELECT EXISTS(SELECT 1 FROM users u JOIN roles r ON r.id=u.role_id WHERE r.name='admin')
        """;

    public bool NeedsAdmin
    {
        get
        {
            using var db = Open();
            return !db.ExecuteScalar<bool>(HasAdminSql);
        }
    }

    private static string Email(string? value)
    {
        var address = value?.Trim().ToLowerInvariant() ?? "";
        if (address.Length > 254 || !MailAddress.TryCreate(address, out var mail) || mail.Address != address)
            throw new PracticeException("Проверьте электронную почту.");
        return address;
    }

    /// <summary>Регистрирует клиента. Создать первого администратора можно только один раз.</summary>
    public User Register(string name, string email, string password, bool firstAdmin = false)
    {
        name = Catalog.Name(name);
        email = Email(email);
        if (!firstAdmin && email == "admin@spacework.local")
            throw new PracticeException("Этот адрес зарезервирован для администратора.", 409);
        if (string.IsNullOrWhiteSpace(password) || password.Length is < 8 or > 256)
            throw new PracticeException("Пароль должен содержать от 8 до 256 символов.");
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = PasswordHash(password, salt);
        var encoded = Convert.ToBase64String(salt) + "." + Convert.ToBase64String(hash);
        return Write((db, tx) =>
        {
            if (firstAdmin && db.ExecuteScalar<bool>(HasAdminSql, transaction: tx))
                throw new PracticeException("Администратор уже зарегистрирован.", 409);
            var role = firstAdmin ? "admin" : "client";
            var id = db.ExecuteScalar<long>("""
                INSERT INTO users(name,email,password_hash,role_id)
                VALUES (@name,@email,@encoded,(SELECT id FROM roles WHERE name=@role))
                RETURNING id
                """, new { name, email, encoded, role }, tx);
            return new User(id, name, email, firstAdmin);
        });
    }

    private static byte[] PasswordHash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32);

    /// <summary>Открывает сеанс только после проверки пароля.</summary>
    public Session Login(string email, string password)
    {
        email = Email(email);
        using var db = Open();
        var account = db.QuerySingleOrDefault<(long Id, string Name, string Role, string Hash)>("""
            SELECT u.id, u.name, r.name, u.password_hash
            FROM users u JOIN roles r ON r.id=u.role_id WHERE u.email=@email
            """, new { email });
        var parts = account.Hash?.Split('.');
        if (parts?.Length == 2 && password is { Length: >= 8 and <= 256 })
        {
            var hash = PasswordHash(password, Convert.FromBase64String(parts[0]));
            if (CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(parts[1])))
                return new Session(this, new User(account.Id, account.Name, email, account.Role == "admin"));
        }
        throw new PracticeException("Неверная почта или пароль.", 401);
    }
}
