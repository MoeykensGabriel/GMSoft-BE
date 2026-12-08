using FluentValidation;
using GMSoft.Application.Common.Authorization;
using GMSoft.Application.Common.Exceptions;
using GMSoft.Application.Common.Interfaces;
using GMSoft.Application.Common.Interfaces.Repositories;
using GMSoft.Domain.Entities;
using MediatR;

namespace GMSoft.Application.Features.VehicleFuel;

/// <summary>Litros que entran en el tanque del camión. Null lo borra.</summary>
public record SetFuelTankCapacityCommand(Guid VehicleId, decimal? CapacityLiters) : IRequest;

public class SetFuelTankCapacityCommandValidator : AbstractValidator<SetFuelTankCapacityCommand>
{
    public const decimal MaxCapacityLiters = 2000;

    public SetFuelTankCapacityCommandValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty().WithMessage("Elegí un vehículo.");
        RuleFor(x => x.CapacityLiters)
            .GreaterThan(0).LessThanOrEqualTo(MaxCapacityLiters)
            .WithMessage($"La capacidad del tanque debe ser mayor que 0 y hasta {MaxCapacityLiters} litros.")
            .PrecisionScale(8, 2, true).WithMessage("Usá hasta dos decimales.");
    }
}

public class SetFuelTankCapacityCommandHandler(
    IVehicleRepository vehicles, ICurrentUserService user, IUnitOfWork work) : IRequestHandler<SetFuelTankCapacityCommand>
{
    public async Task Handle(SetFuelTankCapacityCommand request, CancellationToken cancellationToken)
    {
        if (!user.IsInRole(AppRoles.Admin))
            throw new ForbiddenException("La capacidad del tanque la carga la oficina.");

        var vehicle = await vehicles.GetByIdAsync(request.VehicleId, cancellationToken)
            ?? throw new NotFoundException(nameof(Vehicle), request.VehicleId);
        vehicle.FuelTankCapacityLiters = request.CapacityLiters;
        vehicles.Update(vehicle);
        await work.SaveChangesAsync(cancellationToken);
    }
}
