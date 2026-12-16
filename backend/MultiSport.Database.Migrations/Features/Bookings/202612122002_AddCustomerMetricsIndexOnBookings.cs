using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Bookings;

[Migration(202612122002)]
public class AddCustomerMetricsIndexOnBookings : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE INDEX idx_bookings_complex_customer
                ON bookings (complex_id, customer_id)
                WHERE (deleted_at IS NULL AND event_id IS NULL AND status <> 'blocked' AND customer_id IS NOT NULL);
        ");
    }

    public override void Down()
    {
        Execute.Sql("DROP INDEX IF EXISTS idx_bookings_complex_customer;");
    }
}
