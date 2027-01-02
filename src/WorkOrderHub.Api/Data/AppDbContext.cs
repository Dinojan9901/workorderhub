using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Technician> Technicians => Set<Technician>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<LateJob> LateJobs => Set<LateJob>();   // a view, only for reading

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
            part.Property(p => p.RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<WorkOrder>(workOrder =>
        {
            workOrder.Property(w => w.Description).HasMaxLength(500);
            workOrder.Property(w => w.CreatedBy).HasMaxLength(50);
            workOrder.Property(w => w.RowVersion).IsRowVersion();
            workOrder.Property(w => w.Status).HasConversion<string>().HasMaxLength(20);

            // Like a phone book sorted by status, then by due date. The late-jobs report and the job list
            // can jump to the open jobs and do not read the finished ones.
            workOrder.HasIndex(w => new { w.Status, w.DueAt });

            // Restrict: the database refuses to delete a customer or technician who has jobs.
            workOrder.HasOne(w => w.Customer).WithMany()
                .HasForeignKey(w => w.CustomerId).OnDelete(DeleteBehavior.Restrict);
            workOrder.HasOne(w => w.Technician).WithMany()
                .HasForeignKey(w => w.TechnicianId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockMovement>(movement =>
        {
            movement.Property(m => m.Type).HasConversion<string>().HasMaxLength(20);
            movement.Property(m => m.UnitPrice).HasPrecision(18, 2);
            movement.Property(m => m.CreatedBy).HasMaxLength(50);

            movement.HasOne(m => m.Part).WithMany()
                .HasForeignKey(m => m.PartId).OnDelete(DeleteBehavior.Restrict);
            movement.HasOne(m => m.WorkOrder).WithMany()
                .HasForeignKey(m => m.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.UserName).HasMaxLength(50);
            user.HasIndex(u => u.UserName).IsUnique();
            user.Property(u => u.PasswordHash).HasMaxLength(200);
            user.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);

            user.HasOne(u => u.Technician).WithMany()
                .HasForeignKey(u => u.TechnicianId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditEntry>(audit =>
        {
            audit.Property(a => a.Entity).HasMaxLength(50);
            audit.Property(a => a.Field).HasMaxLength(50);
            audit.Property(a => a.ChangedBy).HasMaxLength(50);
            audit.Property(a => a.OldValue).HasMaxLength(500);   // as long as the longest audited text
            audit.Property(a => a.NewValue).HasMaxLength(500);
            audit.HasIndex(a => new { a.Entity, a.EntityId });   // "all changes of work order 5"
        });

        // ToView: the migrations don't make a table for it. The view itself is SQL in the AddReports migration.
        modelBuilder.Entity<LateJob>(job =>
        {
            job.HasNoKey().ToView("LateJobs");
            job.Property(j => j.Status).HasConversion<string>();
        });
    }
}
