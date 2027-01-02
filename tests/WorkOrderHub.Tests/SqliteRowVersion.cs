using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace WorkOrderHub.Tests;

// SQL Server fills a rowversion column by itself. SQLite cannot, so in the fast tests each new row gets
// a random value that never changes. That means these tests cannot prove anything about conflicts:
// the tests on the real SQL Server do that.
public class SqliteRowVersion(ModelCustomizerDependencies dependencies) : RelationalModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties().Where(p => p.IsConcurrencyToken))
                property.SetDefaultValueSql("randomblob(8)");
    }
}
