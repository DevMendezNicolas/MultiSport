using Dapper;
using Microsoft.Extensions.DependencyInjection;
using MultiSport.Api.Common;
using MultiSport.Database.Migrations;
using Npgsql;

namespace MultiSport.Tests.Infrastructure;

public static class PostgresTestEnvironment
{
    private static readonly object InitLock = new();
    private static bool _initialized;

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("MULTISPORT_TEST_CONNECTION")
        ?? "Host=localhost;Port=5433;Database=multisport_dev;Username=postgres;Password=postgrespassword;Include Error Detail=true";

    public static void EnsureInitializedAndMigrated()
    {
        if (_initialized)
        {
            return;
        }

        lock (InitLock)
        {
            if (_initialized)
            {
                return;
            }

            DefaultTypeMap.MatchNamesWithUnderscores = true;
            SqlMapper.AddTypeHandler(new TimeOnlyTypeHandler());
            SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());

            var services = new ServiceCollection();
            services.AddDatabaseMigrations(ConnectionString);
            using var provider = services.BuildServiceProvider();
            provider.ApplyDatabaseMigrations();

            _initialized = true;
        }
    }

    public static IDbConnectionFactory CreateConnectionFactory()
    {
        EnsureInitializedAndMigrated();
        return new NpgsqlConnectionFactory(ConnectionString);
    }

    public static async Task<Guid> CreateTestComplexAsync(IDbConnectionFactory factory, string suffix)
    {
        var id = Guid.NewGuid();
        const string sql = @"
            INSERT INTO complexes (id, name, tax_id, cbu_alias, address, phone, city, is_active, created_at, updated_at)
            VALUES (@Id, @Name, '30-00000000-0', 'test.alias', 'Calle Test 123', '1100000000', 'Buenos Aires', TRUE, NOW(), NOW());

            INSERT INTO complex_sports (id, complex_id, sport_id, is_enabled, created_at, updated_at)
            SELECT gen_random_uuid(), @Id, s.id, TRUE, NOW(), NOW()
            FROM sports s
            WHERE s.complex_id IS NULL
              AND s.is_active = TRUE
              AND s.deleted_at IS NULL;";

        await using var conn = await factory.CreateConnectionAsync();
        await conn.ExecuteAsync(sql, new { Id = id, Name = $"Test Complex {suffix}" });
        return id;
    }

    public static async Task DeleteTestComplexAsync(IDbConnectionFactory factory, Guid complexId)
    {
        // Limpiar en orden seguro respetando FKs con ON DELETE RESTRICT (events -> customers, event_courts -> courts, coupons -> bookings/customers, tournament_payments -> tournaments)
        await using var conn = await factory.CreateConnectionAsync();
        await conn.ExecuteAsync("DELETE FROM coupon_redemptions WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM payments WHERE booking_id IN (SELECT id FROM bookings WHERE complex_id = @ComplexId);", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM bookings WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM coupon_sports WHERE coupon_id IN (SELECT id FROM coupons WHERE complex_id = @ComplexId);", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM coupon_customers WHERE coupon_id IN (SELECT id FROM coupons WHERE complex_id = @ComplexId);", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM coupons WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM recurring_booking_rules WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM event_payments WHERE event_id IN (SELECT id FROM events WHERE complex_id = @ComplexId);", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM events WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM tournament_payments WHERE tournament_id IN (SELECT id FROM tournaments WHERE complex_id = @ComplexId);", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM tournaments WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM teams WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM players WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM customers WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM courts WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM complex_sports WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM sports WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM refresh_tokens WHERE user_id IN (SELECT id FROM users WHERE complex_id = @ComplexId);", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM password_reset_tokens WHERE user_id IN (SELECT id FROM users WHERE complex_id = @ComplexId);", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM email_verification_tokens WHERE user_id IN (SELECT id FROM users WHERE complex_id = @ComplexId);", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM users WHERE complex_id = @ComplexId;", new { ComplexId = complexId });
        await conn.ExecuteAsync("DELETE FROM complexes WHERE id = @ComplexId;", new { ComplexId = complexId });
    }

    public static async Task<Guid> EnsureSportAsync(IDbConnectionFactory factory, string name)
    {
        await using var conn = await factory.CreateConnectionAsync();
        var existingId = await conn.ExecuteScalarAsync<Guid?>(
            @"SELECT id
              FROM sports
              WHERE complex_id IS NULL
                AND LOWER(BTRIM(public.immutable_unaccent(name))) = LOWER(BTRIM(public.immutable_unaccent(@Name)))
                AND deleted_at IS NULL
              LIMIT 1;",
            new { Name = name });

        if (existingId.HasValue)
        {
            return existingId.Value;
        }

        await conn.ExecuteAsync(
            @"INSERT INTO sports (id, complex_id, name, is_active, created_at, updated_at)
              VALUES (@Id, NULL, @Name, TRUE, NOW(), NOW())
              ON CONFLICT (LOWER(BTRIM(public.immutable_unaccent(name)))) WHERE complex_id IS NULL AND deleted_at IS NULL DO NOTHING;",
            new { Id = Guid.NewGuid(), Name = name });

        var id = await conn.ExecuteScalarAsync<Guid>(
            @"SELECT id
              FROM sports
              WHERE complex_id IS NULL
                AND LOWER(BTRIM(public.immutable_unaccent(name))) = LOWER(BTRIM(public.immutable_unaccent(@Name)))
                AND deleted_at IS NULL
              LIMIT 1;",
            new { Name = name });
        return id;
    }

    public static async Task<Guid> CreateTestCourtAsync(
        IDbConnectionFactory factory,
        Guid complexId,
        string name)
    {
        var id = Guid.NewGuid();
        const string sql = @"
            INSERT INTO courts (
                id, complex_id, name, surface_type, is_covered, has_lighting, is_active, created_at, updated_at
            ) VALUES (
                @Id, @ComplexId, @Name, 'sintetico', FALSE, TRUE, TRUE, NOW(), NOW()
            );";

        await using var conn = await factory.CreateConnectionAsync();
        await conn.ExecuteAsync(sql, new { Id = id, ComplexId = complexId, Name = name });
        return id;
    }

    public static async Task<Guid> AddCourtSportAsync(
        IDbConnectionFactory factory,
        Guid courtId,
        Guid sportId,
        decimal basePrice,
        int durationMinutes)
    {
        var id = Guid.NewGuid();
        const string sql = @"
            INSERT INTO courts_sports (id, court_id, sport_id, base_price, duration_minutes, created_at, updated_at)
            VALUES (@Id, @CourtId, @SportId, @BasePrice, @DurationMinutes, NOW(), NOW());";

        await using var conn = await factory.CreateConnectionAsync();
        await conn.ExecuteAsync(sql, new
        {
            Id = id,
            CourtId = courtId,
            SportId = sportId,
            BasePrice = basePrice,
            DurationMinutes = durationMinutes
        });
        return id;
    }

    public static async Task AddPricingRuleAsync(
        IDbConnectionFactory factory,
        Guid courtSportId,
        int dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        decimal price,
        int durationMinutes)
    {
        const string sql = @"
            INSERT INTO court_pricing_rules (
                id, court_sport_id, day_of_week, start_time, end_time, price, duration_minutes, created_at, updated_at
            ) VALUES (
                @Id, @CourtSportId, @DayOfWeek, @StartTime, @EndTime, @Price, @DurationMinutes, NOW(), NOW()
            );";

        await using var conn = await factory.CreateConnectionAsync();
        await conn.ExecuteAsync(sql, new
        {
            Id = Guid.NewGuid(),
            CourtSportId = courtSportId,
            DayOfWeek = dayOfWeek,
            StartTime = startTime,
            EndTime = endTime,
            Price = price,
            DurationMinutes = durationMinutes
        });
    }
}
