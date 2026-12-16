using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Events;

[Migration(202612142102)]
public class AddCreatedAtIndexOnEventPayments : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE INDEX IF NOT EXISTS idx_event_payments_created_at
                ON event_payments (status, created_at);
        ");
    }

    public override void Down()
    {
        Execute.Sql("DROP INDEX IF EXISTS idx_event_payments_created_at;");
    }
}
