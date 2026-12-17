using Dapper;
using MultiSport.Api.Common;
using MultiSport.Api.Features.System.Seed.Models;

namespace MultiSport.Api.Features.System.Seed.Repositories;

public sealed class DemoSeedRepository : IDemoSeedRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public DemoSeedRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<DemoSeedComplexLookup?> GetComplexAndUserByEmailAsync(string email, CancellationToken ct)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();

        const string sql = @"
            SELECT
                u.id AS UserId,
                u.complex_id AS ComplexId,
                c.name AS ComplexName,
                u.is_email_verified AS IsEmailVerified
            FROM users u
            INNER JOIN complexes c ON c.id = u.complex_id
            WHERE LOWER(u.email) = @Email
              AND u.deleted_at IS NULL
              AND c.deleted_at IS NULL
            LIMIT 1;";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        return await conn.QueryFirstOrDefaultAsync<DemoSeedComplexLookup>(
            new CommandDefinition(sql, new { Email = normalizedEmail }, cancellationToken: ct));
    }

    public async Task MarkUserEmailVerifiedAsync(Guid userId, CancellationToken ct)
    {
        const string sql = @"
            UPDATE users
            SET is_email_verified = TRUE,
                updated_at = NOW()
            WHERE id = @UserId;";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(sql, new { UserId = userId }, cancellationToken: ct));
    }

    public async Task DeleteDemoComplexOnlyAsync(Guid complexId, CancellationToken ct)
    {
        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var p = new { ComplexId = complexId };

        // Orden estricto respetando FKs ON DELETE RESTRICT sin afectar ningún otro complejo
        string[] statements =
        [
            "DELETE FROM coupon_redemptions WHERE complex_id = @ComplexId;",
            "DELETE FROM payments WHERE booking_id IN (SELECT id FROM bookings WHERE complex_id = @ComplexId);",
            "UPDATE tournament_matches SET booking_id = NULL WHERE tournament_id IN (SELECT id FROM tournaments WHERE complex_id = @ComplexId);",
            "DELETE FROM bookings WHERE complex_id = @ComplexId;",
            "DELETE FROM coupon_sports WHERE coupon_id IN (SELECT id FROM coupons WHERE complex_id = @ComplexId);",
            "DELETE FROM coupon_customers WHERE coupon_id IN (SELECT id FROM coupons WHERE complex_id = @ComplexId);",
            "DELETE FROM coupons WHERE complex_id = @ComplexId;",
            "DELETE FROM recurring_booking_rules WHERE complex_id = @ComplexId;",
            "DELETE FROM event_payments WHERE event_id IN (SELECT id FROM events WHERE complex_id = @ComplexId);",
            "DELETE FROM event_courts WHERE event_id IN (SELECT id FROM events WHERE complex_id = @ComplexId);",
            "DELETE FROM events WHERE complex_id = @ComplexId;",
            "DELETE FROM tournament_payments WHERE tournament_id IN (SELECT id FROM tournaments WHERE complex_id = @ComplexId);",
            "UPDATE tournaments SET champion_team_id = NULL WHERE complex_id = @ComplexId;",
            "DELETE FROM tournament_matches WHERE tournament_id IN (SELECT id FROM tournaments WHERE complex_id = @ComplexId);",
            "DELETE FROM tournament_teams WHERE tournament_id IN (SELECT id FROM tournaments WHERE complex_id = @ComplexId);",
            "DELETE FROM tournaments WHERE complex_id = @ComplexId;",
            "DELETE FROM team_players WHERE team_id IN (SELECT id FROM teams WHERE complex_id = @ComplexId);",
            "DELETE FROM teams WHERE complex_id = @ComplexId;",
            "DELETE FROM players WHERE complex_id = @ComplexId;",
            "DELETE FROM customers WHERE complex_id = @ComplexId;",
            "DELETE FROM courts WHERE complex_id = @ComplexId;",
            "DELETE FROM complex_sports WHERE complex_id = @ComplexId;",
            "DELETE FROM sports WHERE complex_id = @ComplexId;",
            "DELETE FROM refresh_tokens WHERE user_id IN (SELECT id FROM users WHERE complex_id = @ComplexId);",
            "DELETE FROM password_reset_tokens WHERE user_id IN (SELECT id FROM users WHERE complex_id = @ComplexId);",
            "DELETE FROM email_verification_tokens WHERE user_id IN (SELECT id FROM users WHERE complex_id = @ComplexId);",
            "DELETE FROM users WHERE complex_id = @ComplexId;",
            "DELETE FROM complexes WHERE id = @ComplexId;"
        ];

        foreach (var statement in statements)
        {
            await conn.ExecuteAsync(new CommandDefinition(statement, p, tx, cancellationToken: ct));
        }

        await tx.CommitAsync(ct);
    }
}
