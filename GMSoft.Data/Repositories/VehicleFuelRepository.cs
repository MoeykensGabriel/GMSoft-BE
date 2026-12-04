using GMSoft.Application.Features.VehicleFuel;
using GMSoft.Data.Context;
using GMSoft.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GMSoft.Data.Repositories;

public class VehicleFuelRepository(AppDbContext db) : IVehicleFuelRepository
{
    public async Task AddAsync(VehicleFuelLoad load, CancellationToken ct)
        => await db.VehicleFuelLoads.AddAsync(load, ct);

    public async Task<VehicleFuelLoad?> GetAsync(Guid vehicleId, Guid id, CancellationToken ct)
        => await db.VehicleFuelLoads.FirstOrDefaultAsync(f => f.Id == id && f.VehicleId == vehicleId, ct);

    public void Remove(VehicleFuelLoad load) => db.VehicleFuelLoads.Remove(load);

    public async Task<IReadOnlyList<VehicleFuelLoad>> GetListAsync(
        Guid vehicleId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var query = db.VehicleFuelLoads.AsNoTracking().Where(f => f.VehicleId == vehicleId);
        if (from is DateOnly desde) query = query.Where(f => f.FueledOn >= desde);
        if (to is DateOnly hasta) query = query.Where(f => f.FueledOn <= hasta);
        // Mismo día: la última registrada primero.
        return await query.OrderByDescending(f => f.FueledOn).ThenByDescending(f => f.CreatedAt).ToListAsync(ct);
    }
}
