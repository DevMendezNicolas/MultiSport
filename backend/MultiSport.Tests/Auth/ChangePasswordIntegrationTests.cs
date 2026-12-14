using Dapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Auth.Models.Dtos;
using MultiSport.Api.Features.Auth.Repositories;
using MultiSport.Api.Features.Auth.Services;
using MultiSport.Tests.Infrastructure;
using Xunit;

namespace MultiSport.Tests.Auth;

public sealed class ChangePasswordIntegrationTests
{
    private readonly IDbConnectionFactory _factory = PostgresTestEnvironment.CreateConnectionFactory();

    private AuthService CreateAuthService()
    {
        var repository = new AuthRepository(_factory);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "SuperSecretKeyForMultiSportTestsAtLeast32BytesLong!",
                ["Jwt:Issuer"] = "MultiSport.Tests",
                ["Jwt:Audience"] = "MultiSport.Tests.Client",
                ["Jwt:AccessTokenExpirationMinutes"] = "15",
                ["Jwt:RefreshTokenIdleTimeoutMinutes"] = "30",
                ["Jwt:RefreshTokenAbsoluteExpirationHours"] = "24"
            })
            .Build();

        return new AuthService(
            repository,
            configuration,
            new NoOpEmailService(),
            NullLogger<AuthService>.Instance);
    }

    private async Task<Guid> CreateVerifiedUserAsync(Guid complexId, string email, string plainPassword)
    {
        var userId = Guid.NewGuid();
        var hash = BCrypt.Net.BCrypt.EnhancedHashPassword(plainPassword, workFactor: 12);

        const string sql = @"
            INSERT INTO users (
                id, complex_id, email, password_hash, role, is_active, is_email_verified, email_verified_at_utc, failed_login_attempts, created_at, updated_at
            ) VALUES (
                @Id, @ComplexId, @Email, @PasswordHash, 'complex_admin', TRUE, TRUE, CURRENT_TIMESTAMP, 0, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
            );";

        await using var conn = await _factory.CreateConnectionAsync();
        await conn.ExecuteAsync(sql, new
        {
            Id = userId,
            ComplexId = complexId,
            Email = email,
            PasswordHash = hash
        });

        return userId;
    }

    private static string? ExtractRefreshTokenFromSetCookie(HttpContext httpContext)
    {
        foreach (var header in httpContext.Response.Headers.SetCookie)
        {
            if (string.IsNullOrWhiteSpace(header)) continue;
            const string prefix = "refreshToken=";
            if (!header.StartsWith(prefix, StringComparison.Ordinal)) continue;

            var valueStart = prefix.Length;
            var semicolonIndex = header.IndexOf(';', valueStart);
            return semicolonIndex >= 0
                ? header[valueStart..semicolonIndex]
                : header[valueStart..];
        }

        return null;
    }

    [Theory]
    [InlineData("", "ValidPass1", "ValidPass1", false)]
    [InlineData("OldPass123", "Short1A", "Short1A", false)]
    [InlineData("OldPass123", "nouppercase1", "nouppercase1", false)]
    [InlineData("OldPass123", "NOLOWERCASE1", "NOLOWERCASE1", false)]
    [InlineData("OldPass123", "NoDigitsHere", "NoDigitsHere", false)]
    [InlineData("OldPass123", "ValidPass1", "DifferentPass1", false)]
    [InlineData("OldPass123", "OldPass123", "OldPass123", false)]
    [InlineData("OldPass123", "NewSecure456", "NewSecure456", true)]
    public void Validator_EnforcesComplexityMaxLengthAndNonReuse(
        string currentPassword,
        string newPassword,
        string confirmPassword,
        bool expectedValid)
    {
        var validator = new ChangePasswordRequestValidator();
        var result = validator.Validate(new ChangePasswordRequest(currentPassword, newPassword, confirmPassword));

        Assert.Equal(expectedValid, result.IsValid);
    }

    [Fact]
    public void Validator_RejectsPasswordsLongerThan128Characters()
    {
        var validator = new ChangePasswordRequestValidator();
        var overMax = "Aa1" + new string('x', 126); // 129 chars
        var result = validator.Validate(new ChangePasswordRequest("OldPass123", overMax, overMax));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ChangePasswordRequest.NewPassword));
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_Returns400AndPreservesPasswordAndTokens()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var complexId = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"chgpwd-wrong-{suffix}");

        try
        {
            var email = $"admin-wrong-{suffix}@multisport.test";
            var userId = await CreateVerifiedUserAsync(complexId, email, "OldPass123");
            var service = CreateAuthService();

            var loginCtx = new DefaultHttpContext();
            var loginResult = await service.LoginAsync(new LoginRequest(email, "OldPass123"), loginCtx, CancellationToken.None);
            Assert.IsType<Ok<AuthResponse>>(loginResult.Result);

            var changeCtx = new DefaultHttpContext();
            var changeResult = await service.ChangePasswordAsync(
                userId,
                new ChangePasswordRequest("WrongPass999", "NewSecure456", "NewSecure456"),
                changeCtx,
                CancellationToken.None);

            var problem = Assert.IsType<ProblemHttpResult>(changeResult.Result);
            Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);

            await using var conn = await _factory.CreateConnectionAsync();
            var currentHash = await conn.ExecuteScalarAsync<string>(
                "SELECT password_hash FROM users WHERE id = @UserId;",
                new { UserId = userId });
            Assert.True(BCrypt.Net.BCrypt.EnhancedVerify("OldPass123", currentHash));
            Assert.False(BCrypt.Net.BCrypt.EnhancedVerify("NewSecure456", currentHash));

            var activeTokens = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM refresh_tokens WHERE user_id = @UserId AND revoked_at_utc IS NULL;",
                new { UserId = userId });
            Assert.Equal(1, activeTokens);
        }
        finally
        {
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, complexId);
        }
    }

    [Fact]
    public async Task ChangePassword_SameAsCurrentPassword_Returns400AndPreservesSessions()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var complexId = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"chgpwd-same-{suffix}");

        try
        {
            var email = $"admin-same-{suffix}@multisport.test";
            var userId = await CreateVerifiedUserAsync(complexId, email, "OldPass123");
            var service = CreateAuthService();

            var loginCtx = new DefaultHttpContext();
            var loginResult = await service.LoginAsync(new LoginRequest(email, "OldPass123"), loginCtx, CancellationToken.None);
            Assert.IsType<Ok<AuthResponse>>(loginResult.Result);

            var changeCtx = new DefaultHttpContext();
            var changeResult = await service.ChangePasswordAsync(
                userId,
                new ChangePasswordRequest("OldPass123", "OldPass123", "OldPass123"),
                changeCtx,
                CancellationToken.None);

            var problem = Assert.IsType<ProblemHttpResult>(changeResult.Result);
            Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);

            await using var conn = await _factory.CreateConnectionAsync();
            var activeTokens = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM refresh_tokens WHERE user_id = @UserId AND revoked_at_utc IS NULL;",
                new { UserId = userId });
            Assert.Equal(1, activeTokens);
        }
        finally
        {
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, complexId);
        }
    }

    [Fact]
    public async Task ChangePassword_ValidRequest_UpdatesHashRevokesAllOwnSessionsClearsCookieAndAllowsNewLogin()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var complexAId = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"chgpwd-oka-{suffix}");
        var complexBId = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"chgpwd-okb-{suffix}");

        try
        {
            var emailA = $"admin-a-{suffix}@multisport.test";
            var emailB = $"admin-b-{suffix}@multisport.test";
            var userAId = await CreateVerifiedUserAsync(complexAId, emailA, "OldPass123");
            var userBId = await CreateVerifiedUserAsync(complexBId, emailB, "OtherPass123");
            var service = CreateAuthService();

            // Usuario A inicia sesión en 2 dispositivos
            var loginCtxA1 = new DefaultHttpContext();
            var loginA1 = await service.LoginAsync(new LoginRequest(emailA, "OldPass123"), loginCtxA1, CancellationToken.None);
            Assert.IsType<Ok<AuthResponse>>(loginA1.Result);
            var rawRefreshTokenA1 = ExtractRefreshTokenFromSetCookie(loginCtxA1);
            Assert.False(string.IsNullOrWhiteSpace(rawRefreshTokenA1));

            var loginCtxA2 = new DefaultHttpContext();
            var loginA2 = await service.LoginAsync(new LoginRequest(emailA, "OldPass123"), loginCtxA2, CancellationToken.None);
            Assert.IsType<Ok<AuthResponse>>(loginA2.Result);

            // Usuario B inicia sesión en su dispositivo (no debe verse afectado)
            var loginCtxB = new DefaultHttpContext();
            var loginB = await service.LoginAsync(new LoginRequest(emailB, "OtherPass123"), loginCtxB, CancellationToken.None);
            Assert.IsType<Ok<AuthResponse>>(loginB.Result);

            // Usuario A cambia contraseña
            var changeCtx = new DefaultHttpContext();
            var changeResult = await service.ChangePasswordAsync(
                userAId,
                new ChangePasswordRequest("OldPass123", "NewSecure456", "NewSecure456"),
                changeCtx,
                CancellationToken.None);

            Assert.IsType<NoContent>(changeResult.Result);

            // Cookie refreshToken eliminada con flags de seguridad
            var setCookieHeaders = changeCtx.Response.Headers.SetCookie.ToString();
            Assert.Contains("refreshToken=;", setCookieHeaders, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", setCookieHeaders, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("secure", setCookieHeaders, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=strict", setCookieHeaders, StringComparison.OrdinalIgnoreCase);

            await using var conn = await _factory.CreateConnectionAsync();

            // Hash actualizado en BD
            var updatedHash = await conn.ExecuteScalarAsync<string>(
                "SELECT password_hash FROM users WHERE id = @UserId;",
                new { UserId = userAId });
            Assert.True(BCrypt.Net.BCrypt.EnhancedVerify("NewSecure456", updatedHash));
            Assert.False(BCrypt.Net.BCrypt.EnhancedVerify("OldPass123", updatedHash));

            // Todas las sesiones activas de Usuario A fueron revocadas
            var activeTokensA = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM refresh_tokens WHERE user_id = @UserId AND revoked_at_utc IS NULL;",
                new { UserId = userAId });
            Assert.Equal(0, activeTokensA);

            var revokedTokensA = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM refresh_tokens WHERE user_id = @UserId AND revoked_at_utc IS NOT NULL;",
                new { UserId = userAId });
            Assert.Equal(2, revokedTokensA);

            // Sesión de Usuario B permanece intacta
            var activeTokensB = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM refresh_tokens WHERE user_id = @UserId AND revoked_at_utc IS NULL;",
                new { UserId = userBId });
            Assert.Equal(1, activeTokensB);

            // Refresh con el token previo de Usuario A falla con 401
            var refreshCtx = new DefaultHttpContext();
            var refreshResult = await service.RefreshTokenAsync(rawRefreshTokenA1, refreshCtx, CancellationToken.None);
            Assert.IsType<UnauthorizedHttpResult>(refreshResult.Result);

            // Login con clave vieja falla con 401
            var oldLoginResult = await service.LoginAsync(new LoginRequest(emailA, "OldPass123"), new DefaultHttpContext(), CancellationToken.None);
            Assert.IsType<UnauthorizedHttpResult>(oldLoginResult.Result);

            // Login con clave nueva funciona con 200
            var newLoginResult = await service.LoginAsync(new LoginRequest(emailA, "NewSecure456"), new DefaultHttpContext(), CancellationToken.None);
            Assert.IsType<Ok<AuthResponse>>(newLoginResult.Result);
        }
        finally
        {
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, complexAId);
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, complexBId);
        }
    }

    private sealed class NoOpEmailService : IEmailService
    {
        public Task SendVerificationEmailAsync(string toEmail, string complexName, string verificationToken, CancellationToken ct)
            => Task.CompletedTask;
    }
}
