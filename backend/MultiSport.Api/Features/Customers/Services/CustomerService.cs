using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Customers.Models.Dtos;
using MultiSport.Api.Features.Customers.Models.Entities;
using MultiSport.Api.Features.Customers.Repositories;
using Npgsql;

namespace MultiSport.Api.Features.Customers.Services;

public sealed class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _repository;
    private readonly ILogger<CustomerService> _logger;

    public CustomerService(ICustomerRepository repository, ILogger<CustomerService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Results<Ok<PagedCustomersResponse>, BadRequest<ProblemDetails>>> GetPagedAsync(
        Guid complexId,
        string? query,
        string? customerType,
        bool? isActive,
        int page,
        int pageSize,
        string? sortBy,
        string? sortDir,
        CancellationToken ct)
    {
        if (!CustomerSortConstants.TryNormalizeSort(
                sortBy,
                sortDir,
                out var normalizedSortBy,
                out var normalizedSortDir,
                out var errorMessage))
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Parámetro de ordenamiento inválido",
                Detail = errorMessage
            });
        }

        var result = await _repository.GetPagedAsync(
            complexId,
            query,
            customerType,
            isActive,
            page,
            pageSize,
            normalizedSortBy,
            normalizedSortDir,
            ct);

        return TypedResults.Ok(result);
    }

    public async Task<Results<Ok<CustomerDetailResponse>, NotFound>> GetDetailByIdAsync(
        Guid complexId,
        Guid customerId,
        CancellationToken ct)
    {
        var detail = await _repository.GetDetailByIdAsync(complexId, customerId, ct);
        return detail is null ? TypedResults.NotFound() : TypedResults.Ok(detail);
    }

    public async Task<Results<Ok<CustomerHistoryResponse>, NotFound>> GetHistoryAsync(
        Guid complexId,
        Guid customerId,
        string? activityType,
        CancellationToken ct)
    {
        var exists = await _repository.GetEntityByIdAsync(complexId, customerId, ct);
        if (exists is null)
        {
            return TypedResults.NotFound();
        }

        var items = await _repository.GetHistoryAsync(complexId, customerId, activityType, ct);
        return TypedResults.Ok(new CustomerHistoryResponse(customerId, items));
    }

    public async Task<Results<Created<CustomerDetailResponse>, Conflict<ProblemDetails>>> CreateAsync(
        Guid complexId,
        Guid userId,
        CreateCustomerRequest request,
        CancellationToken ct)
    {
        var normalizedDoc = CustomerConstants.NormalizeDocumentNumber(request.DocumentNumber);

        if (normalizedDoc is not null)
        {
            var duplicate = await _repository.ExistsDocumentInComplexAsync(complexId, normalizedDoc, null, ct);
            if (duplicate)
            {
                return TypedResults.Conflict(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Documento duplicado",
                    Detail = "Ya existe un cliente registrado en este complejo con el mismo DNI o CUIT/CUIL."
                });
            }
        }

        var now = DateTimeOffset.UtcNow;
        var entity = new CustomerEntity
        {
            Id = Guid.NewGuid(),
            ComplexId = complexId,
            CustomerType = CustomerConstants.NormalizeType(request.CustomerType),
            Name = request.Name.Trim(),
            DocumentNumber = normalizedDoc,
            Phone = request.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            IsActive = true,
            CreatedAt = now,
            CreatedBy = userId,
            UpdatedAt = now,
            UpdatedBy = userId
        };

        try
        {
            await _repository.CreateAsync(entity, ct);
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            _logger.LogWarning("Conflicto de unicidad al crear cliente en complejo {ComplexId}: {Constraint}", complexId, ex.ConstraintName);
            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Documento duplicado",
                Detail = "Ya existe un cliente registrado en este complejo con el mismo DNI o CUIT/CUIL."
            });
        }

        _logger.LogInformation("Cliente {CustomerId} creado en complejo {ComplexId}", entity.Id, complexId);
        var created = await _repository.GetDetailByIdAsync(complexId, entity.Id, ct);
        return TypedResults.Created($"/api/v1/customers/{entity.Id}", created!);
    }

    public async Task<Results<Ok<CustomerDetailResponse>, NotFound, Conflict<ProblemDetails>>> UpdateAsync(
        Guid complexId,
        Guid userId,
        Guid customerId,
        UpdateCustomerRequest request,
        CancellationToken ct)
    {
        var existing = await _repository.GetEntityByIdAsync(complexId, customerId, ct);
        if (existing is null)
        {
            return TypedResults.NotFound();
        }

        var normalizedDoc = CustomerConstants.NormalizeDocumentNumber(request.DocumentNumber);
        if (normalizedDoc is not null)
        {
            var duplicate = await _repository.ExistsDocumentInComplexAsync(complexId, normalizedDoc, customerId, ct);
            if (duplicate)
            {
                return TypedResults.Conflict(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Documento duplicado",
                    Detail = "Ya existe otro cliente registrado en este complejo con el mismo DNI o CUIT/CUIL."
                });
            }
        }

        existing.CustomerType = CustomerConstants.NormalizeType(request.CustomerType);
        existing.Name = request.Name.Trim();
        existing.DocumentNumber = normalizedDoc;
        existing.Phone = request.Phone.Trim();
        existing.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        existing.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        existing.UpdatedAt = DateTimeOffset.UtcNow;
        existing.UpdatedBy = userId;

        try
        {
            var updated = await _repository.UpdateAsync(existing, ct);
            if (!updated)
            {
                return TypedResults.NotFound();
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            _logger.LogWarning("Conflicto de unicidad al actualizar cliente {CustomerId}: {Constraint}", customerId, ex.ConstraintName);
            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Documento duplicado",
                Detail = "Ya existe otro cliente registrado en este complejo con el mismo DNI o CUIT/CUIL."
            });
        }

        _logger.LogInformation("Cliente {CustomerId} actualizado en complejo {ComplexId}", customerId, complexId);
        var detail = await _repository.GetDetailByIdAsync(complexId, customerId, ct);
        return TypedResults.Ok(detail!);
    }

    public async Task<Results<Ok<CustomerDetailResponse>, NotFound>> UpdateStatusAsync(
        Guid complexId,
        Guid userId,
        Guid customerId,
        UpdateCustomerStatusRequest request,
        CancellationToken ct)
    {
        var updated = await _repository.UpdateStatusAsync(
            complexId,
            customerId,
            request.IsActive,
            userId,
            DateTimeOffset.UtcNow,
            ct);

        if (!updated)
        {
            return TypedResults.NotFound();
        }

        _logger.LogInformation("Estado de cliente {CustomerId} actualizado a IsActive={IsActive}", customerId, request.IsActive);
        var detail = await _repository.GetDetailByIdAsync(complexId, customerId, ct);
        return TypedResults.Ok(detail!);
    }
}
