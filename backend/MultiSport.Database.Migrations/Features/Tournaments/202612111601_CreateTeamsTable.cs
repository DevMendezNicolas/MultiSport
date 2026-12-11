using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612111601)]
public class CreateTeamsTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE teams (
                id UUID DEFAULT gen_random_uuid(),
                complex_id UUID NOT NULL,
                sport_id UUID NOT NULL,
                name VARCHAR(120) NOT NULL,
                default_captain_name VARCHAR(150) NOT NULL,
                default_captain_phone VARCHAR(50) NOT NULL,
                default_captain_email VARCHAR(255) NULL,
                notes TEXT NULL,
                is_active BOOLEAN NOT NULL DEFAULT TRUE,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_teams PRIMARY KEY (id),
                CONSTRAINT fk_teams_complexes FOREIGN KEY (complex_id)
                    REFERENCES complexes (id) ON DELETE CASCADE,
                CONSTRAINT fk_teams_sports FOREIGN KEY (sport_id)
                    REFERENCES sports (id) ON DELETE RESTRICT
            );

            CREATE UNIQUE INDEX uq_teams_complex_sport_name
                ON teams (complex_id, sport_id, LOWER(name))
                WHERE (deleted_at IS NULL AND is_active = TRUE);

            CREATE INDEX idx_teams_complex_sport
                ON teams (complex_id, sport_id)
                WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("teams");
    }
}
