using Microsoft.EntityFrameworkCore;
using RentCar.Api.Models;

namespace RentCar.Api.Data;

public sealed class RentCarDbContext(DbContextOptions<RentCarDbContext> options) : DbContext(options)
{
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Reserva> Reservas => Set<Reserva>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Cliente>(entity =>
        {
            entity.Property(cliente => cliente.Nombre).HasMaxLength(120).IsRequired();
        });
        modelBuilder.Entity<Reserva>(entity =>
        {
            entity.Property(reserva => reserva.Vehiculo).HasMaxLength(160).IsRequired();
            entity.Property(reserva => reserva.Estado).HasConversion<string>().HasMaxLength(20);
            entity.HasOne<Cliente>().WithMany().HasForeignKey(reserva => reserva.ClienteId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(reserva => reserva.ClienteId);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Reservas_Fechas", "\"FechaFin\" >= \"FechaInicio\"");
                table.HasCheckConstraint("CK_Reservas_Estado",
                    "\"Estado\" IN ('Confirmada', 'EnCurso', 'Completada', 'Cancelada')");
            });
        });
    }
}
