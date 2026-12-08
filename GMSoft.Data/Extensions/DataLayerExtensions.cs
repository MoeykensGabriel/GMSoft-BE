using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using GMSoft.Application.Common.Interfaces;
using GMSoft.Application.Common.Interfaces.Repositories;
using GMSoft.Data.Context;
using GMSoft.Data.Identity;
using GMSoft.Data.Repositories;
using GMSoft.Data.Services;

namespace GMSoft.Data.Extensions;

public static class DataLayerExtensions
{
    public static IServiceCollection AddDataLayer(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // PostgreSQL + EF Core
        var umbralLento = TimeSpan.FromMilliseconds(configuration.GetValue("Database:SlowQueryMs", 500));
        services.AddSingleton(sp => new SlowQueryInterceptor(
            sp.GetService<ILogger<SlowQueryInterceptor>>() ?? NullLogger<SlowQueryInterceptor>.Instance, umbralLento));
        services.AddDbContext<AppDbContext>((sp, options) =>
            options.UseNpgsql(
                ResolveConnectionString(configuration),
                npgsql => npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)
            )
            .AddInterceptors(sp.GetRequiredService<SlowQueryInterceptor>())
        );

        // ASP.NET Identity
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequiredLength         = 8;
            options.Password.RequireDigit           = true;
            options.Password.RequireUppercase       = true;
            options.Password.RequireNonAlphanumeric = false;
            // El email es dato de contacto, no credencial: puede faltar. La unicidad
            // que importa es la del nombre de usuario, que Identity ya exige siempre.
            options.User.RequireUniqueEmail         = false;

            // Sin bloqueo de cuenta por contraseña equivocada (pedido del dueño, 23/10):
            // un chofer que se equivoca no puede quedarse sin salir a repartir.
            options.Lockout.AllowedForNewUsers      = false;
        })
        .AddRoles<ApplicationRole>()
        .AddEntityFrameworkStores<AppDbContext>();

        // Unit of Work — AppDbContext ya es Scoped, lo exponemos como IUnitOfWork
        services.AddScoped<GMSoft.Application.Common.Interfaces.IDatabaseProbe, GMSoft.Data.Services.DatabaseProbe>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());

        // Repositorio genérico. Los repositorios específicos por agregado se registran
        // debajo a medida que aparecen.
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

        // Repositorios por agregado
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IDriverRepository, DriverRepository>();
        services.AddScoped<IZoneRepository, ZoneRepository>();
        services.AddScoped<IVehicleRepository, VehicleRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<GMSoft.Application.Features.Customers.Removal.ICustomerRemovalRepository, CustomerRemovalRepository>();
        services.AddScoped<IRoutePlanningRepository, RoutePlanningRepository>();
        services.AddScoped<GMSoft.Application.Features.Vehicles.Schedule.IVehicleScheduleRepository, VehicleScheduleRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IDailySummaryRepository, DailySummaryRepository>();
        services.AddScoped<IVehiclePerformanceRepository, VehiclePerformanceRepository>();
        services.AddScoped<IDriverControlRepository, DriverControlRepository>();
        services.AddScoped<IAccessEventRepository, AccessEventRepository>();
        services.AddScoped<GMSoft.Application.Features.Inspections.IInspectionRepository, InspectionRepository>();
        services.AddScoped<GMSoft.Application.Features.Inspections.IInspectionReportRepository, InspectionReportRepository>();
        services.AddScoped<IVehicleKilometersRepository, VehicleKilometersRepository>();
        services.AddScoped<IRouteSheetRepository, RouteSheetRepository>();
        services.AddScoped<ISessionRestockRepository, SessionRestockRepository>();
        services.AddScoped<GMSoft.Application.Features.Sessions.Cancel.ISessionCancellationRepository, SessionCancellationRepository>();
        services.AddScoped<GMSoft.Application.Features.Sessions.Correction.IReceptionCorrectionRepository, ReceptionCorrectionRepository>();
        services.AddScoped<IVehicleLoadRepository, VehicleLoadRepository>();
        services.AddScoped<GMSoft.Application.Features.VehicleFuel.IVehicleFuelRepository, VehicleFuelRepository>();
        services.AddScoped<GMSoft.Application.Features.VehicleLoads.Ranges.IVehicleLoadRangeRepository, VehicleLoadRangeRepository>();
        services.AddScoped<IContainerBalanceRepository, ContainerBalanceRepository>();
        services.AddScoped<ICustomerPriceRepository, CustomerPriceRepository>();
        services.AddScoped<IContainerUnitRepository, ContainerUnitRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IPromotionRepository, PromotionRepository>();
        services.AddScoped<IPromotionSettingsRepository, PromotionSettingsRepository>();

        services.AddScoped<IWorkingHoursRepository, WorkingHoursRepository>();
        services.AddScoped<ICustomerActivitySettingsRepository, CustomerActivitySettingsRepository>();

        // Autenticación
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddSingleton<IPasswordVault, PasswordVault>();

        // FluentValidation — registra todos los validators del assembly de Data
        services.AddValidatorsFromAssembly(typeof(DataLayerExtensions).Assembly);

        return services;
    }

    /// <summary>
    /// Resuelve la connection string Postgres desde las variables que puede exponer
    /// Railway (CONNECTION_STRING / DATABASE_URL / DATABASE_PUBLIC_URL) o appsettings
    /// (DefaultConnection) en local. Railway la entrega como URI (postgresql://...),
    /// formato que Npgsql NO parsea: se convierte a key=value con SslMode.Prefer por defecto
    /// (permite la red interna sin TLS y respeta sslmode cuando la URI lo indica).
    /// </summary>
    private static string? ResolveConnectionString(IConfiguration configuration)
    {
        static string? NonEmpty(string? v) => string.IsNullOrWhiteSpace(v) ? null : v;

        var raw = NonEmpty(Environment.GetEnvironmentVariable("CONNECTION_STRING"))
               ?? NonEmpty(Environment.GetEnvironmentVariable("DATABASE_URL"))
               ?? NonEmpty(Environment.GetEnvironmentVariable("DATABASE_PUBLIC_URL"))
               ?? NonEmpty(configuration.GetConnectionString("DefaultConnection"));

        if (string.IsNullOrWhiteSpace(raw))
            return null; // EF tirará su error estándar de connection string faltante

        // Ya viene en formato key=value (local) → sin cambios.
        if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return raw;

        var uri      = new Uri(raw);
        var userInfo = uri.UserInfo.Split(':', 2);

        var csb = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host     = uri.Host,
            Port     = uri.Port > 0 ? uri.Port : 5432,
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
            Database = uri.AbsolutePath.TrimStart('/'),
            SslMode  = Npgsql.SslMode.Prefer,
        };

        // Prefer permite la red interna sin TLS; una URI puede exigir otro modo.
        foreach (var parameter in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = parameter.Split('=', 2);
            if (!Uri.UnescapeDataString(pair[0]).Equals("sslmode", StringComparison.OrdinalIgnoreCase))
                continue;

            var mode = pair.Length > 1 ? Uri.UnescapeDataString(pair[1]).Replace("-", "") : string.Empty;
            if (!Enum.TryParse<Npgsql.SslMode>(mode, true, out var sslMode) || !Enum.IsDefined(sslMode))
                throw new ArgumentException("El sslmode de la URL de PostgreSQL no es valido.");

            csb.SslMode = sslMode;
        }

        return csb.ConnectionString;
    }
}
