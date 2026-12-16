using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Customers;

[Migration(202612142105)]
public class AddComplexCreatedAtIndexOnCustomers : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE INDEX IF NOT EXISTS idx_customers_complex_created_at
                ON customers (complex_id, created_at)
                WHERE deleted_at IS NULL;
        ");
    }

    public override void Down()
    {
        Execute.Sql("DROP INDEX IF EXISTS idx_customers_complex_created_at;");
    }
}
