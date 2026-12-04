using FluentValidation;
using GMSoft.Application.Common.Authorization;
using GMSoft.Application.Common.Exceptions;
using GMSoft.Application.Common.Interfaces;
using GMSoft.Application.Common.Interfaces.Repositories;
using GMSoft.Domain.Entities;
using MediatR;

namespace GMSoft.Application.Features.VehicleFuel;

/// <summary>Historial de cargas del camión. Sin fechas trae todo; las fechas son inclusivas.</summary>
public record GetFuelLoadsQuery(Guid VehicleId, DateOnly? From = null, DateOnly? To = null)
    : IRequest<IReadOnlyList<VehicleFuelLoadDto>>;

public class GetFuelLoadsQueryValidator : AbstractValidator<GetFuelLoadsQuery>
{
    public GetFuelLoadsQueryValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty().WithMessage("Elegí un vehículo.");
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From <= x.To)
            .WithMessage("La fecha desde no puede ser posterior a la fecha hasta.");
    }
}

public class GetFuelLoadsQueryHandler(
    IVehicleFuelRepository fuel, IVehicleRepository vehicles, IIdentityService identity, ICurrentUserService user)
    : IRequestHandler<GetFuelLoadsQuery, IReadOnlyList<VehicleFuelLoadDto>>
{
    public async Task<IReadOnlyList<VehicleFuelLoadDto>> Handle(GetFuelLoadsQuery request, CancellationToken cancellationToken)
    {
        if (!user.IsInRole(AppRoles.Admin))
            throw new ForbiddenException("Las cargas de combustible las ve la oficina.");
        if (!await vehicles.ExistsAsync(request.VehicleId, cancellationToken))
            throw new NotFoundException(nameof(Vehicle), request.VehicleId);

        var loads = await fuel.GetListAsync(request.VehicleId, request.From, request.To, cancellationToken);
        var names = await identity.GetUserNamesAsync(loads.Where(l => l.RegisteredByUserId.HasValue)
            .Select(l => l.RegisteredByUserId!.Value).Distinct().ToArray(), cancellationToken);

        return loads.Select(l => new VehicleFuelLoadDto(l.Id, l.FueledOn, l.Liters, l.TotalCost, l.Kilometers,
            l.IsFullTank, l.Notes, l.CreatedAt,
            l.RegisteredByUserId is Guid id && names.TryGetValue(id, out var name) ? name : null)).ToList();
    }
}
