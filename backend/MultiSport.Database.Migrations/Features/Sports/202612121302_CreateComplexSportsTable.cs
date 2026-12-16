using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Sports;

[Migration(202612121302)]
public class CreateComplexSportsTable : Migration
{
    public override void Up()
    {
        Create.Table("complex_sports")
            .WithColumn("id").AsCustom("UUID").PrimaryKey("pk_complex_sports").WithDefault(SystemMethods.NewGuid)
            .WithColumn("complex_id").AsCustom("UUID").NotNullable().ForeignKey("fk_complex_sports_complexes", "complexes", "id")
            .WithColumn("sport_id").AsCustom("UUID").NotNullable().ForeignKey("fk_complex_sports_sports", "sports", "id")
            .WithColumn("is_enabled").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("created_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("created_by").AsCustom("UUID").Nullable()
            .WithColumn("updated_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("updated_by").AsCustom("UUID").Nullable()
            .WithColumn("deleted_at").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("deleted_by").AsCustom("UUID").Nullable();

        Execute.Sql(@"
            CREATE UNIQUE INDEX IF NOT EXISTS uq_complex_sports_complex_sport
                ON complex_sports (complex_id, sport_id)
                WHERE deleted_at IS NULL;

            CREATE INDEX IF NOT EXISTS idx_complex_sports_complex_enabled
                ON complex_sports (complex_id, is_enabled)
                WHERE deleted_at IS NULL;

            -- Backfill idempotente: habilitar los deportes base activos para todos los complejos vigentes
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
              AND s.complex_id IS NULL
              AND s.is_active = TRUE
              AND s.deleted_at IS NULL
              AND NOT EXISTS (
                  SELECT 1
                  FROM complex_sports cs
                  WHERE cs.complex_id = c.id
                    AND cs.sport_id = s.id
                    AND cs.deleted_at IS NULL
              );
        ");
    }

    public override void Down()
    {
        Delete.Table("complex_sports");
    }
}
