using System.Reflection;
using GMSoft.API.Controllers;
using GMSoft.API.Modules;
using GMSoft.Application.Common;
using GMSoft.Application.Common.Exceptions;
using GMSoft.Application.Features.VehicleFuel;
using GMSoft.Application.Features.Vehicles.GetById;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;

namespace GMSoft.IntegrationTests;

[Collection("PostgreSQL")]
public class VehicleFuelLoadTests(PostgresFixture fixture)
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.Add(BusinessTime.Offset));

    [Fact]
    public async Task Capacidad_se_guarda_se_ve_en_el_vehiculo_y_se_borra_con_null()
    {
        var f = await new Scenario(fixture).Seed(open: false);
        Assert.Null((await f.Send(new GetVehicleByIdQuery(f.VehicleId), true)).FuelTankCapacityLiters);

        await f.Send(new SetFuelTankCapacityCommand(f.VehicleId, 60.5m), true);
        Assert.Equal(60.5m, (await f.Send(new GetVehicleByIdQuery(f.VehicleId), true)).FuelTankCapacityLiters);

        await f.Send(new SetFuelTankCapacityCommand(f.VehicleId, null), true);
        Assert.Null((await f.Send(new GetVehicleByIdQuery(f.VehicleId), true)).FuelTankCapacityLiters);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2000.01)]
    [InlineData(50.123)]
    public async Task Capacidad_invalida_no_se_guarda(decimal capacity)
    {
        var f = await new Scenario(fixture).Seed(open: false);
        await Assert.ThrowsAsync<ValidationException>(() =>
            f.Send(new SetFuelTankCapacityCommand(f.VehicleId, capacity), true));
        Assert.Null((await f.Send(new GetVehicleByIdQuery(f.VehicleId), true)).FuelTankCapacityLiters);
    }

    [Fact]
    public async Task Registrar_y_listar_de_la_mas_nueva_a_la_mas_vieja_con_quien_la_cargo()
    {
        var f = await new Scenario(fixture).Seed(open: false);
        var other = await new Scenario(fixture).Seed(open: false);
        await other.Send(new RegisterFuelLoadCommand(other.VehicleId, Today, 10), true);

        var old = await f.Send(new RegisterFuelLoadCommand(f.VehicleId, Today.AddDays(-5), 35, 50000, 1000, true, " YPF ticket 12 "), true);
        var recent = await f.Send(new RegisterFuelLoadCommand(f.VehicleId, Today, 20.25m), true);

        var rows = await f.Send(new GetFuelLoadsQuery(f.VehicleId), true);
        Assert.Equal([recent, old], rows.Select(r => r.Id));
        var first = rows[1];
        Assert.Equal(Today.AddDays(-5), first.FueledOn);
        Assert.Equal(35m, first.Liters);
        Assert.Equal(50000m, first.TotalCost);
        Assert.Equal(1000, first.Kilometers);
        Assert.True(first.IsFullTank);
        Assert.Equal("YPF ticket 12", first.Notes);
        Assert.Equal(f.AdminId.ToString("N"), first.RegisteredByName);
        Assert.Null(rows[0].TotalCost);
        Assert.False(rows[0].IsFullTank);

        // El filtro por fechas es inclusivo.
        var range = await f.Send(new GetFuelLoadsQuery(f.VehicleId, Today.AddDays(-5), Today.AddDays(-5)), true);
        Assert.Equal(old, Assert.Single(range).Id);
    }

    [Fact]
    public async Task No_entra_en_el_tanque_y_fecha_futura_se_rechazan()
    {
        var f = await new Scenario(fixture).Seed(open: false);
        await f.Send(new SetFuelTankCapacityCommand(f.VehicleId, 40), true);

        var error = await Assert.ThrowsAsync<BadRequestException>(() =>
            f.Send(new RegisterFuelLoadCommand(f.VehicleId, Today, 40.5m), true));
        Assert.Contains("40", error.Message);
        await Assert.ThrowsAsync<BadRequestException>(() =>
            f.Send(new RegisterFuelLoadCommand(f.VehicleId, Today.AddDays(2), 10), true));

        // Justo la capacidad sí entra.
        await f.Send(new RegisterFuelLoadCommand(f.VehicleId, Today, 40), true);
        Assert.Single(await f.Send(new GetFuelLoadsQuery(f.VehicleId), true));
    }

    [Theory]
    [InlineData(0, null, null)]
    [InlineData(-5, null, null)]
    [InlineData(10.555, null, null)]
    [InlineData(10, -1, null)]
    [InlineData(10, null, -1)]
    public async Task Datos_invalidos_no_se_guardan(decimal liters, int? cost, int? kilometers)
    {
        var f = await new Scenario(fixture).Seed(open: false);
        await Assert.ThrowsAsync<ValidationException>(() => f.Send(
            new RegisterFuelLoadCommand(f.VehicleId, Today, liters, cost, kilometers), true));
        await Assert.ThrowsAsync<ValidationException>(() => f.Send(
            new RegisterFuelLoadCommand(f.VehicleId, Today, 10, Notes: new string('x', 251)), true));
        await Assert.ThrowsAsync<ValidationException>(() => f.Send(
            new GetFuelLoadsQuery(f.VehicleId, Today, Today.AddDays(-1)), true));
        Assert.Empty(await f.Send(new GetFuelLoadsQuery(f.VehicleId), true));
    }

    [Fact]
    public async Task Anular_es_borrado_logico_y_solo_del_mismo_camion()
    {
        var f = await new Scenario(fixture).Seed(open: false);
        var other = await new Scenario(fixture).Seed(open: false);
        var id = await f.Send(new RegisterFuelLoadCommand(f.VehicleId, Today, 30), true);

        // Con el id de otro camión no la encuentra.
        await Assert.ThrowsAsync<NotFoundException>(() => other.Send(new DeleteFuelLoadCommand(other.VehicleId, id), true));

        await f.Send(new DeleteFuelLoadCommand(f.VehicleId, id), true);
        Assert.Empty(await f.Send(new GetFuelLoadsQuery(f.VehicleId), true));
        var row = await f.Read(db => db.VehicleFuelLoads.IgnoreQueryFilters().SingleAsync(l => l.Id == id));
        Assert.True(row.IsDeleted);
        Assert.NotNull(row.DeletedAt);
        await Assert.ThrowsAsync<NotFoundException>(() => f.Send(new DeleteFuelLoadCommand(f.VehicleId, id), true));
    }

    [Fact]
    public async Task Vehiculo_inexistente_es_not_found()
    {
        var f = await new Scenario(fixture).Seed(open: false);
        var missing = Guid.NewGuid();
        await Assert.ThrowsAsync<NotFoundException>(() => f.Send(new SetFuelTankCapacityCommand(missing, 50), true));
        await Assert.ThrowsAsync<NotFoundException>(() => f.Send(new RegisterFuelLoadCommand(missing, Today, 10), true));
        await Assert.ThrowsAsync<NotFoundException>(() => f.Send(new GetFuelLoadsQuery(missing), true));
    }

    [Fact]
    public async Task Chofer_no_puede_ver_ni_cargar_ni_anular()
    {
        var f = await new Scenario(fixture).Seed(open: false);
        var id = await f.Send(new RegisterFuelLoadCommand(f.VehicleId, Today, 30), true);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Send(new SetFuelTankCapacityCommand(f.VehicleId, 50)));
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Send(new RegisterFuelLoadCommand(f.VehicleId, Today, 10)));
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Send(new GetFuelLoadsQuery(f.VehicleId)));
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Send(new DeleteFuelLoadCommand(f.VehicleId, id)));
        Assert.Single(await f.Send(new GetFuelLoadsQuery(f.VehicleId), true));
    }

    [Fact]
    public void Endpoints_son_solo_admin_del_modulo_control_y_tienen_las_rutas_esperadas()
    {
        var expected = new (string Method, Type Verb, string Template)[]
        {
            (nameof(VehiclesController.SetFuelTankCapacity), typeof(HttpPutAttribute), "{id:guid}/fuel-tank"),
            (nameof(VehiclesController.GetFuelLoads), typeof(HttpGetAttribute), "{id:guid}/fuel-loads"),
            (nameof(VehiclesController.RegisterFuelLoad), typeof(HttpPostAttribute), "{id:guid}/fuel-loads"),
            (nameof(VehiclesController.DeleteFuelLoad), typeof(HttpDeleteAttribute), "{id:guid}/fuel-loads/{fuelLoadId:guid}"),
        };
        foreach (var (name, verb, template) in expected)
        {
            var method = typeof(VehiclesController).GetMethod(name)!;
            Assert.Equal("Admin", method.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
            // Gastos es del módulo "control": en el plan base responde 403.
            Assert.Equal(InstallationModules.Control, method.GetCustomAttribute<RequiresModuleAttribute>()!.Module);
            Assert.Equal(template, ((HttpMethodAttribute)method.GetCustomAttribute(verb)!).Template);
        }
    }
}
