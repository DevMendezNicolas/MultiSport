using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Bookings;

[Migration(202612142101)]
public class AddCreatedAtIndexOnPayments : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE INDEX IF NOT EXISTS idx_payments_created_at
                ON payments (status, created_at);
        ");
    }

    public override void Down()
    {
        Execute.Sql("DROP INDEX IF EXISTS idx_payments_created_at;");
    }
}
