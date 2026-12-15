using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612142103)]
public class AddCreatedAtIndexOnTournamentPayments : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE INDEX IF NOT EXISTS idx_tournament_payments_tournament_created_at
                ON tournament_payments (tournament_id, created_at);
        ");
    }

    public override void Down()
    {
        Execute.Sql("DROP INDEX IF EXISTS idx_tournament_payments_tournament_created_at;");
    }
}
