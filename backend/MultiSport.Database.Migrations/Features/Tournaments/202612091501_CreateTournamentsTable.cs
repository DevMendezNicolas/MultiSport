using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091501)]
public class CreateTournamentsTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE tournaments (
                id UUID DEFAULT gen_random_uuid(),
                complex_id UUID NOT NULL,
                sport_id UUID NOT NULL,
                name VARCHAR(150) NOT NULL,
                description TEXT NULL,
                format VARCHAR(30) NOT NULL,
                scoring_mode VARCHAR(20) NOT NULL,
                status VARCHAR(30) NOT NULL DEFAULT 'draft',
                start_date DATE NOT NULL,
                end_date DATE NULL,
                match_duration_minutes INT NOT NULL DEFAULT 60,
                is_home_and_away BOOLEAN NOT NULL DEFAULT FALSE,
                has_third_place_match BOOLEAN NOT NULL DEFAULT FALSE,
                group_count INT NULL,
                qualifiers_per_group INT NULL,
                best_third_places_count INT NOT NULL DEFAULT 0,
                playoff_qualifiers_count INT NULL,
                playoff_home_and_away BOOLEAN NOT NULL DEFAULT FALSE,
                playoff_advantage_mode VARCHAR(30) NOT NULL DEFAULT 'penalties',
                min_players_per_team INT NOT NULL DEFAULT 1,
                max_players_per_team INT NOT NULL DEFAULT 15,
                points_win INT NOT NULL DEFAULT 3,
                points_draw INT NOT NULL DEFAULT 1,
                points_loss INT NOT NULL DEFAULT 0,
                sets_to_win INT NULL,
                yellow_cards_for_suspension INT NOT NULL DEFAULT 3,
                reset_yellow_cards_on_playoffs BOOLEAN NOT NULL DEFAULT FALSE,
                registration_fee_per_team NUMERIC(10, 2) NOT NULL DEFAULT 0.00,
                match_fee_per_team NUMERIC(10, 2) NOT NULL DEFAULT 0.00,
                fixture_mode VARCHAR(20) NOT NULL DEFAULT 'random',
                champion_team_id UUID NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_tournaments PRIMARY KEY (id),
                CONSTRAINT fk_tournaments_complexes FOREIGN KEY (complex_id)
                    REFERENCES complexes (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournaments_sports FOREIGN KEY (sport_id)
                    REFERENCES sports (id) ON DELETE RESTRICT,
                CONSTRAINT ck_tournaments_format CHECK (format IN ('league', 'knockout', 'league_playoffs', 'groups_playoffs')),
                CONSTRAINT ck_tournaments_scoring_mode CHECK (scoring_mode IN ('goals_points', 'sets_games')),
                CONSTRAINT ck_tournaments_status CHECK (status IN ('draft', 'in_progress', 'completed', 'cancelled')),
                CONSTRAINT ck_tournaments_duration CHECK (match_duration_minutes >= 15 AND match_duration_minutes <= 240 AND match_duration_minutes % 15 = 0),
                CONSTRAINT ck_tournaments_players_range CHECK (min_players_per_team >= 1 AND max_players_per_team >= min_players_per_team),
                CONSTRAINT ck_tournaments_fees CHECK (registration_fee_per_team >= 0 AND match_fee_per_team >= 0),
                CONSTRAINT ck_tournaments_yellow_limit CHECK (yellow_cards_for_suspension >= 0),
                CONSTRAINT ck_tournaments_playoff_advantage CHECK (playoff_advantage_mode IN ('penalties', 'higher_seed_advantage')),
                CONSTRAINT ck_tournaments_fixture_mode CHECK (fixture_mode IN ('random', 'manual'))
            );

            CREATE INDEX idx_tournaments_complex_id ON tournaments (complex_id) WHERE (deleted_at IS NULL);
            CREATE INDEX idx_tournaments_complex_status ON tournaments (complex_id, status) WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("tournaments");
    }
}
