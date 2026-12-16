using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Sports;

[Migration(202612121301)]
public class AlterSportsTableAddComplexOwnership : Migration
{
    public override void Up()
    {
        Alter.Table("sports")
            .AddColumn("complex_id").AsCustom("UUID").Nullable()
            .ForeignKey("fk_sports_complexes", "complexes", "id");

        Execute.Sql(@"
            ALTER TABLE sports DROP CONSTRAINT IF EXISTS uq_sports_name;
            DROP INDEX IF EXISTS uq_sports_name;

            CREATE UNIQUE INDEX IF NOT EXISTS uq_sports_global_name
                ON sports (LOWER(BTRIM(name)))
                WHERE complex_id IS NULL AND deleted_at IS NULL;

            CREATE UNIQUE INDEX IF NOT EXISTS uq_sports_complex_name
                ON sports (complex_id, LOWER(BTRIM(name)))
                WHERE complex_id IS NOT NULL AND deleted_at IS NULL;

            CREATE INDEX IF NOT EXISTS idx_sports_complex_id
                ON sports (complex_id);
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DROP INDEX IF EXISTS idx_sports_complex_id;
            DROP INDEX IF EXISTS uq_sports_complex_name;
            DROP INDEX IF EXISTS uq_sports_global_name;
        ");

        Delete.ForeignKey("fk_sports_complexes").OnTable("sports");
        Delete.Column("complex_id").FromTable("sports");

        Execute.Sql(@"
            ALTER TABLE sports ADD CONSTRAINT uq_sports_name UNIQUE (name);
        ");
    }
}
