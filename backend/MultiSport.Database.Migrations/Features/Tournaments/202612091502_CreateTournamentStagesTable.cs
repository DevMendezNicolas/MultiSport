using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091502)]
public class CreateTournamentStagesTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE tournament_stages (
                id UUID DEFAULT gen_random_uuid(),
                tournament_id UUID NOT NULL,
                stage_type VARCHAR(20) NOT NULL,
                name VARCHAR(100) NOT NULL,
                stage_order INT NOT NULL,
                status VARCHAR(20) NOT NULL DEFAULT 'pending',
                is_home_and_away BOOLEAN NOT NULL DEFAULT FALSE,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_tournament_stages PRIMARY KEY (id),
                CONSTRAINT fk_tournament_stages_tournaments FOREIGN KEY (tournament_id)
                    REFERENCES tournaments (id) ON DELETE CASCADE,
                CONSTRAINT ck_tournament_stages_type CHECK (stage_type IN ('league', 'groups', 'knockout')),
                CONSTRAINT ck_tournament_stages_status CHECK (status IN ('pending', 'in_progress', 'completed')),
                CONSTRAINT uq_tournament_stages_order UNIQUE (tournament_id, stage_order)
            );

            CREATE INDEX idx_tournament_stages_tournament_id ON tournament_stages (tournament_id) WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("tournament_stages");
    }
}
