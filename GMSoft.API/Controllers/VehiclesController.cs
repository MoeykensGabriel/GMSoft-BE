using GMSoft.API.Modules;
using GMSoft.Application.Features.Vehicles.KilometersCheck;
using GMSoft.Application.Features.Vehicles.Correction;
using GMSoft.Application.Common.Authorization;
using GMSoft.Application.Common.Models;
using GMSoft.Application.Features.Vehicles.Common;
using GMSoft.Application.Features.Vehicles.Create;
using GMSoft.Application.Features.Vehicles.Delete;
using GMSoft.Application.Features.Vehicles.GetById;
using GMSoft.Application.Features.Vehicles.GetList;
using GMSoft.Application.Features.Vehicles.LoadStatus;
using GMSoft.Application.Features.Vehicles.Update;
using GMSoft.Application.Features.VehicleLoads.Clear;
using GMSoft.Application.Features.VehicleLoads.Common;
using GMSoft.Application.Features.VehicleLoads.GetPending;
using GMSoft.Application.Features.VehicleLoads.GetRemoved;
using GMSoft.Application.Features.VehicleLoads.GetPendingSummary;
using GMSoft.Application.Features.VehicleLoads.Register;
using GMSoft.Application.Features.VehicleLoads.Remove;
using GMSoft.Application.Features.VehicleLoads.UpdateDays;
using GMSoft.Application.Features.VehicleLoads.Ranges;
using GMSoft.Application.Features.VehicleFuel;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GMSoft.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = AppRoles.AdminOrDriver)]
public class VehiclesController : ControllerBase
{
    private readonly ISender _mediator;

    public VehiclesController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<PagedResult<VehicleDto>>> GetList(
        [FromQuery] GetVehiclesQuery query,
        CancellationToken cancellationToken)
        => Ok(await _mediator.Send(query, cancellationToken));

    /// <summary>
    /// El chofer lo lee para ver el vehiculo que tiene asignado y su kilometraje
    /// al abrir la sesion.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<VehicleDto>> GetById(Guid id, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetVehicleByIdQuery(id), cancellationToken));

    [HttpGet("kilometers-readings/pending")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<IReadOnlyList<KilometersReadingDto>>> GetPendingKilometersReadings(CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetPendingKilometersReadingsQuery(), cancellationToken));

    [HttpPost("kilometers-readings/{id:guid}/accept")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> AcceptKilometersReading(Guid id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new ResolveKilometersReadingCommand(id, true), cancellationToken);
        return NoContent();
    }

    [HttpPost("kilometers-readings/{id:guid}/reject")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> RejectKilometersReading(Guid id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new ResolveKilometersReadingCommand(id, false), cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/kilometers-corrections")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<IReadOnlyList<VehicleKilometersCorrectionDto>>> GetKilometersCorrections(
        Guid id, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetVehicleKilometersCorrectionsQuery(id), cancellationToken));

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<Guid>> Create(
        CreateVehicleCommand command,
        CancellationToken cancellationToken)
    {
        var id = await _mediator.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, id);
    }

    [HttpGet("{id:guid}/load-ranges")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<IReadOnlyList<VehicleLoadRangeDto>>> GetLoadRanges(
        Guid id, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetVehicleLoadRangesQuery(id), cancellationToken));

    [HttpPut("{id:guid}/load-ranges")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> SaveLoadRanges(
        Guid id, SaveVehicleLoadRangesCommand command, CancellationToken cancellationToken)
    {
        await _mediator.Send(command with { VehicleId = id }, cancellationToken);
        return NoContent();
    }

    // Combustible (control de gastos): es del módulo "control", como el resto del control de la flota.
    /// <summary>Litros que entran en el tanque. Con null se borra.</summary>
    [HttpPut("{id:guid}/fuel-tank")]
    [RequiresModule(InstallationModules.Control)]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> SetFuelTankCapacity(
        Guid id, SetFuelTankCapacityCommand command, CancellationToken cancellationToken)
    {
        await _mediator.Send(command with { VehicleId = id }, cancellationToken);
        return NoContent();
    }

    /// <summary>Historial de cargas de combustible, de la más nueva a la más vieja.</summary>
    [HttpGet("{id:guid}/fuel-loads")]
    [RequiresModule(InstallationModules.Control)]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<IReadOnlyList<VehicleFuelLoadDto>>> GetFuelLoads(
        Guid id, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetFuelLoadsQuery(id, from, to), cancellationToken));

    [HttpPost("{id:guid}/fuel-loads")]
    [RequiresModule(InstallationModules.Control)]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<Guid>> RegisterFuelLoad(
        Guid id, RegisterFuelLoadCommand command, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(command with { VehicleId = id }, cancellationToken));

    /// <summary>Anula una carga cargada por error.</summary>
    [HttpDelete("{id:guid}/fuel-loads/{fuelLoadId:guid}")]
    [RequiresModule(InstallationModules.Control)]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> DeleteFuelLoad(Guid id, Guid fuelLoadId, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteFuelLoadCommand(id, fuelLoadId), cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateVehicleCommand command,
        CancellationToken cancellationToken)
    {
        await _mediator.Send(command with { Id = id }, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteVehicleCommand(id), cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// La flota con su estado de carga: cual esta en la calle y cual ya tiene
    /// mercaderia arriba. Es lo que decide que camiones se pueden cargar.
    /// </summary>
    [HttpGet("load-status")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<IReadOnlyList<VehicleLoadStatusDto>>> GetLoadStatus(
        CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetVehiclesLoadStatusQuery(), cancellationToken));

    /// <summary>
    /// Lo que el camion tiene cargado y todavia no salio. El chofer tambien lo lee:
    /// al abrir la salida confirma que es lo que ve arriba del camion.
    /// </summary>
    [HttpGet("{id:guid}/load")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<IReadOnlyList<VehicleLoadLineDto>>> GetPendingLoad(
        Guid id,
        CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetPendingVehicleLoadQuery(id), cancellationToken));

    /// <summary>
    /// La oficina sube mercaderia al camion antes de que salga. Se rechaza si el
    /// camion esta en la calle: eso es una recarga en ruta sobre la salida abierta.
    /// </summary>
    [HttpPost("{id:guid}/load")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<RegisterVehicleLoadResult>> RegisterLoad(
        Guid id,
        RegisterVehicleLoadCommand command,
        CancellationToken cancellationToken)
        => Ok(await _mediator.Send(command with { VehicleId = id }, cancellationToken));

    /// <summary>
    /// La carga pendiente sumada por producto, con los días de la próxima salida.
    /// Es la vista del chofer: una línea por producto aunque se haya cargado en tandas.
    /// </summary>
    [HttpGet("{id:guid}/load/summary")]
    public async Task<ActionResult<VehicleLoadSummaryDto>> GetPendingLoadSummary(
        Guid id,
        CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetPendingVehicleLoadSummaryQuery(id), cancellationToken));

    /// <summary>Configura los días de la próxima salida sin alterar cantidades cargadas.</summary>
    [HttpPut("{id:guid}/load/route-days")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> UpdateRouteDays(Guid id, UpdateVehicleRouteDaysCommand command, CancellationToken cancellationToken)
    {
        await _mediator.Send(command with { VehicleId = id }, cancellationToken);
        return NoContent();
    }

    /// <summary>Historial de lo que se bajo del camion antes de salir.</summary>
    [HttpGet("{id:guid}/load/removed")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<IReadOnlyList<RemovedVehicleLoadDto>>> GetRemovedLoads(Guid id, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetRemovedVehicleLoadsQuery(id), cancellationToken));

    /// <summary>Vacia el camion: baja toda la carga que todavia no salio.</summary>
    [HttpDelete("{id:guid}/load")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<int>> ClearLoad(Guid id, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new ClearVehicleLoadCommand(id), cancellationToken));

    /// <summary>Baja del camion una carga que todavia no salio.</summary>
    [HttpDelete("{id:guid}/load/{loadId:guid}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> RemoveLoad(
        Guid id,
        Guid loadId,
        CancellationToken cancellationToken)
    {
        await _mediator.Send(new RemoveVehicleLoadCommand(id, loadId), cancellationToken);
        return NoContent();
    }
}
