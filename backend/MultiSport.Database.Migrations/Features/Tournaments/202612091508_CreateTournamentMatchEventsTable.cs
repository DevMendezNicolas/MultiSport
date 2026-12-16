using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091508)]
public class CreateTournamentMatchEventsTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE tournament_match_events (
                id UUID DEFAULT gen_random_uuid(),
                tournament_id UUID NOT NULL,
                match_id UUID NOT NULL,
                team_id UUID NOT NULL,
                player_id UUID NOT NULL,
                event_type VARCHAR(20) NOT NULL,
                quantity INT NOT NULL DEFAULT 1,
                minute INT NULL,
                notes VARCHAR(255) NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_tournament_match_events PRIMARY KEY (id),
                CONSTRAINT fk_tournament_match_events_tournaments FOREIGN KEY (tournament_id)
                    REFERENCES tournaments (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_match_events_matches FOREIGN KEY (match_id)
                    REFERENCES tournament_matches (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_match_events_teams FOREIGN KEY (team_id)
                    REFERENCES tournament_teams (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_match_events_players FOREIGN KEY (player_id)
                    REFERENCES tournament_players (id) ON DELETE CASCADE,
                CONSTRAINT ck_tournament_match_events_type CHECK (event_type IN ('goal', 'own_goal', 'point', 'yellow_card', 'red_card')),
                CONSTRAINT ck_tournament_match_events_qty CHECK (quantity >= 1)
            );

            CREATE INDEX idx_tournament_match_events_match_id
                ON tournament_match_events (match_id)
                WHERE (deleted_at IS NULL);

            CREATE INDEX idx_tournament_match_events_player_id
                ON tournament_match_events (tournament_id, player_id)
                WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("tournament_match_events");
    }
}
