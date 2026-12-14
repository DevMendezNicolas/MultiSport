using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MultiSport.Api.Features.Coupons.Models.Dtos;
using MultiSport.Api.Features.Coupons.Models.Entities;
using MultiSport.Api.Features.Coupons.Repositories;

namespace MultiSport.Api.Features.Coupons.Services;

public sealed class CouponService : ICouponService
{
    private readonly ICouponRepository _repository;
    private readonly ILogger<CouponService> _logger;

    public CouponService(ICouponRepository repository, ILogger<CouponService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Ok<PagedCouponsResponse>> GetPagedAsync(
        Guid complexId,
        string? query,
        string? statusFilter,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = pageSize <= 0 ? 10 : Math.Min(pageSize, 50);
        var now = DateTimeOffset.UtcNow;

        var result = await _repository.GetPagedAsync(
            complexId,
            query,
            statusFilter,
            safePage,
            safePageSize,
            now,
            ct);

        return TypedResults.Ok(result);
    }

    public async Task<Results<Ok<CouponDetailResponse>, NotFound>> GetByIdAsync(
        Guid couponId,
        Guid complexId,
        CancellationToken ct)
    {
        var detail = await _repository.GetDetailByIdAsync(couponId, complexId, DateTimeOffset.UtcNow, ct);
        if (detail is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(detail);
    }

    public async Task<Results<Created<CouponDetailResponse>, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> CreateAsync(
        Guid complexId,
        Guid userId,
        CreateCouponRequest request,
        CancellationToken ct)
    {
        var normalizedCode = request.Code.Trim().ToUpperInvariant();

        if (await _repository.CodeExistsAsync(complexId, normalizedCode, null, ct))
        {
            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Código de cupón duplicado",
                Detail = $"Ya existe un cupón con el código '{normalizedCode}' en tu complejo."
            });
        }

        var sportIds = request.IsSportRestricted
            ? (request.SportIds ?? Array.Empty<Guid>()).Distinct().ToList()
            : new List<Guid>();

        if (request.IsSportRestricted)
        {
            var validSports = await _repository.FilterValidComplexSportsAsync(complexId, sportIds, ct);
            if (validSports.Count != sportIds.Count)
            {
                return TypedResults.BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Deportes inválidos",
                    Detail = "Uno o más deportes seleccionados no están habilitados para este complejo."
                });
            }
        }

        var customerIds = request.IsCustomerRestricted
            ? (request.CustomerIds ?? Array.Empty<Guid>()).Distinct().ToList()
            : new List<Guid>();

        if (request.IsCustomerRestricted)
        {
            var validCustomers = await _repository.FilterValidComplexCustomersAsync(complexId, customerIds, ct);
            if (validCustomers.Count != customerIds.Count)
            {
                return TypedResults.BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Clientes inválidos",
                    Detail = "Uno o más clientes seleccionados no pertenecen a este complejo o fueron dados de baja."
                });
            }
        }

        var now = DateTimeOffset.UtcNow;
        var coupon = new Coupon
        {
            Id = Guid.NewGuid(),
            ComplexId = complexId,
            Code = normalizedCode,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            DiscountType = request.DiscountType.Trim().ToLowerInvariant(),
            DiscountValue = request.DiscountValue,
            ValidFrom = request.ValidFrom,
            ValidUntil = request.ValidUntil,
            HasTimeWindow = request.HasTimeWindow,
            IsSportRestricted = request.IsSportRestricted,
            IsCustomerRestricted = request.IsCustomerRestricted,
            MaxUsesTotal = request.MaxUsesTotal,
            MaxUsesPerCustomer = request.MaxUsesPerCustomer,
            CreatedAt = now,
            CreatedBy = userId,
            UpdatedAt = now,
            UpdatedBy = userId
        };

        await _repository.CreateAsync(coupon, sportIds, customerIds, ct);

        _logger.LogInformation(
            "Cupón {CouponCode} ({CouponId}) creado para complejo {ComplexId} por usuario {UserId}",
            coupon.Code,
            coupon.Id,
            complexId,
            userId);

        var detail = await _repository.GetDetailByIdAsync(coupon.Id, complexId, now, ct);
        return TypedResults.Created($"/api/v1/coupons/{coupon.Id}", detail!);
    }

    public async Task<Results<Ok<CouponDetailResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> UpdateAsync(
        Guid couponId,
        Guid complexId,
        Guid userId,
        UpdateCouponRequest request,
        CancellationToken ct)
    {
        var normalizedCode = request.Code.Trim().ToUpperInvariant();

        if (request.IsSportRestricted)
        {
            var distinctSports = (request.SportIds ?? Array.Empty<Guid>()).Distinct().ToList();
            var validSports = await _repository.FilterValidComplexSportsAsync(complexId, distinctSports, ct);
            if (validSports.Count != distinctSports.Count)
            {
                return TypedResults.BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Deportes inválidos",
                    Detail = "Uno o más deportes seleccionados no están habilitados para este complejo."
                });
            }
        }

        if (request.IsCustomerRestricted)
        {
            var distinctCustomers = (request.CustomerIds ?? Array.Empty<Guid>()).Distinct().ToList();
            var validCustomers = await _repository.FilterValidComplexCustomersAsync(complexId, distinctCustomers, ct);
            if (validCustomers.Count != distinctCustomers.Count)
            {
                return TypedResults.BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Clientes inválidos",
                    Detail = "Uno o más clientes seleccionados no pertenecen a este complejo o fueron dados de baja."
                });
            }
        }

        var now = DateTimeOffset.UtcNow;
        var updateResult = await _repository.UpdateAsync(
            couponId,
            complexId,
            request,
            normalizedCode,
            userId,
            now,
            ct);

        switch (updateResult.Status)
        {
            case CouponUpdateStatus.NotFound:
                return TypedResults.NotFound();

            case CouponUpdateStatus.DuplicateCode:
                return TypedResults.Conflict(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Código de cupón duplicado",
                    Detail = updateResult.ErrorMessage
                });

            case CouponUpdateStatus.CancelledCannotEdit:
            case CouponUpdateStatus.LockedFieldsModified:
            case CouponUpdateStatus.LimitBelowConsumed:
                return TypedResults.BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Edición no permitida",
                    Detail = updateResult.ErrorMessage
                });
        }

        _logger.LogInformation(
            "Cupón {CouponId} actualizado en complejo {ComplexId} por usuario {UserId}",
            couponId,
            complexId,
            userId);

        var detail = await _repository.GetDetailByIdAsync(couponId, complexId, now, ct);
        return TypedResults.Ok(detail!);
    }

    public async Task<Results<NoContent, NotFound, Conflict<ProblemDetails>>> CancelAsync(
        Guid couponId,
        Guid complexId,
        Guid userId,
        CancelCouponRequest request,
        CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var result = await _repository.CancelAsync(couponId, complexId, request.Reason, userId, now, ct);

        switch (result.Status)
        {
            case CouponCancelStatus.NotFound:
                return TypedResults.NotFound();

            case CouponCancelStatus.AlreadyCancelled:
                return TypedResults.Conflict(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Cupón ya dado de baja",
                    Detail = "Este cupón ya se encuentra cancelado."
                });
        }

        _logger.LogInformation(
            "Cupón {CouponId} dado de baja definitivamente en complejo {ComplexId} por usuario {UserId}",
            couponId,
            complexId,
            userId);

        return TypedResults.NoContent();
    }

    public async Task<Ok<IReadOnlyList<EligibleCouponDto>>> GetEligibleAsync(
        Guid complexId,
        Guid sportId,
        Guid? customerId,
        string? customerPhone,
        CancellationToken ct)
    {
        var items = await _repository.GetEligibleCouponsAsync(
            complexId,
            sportId,
            customerId,
            customerPhone,
            DateTimeOffset.UtcNow,
            ct);

        return TypedResults.Ok(items);
    }

    public async Task<Results<Ok<ValidateCouponResponse>, BadRequest<ProblemDetails>>> ValidateAsync(
        Guid complexId,
        ValidateCouponRequest request,
        CancellationToken ct)
    {
        var result = await _repository.ValidateForPreviewAsync(
            complexId,
            request.Code,
            request.SportId,
            request.BasePriceAfterQuickDiscount,
            request.CustomerId,
            request.CustomerPhone,
            DateTimeOffset.UtcNow,
            ct);

        if (!result.Success || !result.CouponId.HasValue)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Cupón no aplicable",
                Detail = result.ErrorMessage ?? "El cupón no puede aplicarse a este turno."
            });
        }

        return TypedResults.Ok(new ValidateCouponResponse(
            result.CouponId.Value,
            result.CouponCode!,
            result.CouponName!,
            result.DiscountType!,
            result.DiscountValue,
            request.BasePriceAfterQuickDiscount,
            result.DiscountApplied,
            result.FinalPrice,
            result.RemainingTotalUses,
            result.RemainingCustomerUses));
    }
}
