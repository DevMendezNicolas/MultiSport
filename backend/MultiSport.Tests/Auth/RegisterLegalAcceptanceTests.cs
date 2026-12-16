using Dapper;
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

public sealed class RegisterLegalAcceptanceTests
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
                ["Jwt:Audience"] = "MultiSport.Tests.Client"
            })
            .Build();

        return new AuthService(
            repository,
            configuration,
            new NoOpEmailService(),
            NullLogger<AuthService>.Instance);
    }

    [Fact]
    public void Validator_RejectsRegistrationWhenAcceptedTermsIsFalse()
    {
        var validator = new RegisterComplexRequestValidator();
        var request = new RegisterComplexRequest(
            "Complejo Norte",
            "norte@multisport.test",
            "SecurePass123",
            "SecurePass123",
            AcceptedTerms: false);

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegisterComplexRequest.AcceptedTerms));
    }

    [Fact]
    public void Validator_AcceptsRegistrationWhenAcceptedTermsIsTrue()
    {
        var validator = new RegisterComplexRequestValidator();
        var request = new RegisterComplexRequest(
            "Complejo Norte",
            "norte@multisport.test",
            "SecurePass123",
            "SecurePass123",
            AcceptedTerms: true);

        var result = validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task RegisterComplex_WithAcceptedTerms_PersistsLegalAcceptanceAuditColumnsInPostgres()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"legal-{suffix}@multisport.test";
        var service = CreateAuthService();
        Guid? createdComplexId = null;

        try
        {
            var before = DateTimeOffset.UtcNow.AddSeconds(-5);
            var response = await service.RegisterComplexAsync(
                new RegisterComplexRequest(
                    $"Complejo Legal {suffix}",
                    email,
                    "SecurePass123",
                    "SecurePass123",
                    AcceptedTerms: true),
                CancellationToken.None);

            var ok = Assert.IsType<Ok<RegisterSuccessResponse>>(response.Result);
            Assert.Equal(email, ok.Value!.Email);

            await using var conn = await _factory.CreateConnectionAsync();
            var row = await conn.QuerySingleAsync<UserLegalAuditRow>(
                @"SELECT complex_id, terms_accepted_at_utc, privacy_accepted_at_utc, terms_version
                  FROM users
                  WHERE email = @Email;",
                new { Email = email });

            createdComplexId = row.ComplexId;

            Assert.NotNull(row.TermsAcceptedAtUtc);
            Assert.NotNull(row.PrivacyAcceptedAtUtc);
            Assert.True(row.TermsAcceptedAtUtc >= before);
            Assert.True(row.PrivacyAcceptedAtUtc >= before);
            Assert.Equal(AuthService.CurrentTermsVersion, row.TermsVersion);
        }
        finally
        {
            if (createdComplexId.HasValue)
            {
                await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, createdComplexId.Value);
            }
        }
    }

    private sealed class UserLegalAuditRow
    {
        public Guid ComplexId { get; init; }
        public DateTimeOffset? TermsAcceptedAtUtc { get; init; }
        public DateTimeOffset? PrivacyAcceptedAtUtc { get; init; }
        public string? TermsVersion { get; init; }
    }

    private sealed class NoOpEmailService : IEmailService
    {
        public Task SendVerificationEmailAsync(string toEmail, string complexName, string verificationToken, CancellationToken ct)
            => Task.CompletedTask;
    }
}
