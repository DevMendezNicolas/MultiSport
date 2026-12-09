using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091509)]
public class CreateTournamentSuspensionsTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE tournament_suspensions (
                id UUID DEFAULT gen_random_uuid(),
                tournament_id UUID NOT NULL,
                stage_id UUID NULL,
                team_id UUID NOT NULL,
                player_id UUID NOT NULL,
                source_match_id UUID NULL,
                reason VARCHAR(30) NOT NULL,
                matches_total INT NOT NULL DEFAULT 1,
                matches_served INT NOT NULL DEFAULT 0,
                status VARCHAR(20) NOT NULL DEFAULT 'active',
                is_manual_override BOOLEAN NOT NULL DEFAULT FALSE,
                notes VARCHAR(255) NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_tournament_suspensions PRIMARY KEY (id),
                CONSTRAINT fk_tournament_suspensions_tournaments FOREIGN KEY (tournament_id)
                    REFERENCES tournaments (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_suspensions_stages FOREIGN KEY (stage_id)
                    REFERENCES tournament_stages (id) ON DELETE SET NULL,
                CONSTRAINT fk_tournament_suspensions_teams FOREIGN KEY (team_id)
                    REFERENCES tournament_teams (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_suspensions_players FOREIGN KEY (player_id)
                    REFERENCES tournament_players (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_suspensions_matches FOREIGN KEY (source_match_id)
                    REFERENCES tournament_matches (id) ON DELETE SET NULL,
                CONSTRAINT ck_tournament_suspensions_reason CHECK (reason IN ('red_card', 'yellow_accumulation', 'manual')),
                CONSTRAINT ck_tournament_suspensions_status CHECK (status IN ('active', 'served', 'lifted')),
                CONSTRAINT ck_tournament_suspensions_counts CHECK (matches_total >= 1 AND matches_served >= 0)
            );

            CREATE INDEX idx_tournament_suspensions_active
                ON tournament_suspensions (tournament_id, player_id)
                WHERE (deleted_at IS NULL AND status = 'active');
        ");
    }

    public override void Down()
    {
        Delete.Table("tournament_suspensions");
    }
}
