using BookingApi.Application.Abstractions;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;
using BookingApi.Domain.Entities;

namespace BookingApi.Application.Services;

public interface IServiceCatalogService
{
    Task<IReadOnlyList<ServiceDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    Task<Result<ServiceDto>> CreateAsync(SaveServiceRequest request, CancellationToken cancellationToken);

    Task<Result<ServiceDto>> UpdateAsync(int id, SaveServiceRequest request, CancellationToken cancellationToken);

    Task<Result> DeactivateAsync(int id, CancellationToken cancellationToken);
}

public sealed class ServiceCatalogService(IServiceOfferingRepository services, IUnitOfWork unitOfWork)
    : IServiceCatalogService
{
    public async Task<IReadOnlyList<ServiceDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        var all = await services.ListAsync(includeInactive, cancellationToken);
        return all.Select(s => s.ToDto()).ToList();
    }

    public async Task<Result<ServiceDto>> CreateAsync(SaveServiceRequest request, CancellationToken cancellationToken)
    {
        if (await services.NameExistsAsync(request.Name.Trim(), excludingId: null, cancellationToken))
        {
            return Errors.Services.NameTaken;
        }

        var service = new ServiceOffering(request.Name, request.Description, request.DurationMinutes, request.Price);
        services.Add(service);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return service.ToDto();
    }

    public async Task<Result<ServiceDto>> UpdateAsync(int id, SaveServiceRequest request, CancellationToken cancellationToken)
    {
        var service = await services.GetByIdAsync(id, cancellationToken);
        if (service is null)
        {
            return Errors.Services.NotFound(id);
        }

        if (await services.NameExistsAsync(request.Name.Trim(), excludingId: id, cancellationToken))
        {
            return Errors.Services.NameTaken;
        }

        service.Update(request.Name, request.Description, request.DurationMinutes, request.Price);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return service.ToDto();
    }

    public async Task<Result> DeactivateAsync(int id, CancellationToken cancellationToken)
    {
        var service = await services.GetByIdAsync(id, cancellationToken);
        if (service is null)
        {
            return Errors.Services.NotFound(id);
        }

        // Soft delete: existing bookings keep pointing at the service.
        service.Deactivate();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
