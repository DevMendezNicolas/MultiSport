using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612111603)]
public class CreateTeamPlayersTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE team_players (
                id UUID DEFAULT gen_random_uuid(),
                team_id UUID NOT NULL,
                player_id UUID NOT NULL,
                default_jersey_number INT NULL,
                is_captain BOOLEAN NOT NULL DEFAULT FALSE,
                is_active BOOLEAN NOT NULL DEFAULT TRUE,
                joined_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                left_at TIMESTAMPTZ NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_team_players PRIMARY KEY (id),
                CONSTRAINT fk_team_players_teams FOREIGN KEY (team_id)
                    REFERENCES teams (id) ON DELETE CASCADE,
                CONSTRAINT fk_team_players_players FOREIGN KEY (player_id)
                    REFERENCES players (id) ON DELETE RESTRICT,
                CONSTRAINT ck_team_players_jersey CHECK (
                    default_jersey_number IS NULL OR (default_jersey_number >= 0 AND default_jersey_number <= 999)
                )
            );

            CREATE UNIQUE INDEX uq_team_players_active_membership
                ON team_players (team_id, player_id)
                WHERE (is_active = TRUE AND deleted_at IS NULL);

            CREATE INDEX idx_team_players_team_id
                ON team_players (team_id)
                WHERE (deleted_at IS NULL);

            CREATE INDEX idx_team_players_player_id
                ON team_players (player_id)
                WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("team_players");
    }
}
