using GMSoft.Application.Common.Authorization;
using GMSoft.Application.Common.Exceptions;
using GMSoft.Application.Common.Interfaces;
using GMSoft.Domain.Entities;
using MediatR;

namespace GMSoft.Application.Features.VehicleFuel;

/// <summary>Anula una carga cargada por error. Es borrado lógico: la fila queda en la base.</summary>
public record DeleteFuelLoadCommand(Guid VehicleId, Guid FuelLoadId) : IRequest;

public class DeleteFuelLoadCommandHandler(
    IVehicleFuelRepository fuel, ICurrentUserService user, IUnitOfWork work) : IRequestHandler<DeleteFuelLoadCommand>
{
    public async Task Handle(DeleteFuelLoadCommand request, CancellationToken cancellationToken)
    {
        if (!user.IsInRole(AppRoles.Admin))
            throw new ForbiddenException("Las cargas de combustible las corrige la oficina.");

        var load = await fuel.GetAsync(request.VehicleId, request.FuelLoadId, cancellationToken)
            ?? throw new NotFoundException(nameof(VehicleFuelLoad), request.FuelLoadId);
        fuel.Remove(load);
        await work.SaveChangesAsync(cancellationToken);
    }
}
