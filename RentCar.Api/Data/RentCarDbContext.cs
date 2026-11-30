using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RentCar.Api.Models;

namespace RentCar.Api.Data;

public sealed class RentCarDbContext(DbContextOptions<RentCarDbContext> options) : DbContext(options)
{
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<Vehiculo> Vehiculos => Set<Vehiculo>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Cliente>(entity =>
        {
            entity.Property(cliente => cliente.Nombre).HasMaxLength(120).IsRequired();
        });
        modelBuilder.Entity<Vehiculo>(entity =>
        {
            entity.Property(vehiculo => vehiculo.Placa).HasMaxLength(12).UseCollation("NOCASE");
            entity.HasIndex(vehiculo => vehiculo.Placa).IsUnique();
            entity.Property(vehiculo => vehiculo.Marca).HasMaxLength(40);
            entity.Property(vehiculo => vehiculo.Modelo).HasMaxLength(160).IsRequired();
            entity.Property(vehiculo => vehiculo.Color).HasMaxLength(40);
            entity.Property(vehiculo => vehiculo.PrecioPorDia).HasColumnName("PrecioPorDiaCentavos")
                .HasConversion(new ValueConverter<decimal, long>(precio => (long)(precio * 100m), centavos => centavos / 100m));
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Vehiculos_Precio", "\"PrecioPorDiaCentavos\" IS NULL OR \"PrecioPorDiaCentavos\" > 0");
                table.HasCheckConstraint("CK_Vehiculos_Anio", "\"Anio\" IS NULL OR \"Anio\" BETWEEN 1886 AND 2100");
            });
            entity.HasData(VehiculosIniciales.Crear());
        });
        modelBuilder.Entity<Reserva>(entity =>
        {
            entity.Property(reserva => reserva.Vehiculo).HasMaxLength(160).IsRequired();
            entity.Property(reserva => reserva.Estado).HasConversion<string>().HasMaxLength(20);
            entity.HasOne<Cliente>().WithMany().HasForeignKey(reserva => reserva.ClienteId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(reserva => reserva.ClienteId);
            entity.HasOne<Vehiculo>().WithMany().HasForeignKey(reserva => reserva.VehiculoId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Reservas_Fechas", "\"FechaFin\" >= \"FechaInicio\"");
                table.HasCheckConstraint("CK_Reservas_Estado",
                    "\"Estado\" IN ('Confirmada', 'EnCurso', 'Completada', 'Cancelada')");
            });
        });
    }
}
