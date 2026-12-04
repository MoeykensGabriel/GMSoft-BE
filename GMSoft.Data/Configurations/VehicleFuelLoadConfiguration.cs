using GMSoft.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GMSoft.Data.Configurations;

public class VehicleFuelLoadConfiguration : IEntityTypeConfiguration<VehicleFuelLoad>
{
    public void Configure(EntityTypeBuilder<VehicleFuelLoad> builder)
    {
        builder.ToTable("VehicleFuelLoads", t =>
            t.HasCheckConstraint("CK_VehicleFuelLoads_Liters_Positive", "\"Liters\" > 0"));
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Liters).HasPrecision(8, 2);
        builder.Property(f => f.TotalCost).HasPrecision(18, 2);
        builder.Property(f => f.Notes).HasMaxLength(250);

        // La consulta de siempre es el historial de un camión por fecha.
        builder.HasIndex(f => new { f.VehicleId, f.FueledOn });

        builder.HasOne(f => f.Vehicle)
               .WithMany()
               .HasForeignKey(f => f.VehicleId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
