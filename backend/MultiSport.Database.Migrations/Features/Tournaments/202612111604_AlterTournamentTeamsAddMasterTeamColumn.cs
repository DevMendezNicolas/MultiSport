using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612111604)]
public class AlterTournamentTeamsAddMasterTeamColumn : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            ALTER TABLE tournament_teams
                ADD COLUMN master_team_id UUID NULL;

            ALTER TABLE tournament_teams
                ADD CONSTRAINT fk_tournament_teams_teams
                FOREIGN KEY (master_team_id)
                REFERENCES teams (id)
                ON DELETE RESTRICT;

            CREATE UNIQUE INDEX udx_tournament_teams_master_active
                ON tournament_teams (tournament_id, master_team_id)
                WHERE (master_team_id IS NOT NULL AND deleted_at IS NULL AND status <> 'replaced');

            CREATE INDEX idx_tournament_teams_master_team_id
                ON tournament_teams (master_team_id)
                WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DROP INDEX IF EXISTS idx_tournament_teams_master_team_id;
            DROP INDEX IF EXISTS udx_tournament_teams_master_active;
            ALTER TABLE tournament_teams DROP CONSTRAINT IF EXISTS fk_tournament_teams_teams;
            ALTER TABLE tournament_teams DROP COLUMN IF EXISTS master_team_id;
        ");
    }
}
