using GMSoft.Domain.Entities;

namespace GMSoft.Application.Features.VehicleFuel;

public record VehicleFuelLoadDto(
    Guid      Id,
    DateOnly  FueledOn,
    decimal   Liters,
    decimal?  TotalCost,
    int?      Kilometers,
    bool      IsFullTank,
    string?   Notes,
    DateTime  RegisteredAt,
    string?   RegisteredByName);

public interface IVehicleFuelRepository
{
    Task AddAsync(VehicleFuelLoad load, CancellationToken ct);
    Task<VehicleFuelLoad?> GetAsync(Guid vehicleId, Guid id, CancellationToken ct);

    /// <summary>Borrado lógico: SaveChangesAsync lo convierte en IsDeleted + DeletedAt.</summary>
    void Remove(VehicleFuelLoad load);

    /// <summary>Las cargas del camión, de la más nueva a la más vieja. Fechas inclusivas.</summary>
    Task<IReadOnlyList<VehicleFuelLoad>> GetListAsync(Guid vehicleId, DateOnly? from, DateOnly? to, CancellationToken ct);
}
