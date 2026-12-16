using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Bookings;

[Migration(202612121005)]
public class AlterBookingsTableAddEventColumn : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            ALTER TABLE bookings
                ADD COLUMN event_id UUID NULL;

            ALTER TABLE bookings
                ADD CONSTRAINT fk_bookings_events
                FOREIGN KEY (event_id)
                REFERENCES events (id)
                ON DELETE SET NULL;

            CREATE INDEX idx_bookings_event_id
                ON bookings (event_id)
                WHERE (event_id IS NOT NULL AND deleted_at IS NULL);

            CREATE UNIQUE INDEX udx_bookings_event_court
                ON bookings (event_id, court_id)
                WHERE (event_id IS NOT NULL AND deleted_at IS NULL AND status NOT IN ('cancelled', 'expired'));
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DROP INDEX IF EXISTS udx_bookings_event_court;
            DROP INDEX IF EXISTS idx_bookings_event_id;
            ALTER TABLE bookings DROP CONSTRAINT IF EXISTS fk_bookings_events;
            ALTER TABLE bookings DROP COLUMN IF EXISTS event_id;
        ");
    }
}
