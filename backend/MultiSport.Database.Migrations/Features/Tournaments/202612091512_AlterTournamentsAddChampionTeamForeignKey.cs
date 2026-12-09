using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091512)]
public class AlterTournamentsAddChampionTeamForeignKey : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            ALTER TABLE tournaments
                ADD CONSTRAINT fk_tournaments_champion_team
                FOREIGN KEY (champion_team_id)
                REFERENCES tournament_teams (id)
                ON DELETE SET NULL;
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            ALTER TABLE tournaments
                DROP CONSTRAINT IF EXISTS fk_tournaments_champion_team;
        ");
    }
}
