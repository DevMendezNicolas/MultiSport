using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Sports;

[Migration(202612141102)]
public class SeedAdditionalBaseSportsAndBackfill : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            -- 1. Insertar de forma idempotente los 3 nuevos deportes base canónicos (Futsal, Natacion, Hockey)
            INSERT INTO sports (id, complex_id, name, icon_url, max_players, is_active, created_at, updated_at, deleted_at)
            VALUES
                ('a1b2c3d4-1111-4000-8000-000000000001', NULL, 'Futsal', 'pelota-futbol', 10, true, '2026-12-14 17:00:00+00', '2026-12-14 17:00:00+00', NULL),
                ('a1b2c3d4-1111-4000-8000-000000000002', NULL, 'Natacion', 'natacion', 1, true, '2026-12-14 17:00:00+00', '2026-12-14 17:00:00+00', NULL),
                ('a1b2c3d4-1111-4000-8000-000000000003', NULL, 'Hockey', 'pelota-hockey', 22, true, '2026-12-14 17:00:00+00', '2026-12-14 17:00:00+00', NULL)
            ON CONFLICT (id) DO UPDATE SET
                name = EXCLUDED.name,
                icon_url = EXCLUDED.icon_url,
                max_players = EXCLUDED.max_players,
                is_active = EXCLUDED.is_active,
                updated_at = EXCLUDED.updated_at,
                deleted_at = EXCLUDED.deleted_at;

            -- 2. Habilitarlos por defecto para todos los complejos vigentes (omitiendo solo si el complejo ya tenía un deporte propio homónimo)
            INSERT INTO complex_sports (id, complex_id, sport_id, is_enabled, created_at, updated_at)
            SELECT
                gen_random_uuid(),
                c.id,
                s.id,
                TRUE,
                NOW(),
                NOW()
            FROM complexes c
            CROSS JOIN sports s
            WHERE c.deleted_at IS NULL
              AND s.id IN (
                  'a1b2c3d4-1111-4000-8000-000000000001',
                  'a1b2c3d4-1111-4000-8000-000000000002',
                  'a1b2c3d4-1111-4000-8000-000000000003'
              )
              AND NOT EXISTS (
                  SELECT 1
                  FROM complex_sports cs
                  WHERE cs.complex_id = c.id
                    AND cs.sport_id = s.id
                    AND cs.deleted_at IS NULL
              )
              AND NOT EXISTS (
                  SELECT 1
                  FROM sports custom_s
                  WHERE custom_s.complex_id = c.id
                    AND custom_s.deleted_at IS NULL
                    AND LOWER(BTRIM(public.immutable_unaccent(custom_s.name))) = LOWER(BTRIM(public.immutable_unaccent(s.name)))
              );
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DELETE FROM complex_sports
            WHERE sport_id IN (
                'a1b2c3d4-1111-4000-8000-000000000001',
                'a1b2c3d4-1111-4000-8000-000000000002',
                'a1b2c3d4-1111-4000-8000-000000000003'
            );

            DELETE FROM sports
            WHERE id IN (
                'a1b2c3d4-1111-4000-8000-000000000001',
                'a1b2c3d4-1111-4000-8000-000000000002',
                'a1b2c3d4-1111-4000-8000-000000000003'
            );
        ");
    }
}
