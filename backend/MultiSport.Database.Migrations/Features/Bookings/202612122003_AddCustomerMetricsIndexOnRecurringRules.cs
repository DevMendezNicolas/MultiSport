using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Bookings;

[Migration(202612122003)]
public class AddCustomerMetricsIndexOnRecurringRules : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE INDEX idx_recurring_rules_complex_customer
                ON recurring_booking_rules (complex_id, customer_id)
                WHERE (deleted_at IS NULL AND customer_id IS NOT NULL);
        ");
    }

    public override void Down()
    {
        Execute.Sql("DROP INDEX IF EXISTS idx_recurring_rules_complex_customer;");
    }
}
