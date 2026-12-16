using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Sports;

[Migration(202612141101)]
public class NormalizeSportsAccentUniquenessAndDeduplicate : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE EXTENSION IF NOT EXISTS unaccent;

            CREATE OR REPLACE FUNCTION public.immutable_unaccent(text)
            RETURNS text
            LANGUAGE sql
            IMMUTABLE PARALLEL SAFE STRICT
            AS $$
                SELECT public.unaccent('public.unaccent', $1);
            $$;

            -- Consolidar deportes base globales duplicados por tildes o espacios (ej. 'Fútbol 5' -> 'Futbol 5')
            DO $$
            DECLARE
                dup RECORD;
            BEGIN
                FOR dup IN
                    WITH ranked AS (
                        SELECT
                            id,
                            FIRST_VALUE(id) OVER (
                                PARTITION BY LOWER(BTRIM(public.immutable_unaccent(name)))
                                ORDER BY created_at ASC, id ASC
                            ) AS canonical_id,
                            ROW_NUMBER() OVER (
                                PARTITION BY LOWER(BTRIM(public.immutable_unaccent(name)))
                                ORDER BY created_at ASC, id ASC
                            ) AS rn
                        FROM sports
                        WHERE complex_id IS NULL
                          AND deleted_at IS NULL
                    )
                    SELECT id AS dup_id, canonical_id
                    FROM ranked
                    WHERE rn > 1
                LOOP
                    -- 1. Reasignar tablas operativas directas
                    UPDATE bookings
                    SET sport_id = dup.canonical_id
                    WHERE sport_id = dup.dup_id;

                    UPDATE recurring_booking_rules
                    SET sport_id = dup.canonical_id
                    WHERE sport_id = dup.dup_id;

                    UPDATE tournaments
                    SET sport_id = dup.canonical_id
                    WHERE sport_id = dup.dup_id;

                    UPDATE teams
                    SET sport_id = dup.canonical_id
                    WHERE sport_id = dup.dup_id;

                    -- 2. Reasignar o depurar courts_sports evitando colisión (court_id, sport_id)
                    DELETE FROM court_pricing_rules
                    WHERE court_sport_id IN (
                        SELECT cs_dup.id
                        FROM courts_sports cs_dup
                        JOIN courts_sports cs_can
                          ON cs_can.court_id = cs_dup.court_id
                         AND cs_can.sport_id = dup.canonical_id
                        WHERE cs_dup.sport_id = dup.dup_id
                    );

                    DELETE FROM courts_sports cs_dup
                    WHERE cs_dup.sport_id = dup.dup_id
                      AND EXISTS (
                          SELECT 1
                          FROM courts_sports cs_can
                          WHERE cs_can.court_id = cs_dup.court_id
                            AND cs_can.sport_id = dup.canonical_id
                      );

                    UPDATE courts_sports
                    SET sport_id = dup.canonical_id
                    WHERE sport_id = dup.dup_id;

                    -- 3. Reasignar o depurar complex_sports evitando colisión (complex_id, sport_id)
                    DELETE FROM complex_sports cs_dup
                    WHERE cs_dup.sport_id = dup.dup_id
                      AND EXISTS (
                          SELECT 1
                          FROM complex_sports cs_can
                          WHERE cs_can.complex_id = cs_dup.complex_id
                            AND cs_can.sport_id = dup.canonical_id
                            AND cs_can.deleted_at IS NULL
                      );

                    UPDATE complex_sports
                    SET sport_id = dup.canonical_id
                    WHERE sport_id = dup.dup_id;

                    -- 4. Reasignar o depurar coupon_sports evitando colisión (coupon_id, sport_id)
                    DELETE FROM coupon_sports cp_dup
                    WHERE cp_dup.sport_id = dup.dup_id
                      AND EXISTS (
                          SELECT 1
                          FROM coupon_sports cp_can
                          WHERE cp_can.coupon_id = cp_dup.coupon_id
                            AND cp_can.sport_id = dup.canonical_id
                            AND cp_can.deleted_at IS NULL
                      );

                    UPDATE coupon_sports
                    SET sport_id = dup.canonical_id
                    WHERE sport_id = dup.dup_id;

                    -- 5. Eliminar la fila global duplicada
                    DELETE FROM sports
                    WHERE id = dup.dup_id;
                END LOOP;
            END $$;

            -- Reconstruir índices únicos insensibles a mayúsculas y tildes
            DROP INDEX IF EXISTS uq_sports_global_name;
            DROP INDEX IF EXISTS uq_sports_complex_name;

            CREATE UNIQUE INDEX IF NOT EXISTS uq_sports_global_name
                ON sports (LOWER(BTRIM(public.immutable_unaccent(name))))
                WHERE complex_id IS NULL AND deleted_at IS NULL;

            CREATE UNIQUE INDEX IF NOT EXISTS uq_sports_complex_name
                ON sports (complex_id, LOWER(BTRIM(public.immutable_unaccent(name))))
                WHERE complex_id IS NOT NULL AND deleted_at IS NULL;
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DROP INDEX IF EXISTS uq_sports_global_name;
            DROP INDEX IF EXISTS uq_sports_complex_name;

            CREATE UNIQUE INDEX IF NOT EXISTS uq_sports_global_name
                ON sports (LOWER(BTRIM(name)))
                WHERE complex_id IS NULL AND deleted_at IS NULL;

            CREATE UNIQUE INDEX IF NOT EXISTS uq_sports_complex_name
                ON sports (complex_id, LOWER(BTRIM(name)))
                WHERE complex_id IS NOT NULL AND deleted_at IS NULL;

            DROP FUNCTION IF EXISTS public.immutable_unaccent(text);
        ");
    }
}
