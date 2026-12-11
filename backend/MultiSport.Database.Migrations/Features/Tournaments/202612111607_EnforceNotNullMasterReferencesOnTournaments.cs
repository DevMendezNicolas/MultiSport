using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612111607)]
public class EnforceNotNullMasterReferencesOnTournaments : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            DO $$
            DECLARE
                v_null_teams INT;
                v_null_players INT;
            BEGIN
                SELECT COUNT(*) INTO v_null_teams FROM tournament_teams WHERE master_team_id IS NULL;
                SELECT COUNT(*) INTO v_null_players FROM tournament_players WHERE player_id IS NULL;

                IF v_null_teams > 0 OR v_null_players > 0 THEN
                    RAISE EXCEPTION 'No se puede aplicar NOT NULL: quedan % tournament_teams y % tournament_players sin referencia maestra.', v_null_teams, v_null_players;
                END IF;
            END $$;

            ALTER TABLE tournament_teams
                ALTER COLUMN master_team_id SET NOT NULL;

            ALTER TABLE tournament_players
                ALTER COLUMN player_id SET NOT NULL;
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            ALTER TABLE tournament_players
                ALTER COLUMN player_id DROP NOT NULL;

            ALTER TABLE tournament_teams
                ALTER COLUMN master_team_id DROP NOT NULL;
        ");
    }
}
