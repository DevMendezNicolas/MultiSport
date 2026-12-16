using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091504)]
public class CreateTournamentTeamsTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE tournament_teams (
                id UUID DEFAULT gen_random_uuid(),
                tournament_id UUID NOT NULL,
                group_id UUID NULL,
                name VARCHAR(120) NOT NULL,
                captain_name VARCHAR(150) NOT NULL,
                captain_phone VARCHAR(50) NOT NULL,
                captain_email VARCHAR(255) NULL,
                seed_number INT NULL,
                registration_fee_override NUMERIC(10, 2) NULL,
                status VARCHAR(20) NOT NULL DEFAULT 'active',
                replaced_by_team_id UUID NULL,
                notes TEXT NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_tournament_teams PRIMARY KEY (id),
                CONSTRAINT fk_tournament_teams_tournaments FOREIGN KEY (tournament_id)
                    REFERENCES tournaments (id) ON DELETE CASCADE,
                CONSTRAINT fk_tournament_teams_groups FOREIGN KEY (group_id)
                    REFERENCES tournament_groups (id) ON DELETE SET NULL,
                CONSTRAINT fk_tournament_teams_replaced_by FOREIGN KEY (replaced_by_team_id)
                    REFERENCES tournament_teams (id) ON DELETE SET NULL,
                CONSTRAINT ck_tournament_teams_status CHECK (status IN ('active', 'withdrawn', 'replaced')),
                CONSTRAINT ck_tournament_teams_fee_override CHECK (registration_fee_override IS NULL OR registration_fee_override >= 0)
            );

            CREATE UNIQUE INDEX udx_tournament_teams_name_active
                ON tournament_teams (tournament_id, LOWER(name))
                WHERE (deleted_at IS NULL AND status <> 'replaced');

            CREATE INDEX idx_tournament_teams_tournament_id
                ON tournament_teams (tournament_id)
                WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("tournament_teams");
    }
}
