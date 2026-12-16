using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091505)]
public class CreateTournamentPlayersTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE tournament_players (
                id UUID DEFAULT gen_random_uuid(),
                tournament_id UUID NOT NULL,
                team_id UUID NOT NULL,
                full_name VARCHAR(150) NOT NULL,
                document_number VARCHAR(30) NOT NULL,
                phone VARCHAR(50) NULL,
                jersey_number INT NULL,
                is_captain BOOLEAN NOT NULL DEFAULT FALSE,
                is_active BOOLEAN NOT NULL DEFAULT TRUE,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_tournament_players PRIMARY KEY (id),
                CONSTRAINT fk_tournament_players_tournaments FOREIGN KEY (tournament_id)
                    REFERENCES tournaments (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_players_teams FOREIGN KEY (team_id)
                    REFERENCES tournament_teams (id) ON DELETE CASCADE,
                CONSTRAINT ck_tournament_players_jersey CHECK (jersey_number IS NULL OR (jersey_number >= 0 AND jersey_number <= 999))
            );

            CREATE UNIQUE INDEX udx_tournament_players_dni_tournament
                ON tournament_players (tournament_id, UPPER(document_number))
                WHERE (deleted_at IS NULL AND is_active = TRUE);

            CREATE INDEX idx_tournament_players_team_id
                ON tournament_players (team_id)
                WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("tournament_players");
    }
}
