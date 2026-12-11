using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612111605)]
public class AlterTournamentPlayersAddPlayerColumn : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            ALTER TABLE tournament_players
                ADD COLUMN player_id UUID NULL;

            ALTER TABLE tournament_players
                ADD CONSTRAINT fk_tournament_players_players
                FOREIGN KEY (player_id)
                REFERENCES players (id)
                ON DELETE RESTRICT;

            CREATE UNIQUE INDEX udx_tournament_players_player_tournament
                ON tournament_players (tournament_id, player_id)
                WHERE (player_id IS NOT NULL AND deleted_at IS NULL AND is_active = TRUE);

            CREATE INDEX idx_tournament_players_player_id
                ON tournament_players (player_id)
                WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DROP INDEX IF EXISTS idx_tournament_players_player_id;
            DROP INDEX IF EXISTS udx_tournament_players_player_tournament;
            ALTER TABLE tournament_players DROP CONSTRAINT IF EXISTS fk_tournament_players_players;
            ALTER TABLE tournament_players DROP COLUMN IF EXISTS player_id;
        ");
    }
}
