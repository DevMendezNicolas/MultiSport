using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612111606)]
public class BackfillTeamsAndPlayersFromTournaments : Migration
{
    public override void Up()
    {
        // Backfill conservador y transaccional:
        // 1. Equipos: solo unifica registros de alta confianza (mismo complejo, deporte, nombre y teléfono de capitán).
        //    Si existen nombres repetidos con distinto capitán/contacto, se mantienen como equipos maestros separados
        //    sin fusionar automáticamente ni alterar los snapshots históricos en tournament_teams.
        // 2. Jugadores: unifica por (complex_id, DNI normalizado) preservando documentos históricos intactos
        //    en tournament_players y creando la identidad maestra en players.
        // 3. Membresías: pobla team_players desde la participación más reciente de cada equipo maestro.
        Execute.Sql(@"
            DO $$
            DECLARE
                rec RECORD;
                v_team_id UUID;
                v_player_id UUID;
                v_norm_dni TEXT;
                v_candidate_name VARCHAR(120);
                v_suffix INT;
            BEGIN
                -- 1. Backfill de teams y tournament_teams.master_team_id
                FOR rec IN
                    SELECT
                        tt.id AS tournament_team_id,
                        t.complex_id,
                        t.sport_id,
                        TRIM(tt.name) AS team_name,
                        TRIM(tt.captain_name) AS captain_name,
                        TRIM(tt.captain_phone) AS captain_phone,
                        NULLIF(TRIM(COALESCE(tt.captain_email, '')), '') AS captain_email,
                        tt.notes,
                        tt.status,
                        tt.created_at,
                        tt.created_by,
                        tt.updated_at,
                        tt.updated_by,
                        tt.deleted_at
                    FROM tournament_teams tt
                    JOIN tournaments t ON t.id = tt.tournament_id
                    WHERE tt.master_team_id IS NULL
                    ORDER BY tt.created_at ASC, tt.id ASC
                LOOP
                    -- Coincidencia de alta confianza: mismo complejo, deporte, nombre y teléfono del capitán.
                    SELECT tm.id INTO v_team_id
                    FROM teams tm
                    WHERE tm.complex_id = rec.complex_id
                      AND tm.sport_id = rec.sport_id
                      AND LOWER(TRIM(tm.name)) = LOWER(rec.team_name)
                      AND LOWER(TRIM(tm.default_captain_phone)) = LOWER(rec.captain_phone)
                      AND tm.deleted_at IS NULL
                    LIMIT 1;

                    IF v_team_id IS NULL THEN
                        v_candidate_name := rec.team_name;
                        v_suffix := 2;

                        -- Evitar colisión del índice único si otro equipo distinto tenía el mismo nombre (no fusionar ambiguos)
                        WHILE EXISTS (
                            SELECT 1 FROM teams tm
                            WHERE tm.complex_id = rec.complex_id
                              AND tm.sport_id = rec.sport_id
                              AND LOWER(tm.name) = LOWER(v_candidate_name)
                              AND tm.deleted_at IS NULL
                              AND tm.is_active = TRUE
                        ) LOOP
                            v_candidate_name := LEFT(rec.team_name, 110) || ' (' || v_suffix::text || ')';
                            v_suffix := v_suffix + 1;
                        END LOOP;

                        v_team_id := gen_random_uuid();
                        INSERT INTO teams (
                            id, complex_id, sport_id, name,
                            default_captain_name, default_captain_phone, default_captain_email,
                            notes, is_active, created_at, created_by, updated_at, updated_by
                        ) VALUES (
                            v_team_id, rec.complex_id, rec.sport_id, v_candidate_name,
                            rec.captain_name, rec.captain_phone, rec.captain_email,
                            rec.notes, (rec.deleted_at IS NULL AND rec.status <> 'replaced'),
                            rec.created_at, rec.created_by, rec.updated_at, rec.updated_by
                        );
                    END IF;

                    UPDATE tournament_teams
                    SET master_team_id = v_team_id
                    WHERE id = rec.tournament_team_id;
                END LOOP;

                -- 2. Backfill de players y tournament_players.player_id
                FOR rec IN
                    SELECT
                        tp.id AS tournament_player_id,
                        t.complex_id,
                        TRIM(tp.full_name) AS full_name,
                        tp.document_number,
                        NULLIF(TRIM(COALESCE(tp.phone, '')), '') AS phone,
                        tp.created_at,
                        tp.created_by,
                        tp.updated_at,
                        tp.updated_by
                    FROM tournament_players tp
                    JOIN tournaments t ON t.id = tp.tournament_id
                    WHERE tp.player_id IS NULL
                    ORDER BY tp.updated_at DESC, tp.created_at DESC, tp.id ASC
                LOOP
                    v_norm_dni := UPPER(REGEXP_REPLACE(TRIM(rec.document_number), '[\.\s-]+', '', 'g'));

                    SELECT p.id INTO v_player_id
                    FROM players p
                    WHERE p.complex_id = rec.complex_id
                      AND UPPER(p.document_number) = v_norm_dni
                      AND p.deleted_at IS NULL
                    LIMIT 1;

                    IF v_player_id IS NULL THEN
                        v_player_id := gen_random_uuid();
                        INSERT INTO players (
                            id, complex_id, full_name, document_number, phone, email,
                            is_active, created_at, created_by, updated_at, updated_by
                        ) VALUES (
                            v_player_id, rec.complex_id, rec.full_name, v_norm_dni, rec.phone, NULL,
                            TRUE, rec.created_at, rec.created_by, rec.updated_at, rec.updated_by
                        );
                    END IF;

                    UPDATE tournament_players
                    SET player_id = v_player_id
                    WHERE id = rec.tournament_player_id;
                END LOOP;

                -- 3. Backfill de team_players (plantel habitual inicial desde la inscripción más reciente de cada equipo)
                INSERT INTO team_players (
                    id, team_id, player_id, default_jersey_number, is_captain, is_active,
                    joined_at, left_at, created_at, created_by, updated_at, updated_by
                )
                SELECT
                    gen_random_uuid(),
                    latest.master_team_id,
                    tp.player_id,
                    tp.jersey_number,
                    tp.is_captain,
                    TRUE,
                    tp.created_at,
                    NULL,
                    tp.created_at,
                    tp.created_by,
                    tp.updated_at,
                    tp.updated_by
                FROM (
                    SELECT DISTINCT ON (tt.master_team_id)
                        tt.id AS tournament_team_id,
                        tt.master_team_id
                    FROM tournament_teams tt
                    WHERE tt.master_team_id IS NOT NULL
                      AND tt.deleted_at IS NULL
                    ORDER BY tt.master_team_id, tt.updated_at DESC, tt.created_at DESC
                ) latest
                JOIN tournament_players tp
                  ON tp.team_id = latest.tournament_team_id
                 AND tp.deleted_at IS NULL
                 AND tp.is_active = TRUE
                 AND tp.player_id IS NOT NULL
                WHERE NOT EXISTS (
                    SELECT 1 FROM team_players existing
                    WHERE existing.team_id = latest.master_team_id
                      AND existing.player_id = tp.player_id
                      AND existing.is_active = TRUE
                      AND existing.deleted_at IS NULL
                );
            END $$;
        ");
    }

    public override void Down()
    {
        // Reversión segura: limpia los vínculos generados sin tocar datos históricos originales.
        Execute.Sql(@"
            UPDATE tournament_players SET player_id = NULL;
            UPDATE tournament_teams SET master_team_id = NULL;
            DELETE FROM team_players;
            DELETE FROM players;
            DELETE FROM teams;
        ");
    }
}
