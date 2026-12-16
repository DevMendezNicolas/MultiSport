using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091507)]
public class CreateTournamentMatchSetsTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE tournament_match_sets (
                id UUID DEFAULT gen_random_uuid(),
                match_id UUID NOT NULL,
                set_number INT NOT NULL,
                home_games INT NOT NULL,
                away_games INT NOT NULL,
                home_tiebreak_points INT NULL,
                away_tiebreak_points INT NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

                CONSTRAINT pk_tournament_match_sets PRIMARY KEY (id),
                CONSTRAINT fk_tournament_match_sets_matches FOREIGN KEY (match_id)
                    REFERENCES tournament_matches (id) ON DELETE CASCADE,
                CONSTRAINT uq_tournament_match_sets_number UNIQUE (match_id, set_number),
                CONSTRAINT ck_tournament_match_sets_positive CHECK (set_number >= 1 AND home_games >= 0 AND away_games >= 0)
            );

            CREATE INDEX idx_tournament_match_sets_match_id ON tournament_match_sets (match_id);
        ");
    }

    public override void Down()
    {
        Delete.Table("tournament_match_sets");
    }
}
