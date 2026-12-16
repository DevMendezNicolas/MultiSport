using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091503)]
public class CreateTournamentGroupsTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE tournament_groups (
                id UUID DEFAULT gen_random_uuid(),
                tournament_id UUID NOT NULL,
                stage_id UUID NOT NULL,
                name VARCHAR(50) NOT NULL,
                group_order INT NOT NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_tournament_groups PRIMARY KEY (id),
                CONSTRAINT fk_tournament_groups_tournaments FOREIGN KEY (tournament_id)
                    REFERENCES tournaments (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_groups_stages FOREIGN KEY (stage_id)
                    REFERENCES tournament_stages (id) ON DELETE CASCADE,
                CONSTRAINT uq_tournament_groups_name UNIQUE (stage_id, name)
            );

            CREATE INDEX idx_tournament_groups_stage_id ON tournament_groups (stage_id) WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("tournament_groups");
    }
}
