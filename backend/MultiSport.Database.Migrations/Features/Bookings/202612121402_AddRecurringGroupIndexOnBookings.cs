using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Bookings;

[Migration(202612121402)]
public class AddRecurringGroupIndexOnBookings : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE INDEX IF NOT EXISTS idx_bookings_recurring_group_active
                ON bookings (recurring_group_id, start_time_utc)
                WHERE recurring_group_id IS NOT NULL
                  AND deleted_at IS NULL
                  AND status <> 'cancelled';
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DROP INDEX IF EXISTS idx_bookings_recurring_group_active;
        ");
    }
}
