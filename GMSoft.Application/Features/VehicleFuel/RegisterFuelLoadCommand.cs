using FluentValidation;
using GMSoft.Application.Common;
using GMSoft.Application.Common.Authorization;
using GMSoft.Application.Common.Exceptions;
using GMSoft.Application.Common.Interfaces;
using GMSoft.Application.Common.Interfaces.Repositories;
using GMSoft.Domain.Entities;
using MediatR;

namespace GMSoft.Application.Features.VehicleFuel;

public record RegisterFuelLoadCommand(
    Guid     VehicleId,
    DateOnly FueledOn,
    decimal  Liters,
    decimal? TotalCost = null,
    int?     Kilometers = null,
    bool     IsFullTank = false,
    string?  Notes = null) : IRequest<Guid>;

public class RegisterFuelLoadCommandValidator : AbstractValidator<RegisterFuelLoadCommand>
{
    public RegisterFuelLoadCommandValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty().WithMessage("Elegí un vehículo.");
        RuleFor(x => x.FueledOn).NotEmpty().WithMessage("Indicá el día de la carga.");
        RuleFor(x => x.Liters)
            .GreaterThan(0).LessThanOrEqualTo(SetFuelTankCapacityCommandValidator.MaxCapacityLiters)
            .WithMessage($"Los litros deben ser mayores que 0 y hasta {SetFuelTankCapacityCommandValidator.MaxCapacityLiters}.")
            .PrecisionScale(8, 2, true).WithMessage("Usá hasta dos decimales en los litros.");
        RuleFor(x => x.TotalCost)
            .GreaterThanOrEqualTo(0).WithMessage("El costo no puede ser negativo.")
            .PrecisionScale(18, 2, true).WithMessage("Usá hasta dos decimales en el costo.");
        RuleFor(x => x.Kilometers)
            .GreaterThanOrEqualTo(0).WithMessage("El kilometraje no puede ser negativo.");
        RuleFor(x => x.Notes).MaximumLength(250);
    }
}

public class RegisterFuelLoadCommandHandler(
    IVehicleFuelRepository fuel, IVehicleRepository vehicles, ICurrentUserService user,
    IUnitOfWork work, TimeProvider clock) : IRequestHandler<RegisterFuelLoadCommand, Guid>
{
    public async Task<Guid> Handle(RegisterFuelLoadCommand request, CancellationToken cancellationToken)
    {
        if (!user.IsInRole(AppRoles.Admin))
            throw new ForbiddenException("Las cargas de combustible las registra la oficina.");

        var vehicle = await vehicles.GetByIdAsync(request.VehicleId, cancellationToken)
            ?? throw new NotFoundException(nameof(Vehicle), request.VehicleId);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime.Add(BusinessTime.Offset));
        if (request.FueledOn > today)
            throw new BadRequestException("La carga no puede tener una fecha futura.");

        if (vehicle.FuelTankCapacityLiters is decimal capacity && request.Liters > capacity)
            throw new BadRequestException(
                $"Se cargaron {request.Liters:0.##} L, pero en el tanque entran {capacity:0.##} L.");

        var load = new VehicleFuelLoad
        {
            VehicleId          = vehicle.Id,
            FueledOn           = request.FueledOn,
            Liters             = request.Liters,
            TotalCost          = request.TotalCost,
            Kilometers         = request.Kilometers,
            IsFullTank         = request.IsFullTank,
            Notes              = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            RegisteredByUserId = user.UserId
        };
        await fuel.AddAsync(load, cancellationToken);
        await work.SaveChangesAsync(cancellationToken);
        return load.Id;
    }
}
