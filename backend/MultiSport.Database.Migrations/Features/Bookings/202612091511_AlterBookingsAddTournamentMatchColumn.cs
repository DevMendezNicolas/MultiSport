using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Bookings;

[Migration(202612091511)]
public class AlterBookingsAddTournamentMatchColumn : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            ALTER TABLE bookings
                ADD COLUMN tournament_match_id UUID NULL;

            ALTER TABLE bookings
                ADD CONSTRAINT fk_bookings_tournament_matches
                FOREIGN KEY (tournament_match_id)
                REFERENCES tournament_matches (id)
                ON DELETE SET NULL;

            CREATE UNIQUE INDEX udx_bookings_tournament_match_id
                ON bookings (tournament_match_id)
                WHERE (tournament_match_id IS NOT NULL AND deleted_at IS NULL AND status NOT IN ('cancelled', 'expired'));
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DROP INDEX IF EXISTS udx_bookings_tournament_match_id;
            ALTER TABLE bookings DROP CONSTRAINT IF EXISTS fk_bookings_tournament_matches;
            ALTER TABLE bookings DROP COLUMN IF EXISTS tournament_match_id;
        ");
    }
}
