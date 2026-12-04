using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using GMSoft.Application.Common.Authorization;
using GMSoft.Application.Common.Interfaces;
using GMSoft.Data.Identity;
using GMSoft.Domain.Common;
using GMSoft.Domain.Entities;

namespace GMSoft.Data.Context;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>, IUnitOfWork
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // Catálogo y personas
    public DbSet<Product> Products => Set<Product>();
    public DbSet<VehicleKilometersCorrection> VehicleKilometersCorrections => Set<VehicleKilometersCorrection>();
    public DbSet<VehicleKilometersReading> VehicleKilometersReadings => Set<VehicleKilometersReading>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<VehicleFuelLoad> VehicleFuelLoads => Set<VehicleFuelLoad>();
    public DbSet<Driver> Drivers => Set<Driver>();
    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerProductPrice> CustomerProductPrices => Set<CustomerProductPrice>();

    // Reparto
    public DbSet<DeliverySession> DeliverySessions => Set<DeliverySession>();
    public DbSet<DeliverySessionZone> DeliverySessionZones => Set<DeliverySessionZone>();
    public DbSet<RouteOrderChange> RouteOrderChanges => Set<RouteOrderChange>();
    public DbSet<AccessEvent> AccessEvents => Set<AccessEvent>();
    public DbSet<SessionStockMovement> SessionStockMovements => Set<SessionStockMovement>();
    public DbSet<SessionRestock> SessionRestocks => Set<SessionRestock>();
    public DbSet<VehicleLoad> VehicleLoads => Set<VehicleLoad>();
    public DbSet<VehicleLoadRange> VehicleLoadRanges => Set<VehicleLoadRange>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<DeliveryItem> DeliveryItems => Set<DeliveryItem>();

    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<PromotionLine> PromotionLines => Set<PromotionLine>();
    public DbSet<PromotionContainerMovement> PromotionContainerMovements => Set<PromotionContainerMovement>();
    public DbSet<PromotionSettings> PromotionSettings => Set<PromotionSettings>();

    // Envases
    public DbSet<ContainerMovement> ContainerMovements => Set<ContainerMovement>();
    public DbSet<CustomerContainerBalance> CustomerContainerBalances => Set<CustomerContainerBalance>();
    public DbSet<ContainerUnit> ContainerUnits => Set<ContainerUnit>();
    public DbSet<CustomerInspection> CustomerInspections => Set<CustomerInspection>();

    // Cobranza
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<SessionCashSettlement> SessionCashSettlements => Set<SessionCashSettlement>();
    public DbSet<SessionReceptionCorrection> SessionReceptionCorrections => Set<SessionReceptionCorrection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Aplicar todas las configuraciones IEntityTypeConfiguration de esta capa
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        SearchText.Register(modelBuilder);

        // Global query filter de soft delete para todas las entidades que heredan BaseEntity.
        // Las tablas de Identity no heredan de BaseEntity, así que quedan afuera.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(BaseEntity).IsAssignableFrom(entityType.ClrType)) continue;

            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var property  = Expression.Property(parameter, nameof(BaseEntity.IsDeleted));
            var filter    = Expression.Lambda(Expression.Not(property), parameter);

            entityType.SetQueryFilter(filter);
        }

        SeedRoles(modelBuilder);
    }

    /// <summary>
    /// Los roles van sembrados con Guid y ConcurrencyStamp fijos. Si fueran
    /// generados, cada migración detectaría un cambio y volvería a escribirlos.
    /// </summary>
    private static void SeedRoles(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ApplicationRole>().HasData(
            new ApplicationRole
            {
                Id               = Guid.Parse("00000000-0000-0000-0000-000000000001"),
                Name             = AppRoles.Admin,
                NormalizedName   = AppRoles.Admin.ToUpperInvariant(),
                ConcurrencyStamp = "b1f1b1c0-0000-0000-0000-000000000001"
            },
            new ApplicationRole
            {
                Id               = Guid.Parse("00000000-0000-0000-0000-000000000002"),
                Name             = AppRoles.Driver,
                NormalizedName   = AppRoles.Driver.ToUpperInvariant(),
                ConcurrencyStamp = "b1f1b1c0-0000-0000-0000-000000000002"
            },
            new ApplicationRole
            {
                Id               = Guid.Parse("00000000-0000-0000-0000-000000000003"),
                Name             = AppRoles.Inspector,
                NormalizedName   = AppRoles.Inspector.ToUpperInvariant(),
                ConcurrencyStamp = "b1f1b1c0-0000-0000-0000-000000000003"
            });
    }

    /// <summary>
    /// Envuelve la operacion en una transaccion, con la estrategia de reintentos de
    /// Npgsql. La estrategia es necesaria: sin ella, un reintento sobre una
    /// transaccion manual falla en vez de reintentar.
    /// </summary>
    public async Task ExecuteInTransactionAsync(
        Func<Task> action,
        CancellationToken cancellationToken = default)
    {
        var strategy = Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
            await action();
            await transaction.CommitAsync(cancellationToken);
        });
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var entries = ChangeTracker.Entries<BaseEntity>();

        foreach (var entry in entries)
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.Id        = entry.Entity.Id == Guid.Empty ? Guid.NewGuid() : entry.Entity.Id;
                    entry.Entity.CreatedAt = DateTime.UtcNow;
                    entry.Entity.UpdatedAt = DateTime.UtcNow;
                    break;

                case EntityState.Modified:
                    entry.Entity.UpdatedAt = DateTime.UtcNow;
                    break;

                case EntityState.Deleted:
                    // Interceptar deletes físicos y convertirlos en soft delete
                    entry.State            = EntityState.Modified;
                    entry.Entity.IsDeleted = true;
                    entry.Entity.DeletedAt = DateTime.UtcNow;
                    entry.Entity.UpdatedAt = DateTime.UtcNow;
                    break;
            }
        }

        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
            { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation,
              ConstraintName: "IX_DeliverySessions_OpenVehicle" or "IX_DeliverySessions_OpenDriver" })
        {
            throw new GMSoft.Application.Common.Exceptions.ConflictException(
                "El camion o el chofer ya tiene una salida abierta.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
            { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation,
              ConstraintName: "IX_SessionRestocks_ClientRequestId" })
        {
            // Solo esta restriccion representa un reintento de recarga.
            foreach (var entry in ChangeTracker.Entries().Where(e =>
                e.State == EntityState.Added && (e.Entity is SessionRestock ||
                    e.Entity is SessionStockMovement { SessionRestock: not null })).ToList())
                entry.State = EntityState.Detached;
            throw new GMSoft.Application.Common.Exceptions.DuplicateRestockRequestException(ex);
        }
    }
}
