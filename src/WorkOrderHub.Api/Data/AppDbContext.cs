using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Technician> Technicians => Set<Technician>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(customer =>
        {
            customer.Property(c => c.Name).HasMaxLength(100);
            customer.Property(c => c.Phone).HasMaxLength(20);
            customer.Property(c => c.Address).HasMaxLength(200);
        });

        modelBuilder.Entity<Technician>(technician =>
        {
            technician.Property(t => t.Name).HasMaxLength(100);
            technician.Property(t => t.Phone).HasMaxLength(20);
        });

        modelBuilder.Entity<Part>(part =>
        {
            part.Property(p => p.PartNumber).HasMaxLength(50);
            part.HasIndex(p => p.PartNumber).IsUnique();
            part.Property(p => p.Name).HasMaxLength(100);
            part.Property(p => p.UnitPrice).HasPrecision(18, 2);
        });

        modelBuilder.Entity<WorkOrder>(workOrder =>
        {
            workOrder.Property(w => w.Description).HasMaxLength(500);
            workOrder.Property(w => w.Status).HasConversion<string>().HasMaxLength(20);

            // Restrict: the database refuses to delete a customer or technician who has jobs.
            workOrder.HasOne(w => w.Customer).WithMany()
                .HasForeignKey(w => w.CustomerId).OnDelete(DeleteBehavior.Restrict);
            workOrder.HasOne(w => w.Technician).WithMany()
                .HasForeignKey(w => w.TechnicianId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
