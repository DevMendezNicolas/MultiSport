using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091506)]
public class CreateTournamentMatchesTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE tournament_matches (
                id UUID DEFAULT gen_random_uuid(),
                tournament_id UUID NOT NULL,
                stage_id UUID NOT NULL,
                group_id UUID NULL,
                booking_id UUID NULL,
                round_number INT NOT NULL,
                round_label VARCHAR(60) NULL,
                match_order INT NOT NULL DEFAULT 1,
                leg_number INT NOT NULL DEFAULT 1,
                tie_key VARCHAR(40) NULL,
                home_team_id UUID NULL,
                away_team_id UUID NULL,
                home_placeholder VARCHAR(80) NULL,
                away_placeholder VARCHAR(80) NULL,
                home_seed INT NULL,
                away_seed INT NULL,
                next_match_id UUID NULL,
                next_match_slot VARCHAR(10) NULL,
                loser_next_match_id UUID NULL,
                loser_next_match_slot VARCHAR(10) NULL,
                is_bye BOOLEAN NOT NULL DEFAULT FALSE,
                status VARCHAR(30) NOT NULL DEFAULT 'unscheduled',
                duration_minutes INT NULL,
                match_fee_per_team_override NUMERIC(10, 2) NULL,
                home_score INT NULL,
                away_score INT NULL,
                home_penalty_score INT NULL,
                away_penalty_score INT NULL,
                winner_team_id UUID NULL,
                walkover_winner_side VARCHAR(10) NULL,
                notes TEXT NULL,
                completed_at_utc TIMESTAMPTZ NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_tournament_matches PRIMARY KEY (id),
                CONSTRAINT fk_tournament_matches_tournaments FOREIGN KEY (tournament_id)
                    REFERENCES tournaments (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_matches_stages FOREIGN KEY (stage_id)
                    REFERENCES tournament_stages (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_matches_groups FOREIGN KEY (group_id)
                    REFERENCES tournament_groups (id) ON DELETE SET NULL,
                CONSTRAINT fk_tournament_matches_bookings FOREIGN KEY (booking_id)
                    REFERENCES bookings (id) ON DELETE SET NULL,
                CONSTRAINT fk_tournament_matches_home_team FOREIGN KEY (home_team_id)
                    REFERENCES tournament_teams (id) ON DELETE RESTRICT,
                CONSTRAINT fk_tournament_matches_away_team FOREIGN KEY (away_team_id)
                    REFERENCES tournament_teams (id) ON DELETE RESTRICT,
                CONSTRAINT fk_tournament_matches_winner_team FOREIGN KEY (winner_team_id)
                    REFERENCES tournament_teams (id) ON DELETE SET NULL,
                CONSTRAINT fk_tournament_matches_next_match FOREIGN KEY (next_match_id)
                    REFERENCES tournament_matches (id) ON DELETE SET NULL,
                CONSTRAINT fk_tournament_matches_loser_next_match FOREIGN KEY (loser_next_match_id)
                    REFERENCES tournament_matches (id) ON DELETE SET NULL,
                CONSTRAINT ck_tournament_matches_status CHECK (status IN ('unscheduled', 'scheduled', 'completed', 'walkover', 'cancelled')),
                CONSTRAINT ck_tournament_matches_diff_teams CHECK (home_team_id IS NULL OR away_team_id IS NULL OR home_team_id <> away_team_id),
                CONSTRAINT ck_tournament_matches_scores CHECK ((home_score IS NULL OR home_score >= 0) AND (away_score IS NULL OR away_score >= 0)),
                CONSTRAINT ck_tournament_matches_penalties CHECK ((home_penalty_score IS NULL OR home_penalty_score >= 0) AND (away_penalty_score IS NULL OR away_penalty_score >= 0)),
                CONSTRAINT ck_tournament_matches_duration CHECK (duration_minutes IS NULL OR (duration_minutes >= 15 AND duration_minutes <= 240 AND duration_minutes % 15 = 0)),
                CONSTRAINT ck_tournament_matches_leg CHECK (leg_number IN (1, 2)),
                CONSTRAINT ck_tournament_matches_fee_override CHECK (match_fee_per_team_override IS NULL OR match_fee_per_team_override >= 0)
            );

            CREATE INDEX idx_tournament_matches_tournament_stage
                ON tournament_matches (tournament_id, stage_id, round_number)
                WHERE (deleted_at IS NULL);

            CREATE UNIQUE INDEX udx_tournament_matches_booking_id
                ON tournament_matches (booking_id)
                WHERE (booking_id IS NOT NULL AND deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("tournament_matches");
    }
}
