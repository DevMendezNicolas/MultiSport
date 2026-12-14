using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Courts;

[Migration(202612141201)]
public class AlterCourtsTableAddImageKey : Migration
{
    public override void Up()
    {
        Alter.Table("courts")
            .AddColumn("image_key").AsString(60).NotNullable().WithDefaultValue("sticker-multidisciplina");

        Execute.Sql(@"
            CREATE INDEX IF NOT EXISTS idx_courts_image_key
                ON courts (image_key)
                WHERE deleted_at IS NULL;
        ");
    }

    public override void Down()
    {
        Execute.Sql("DROP INDEX IF EXISTS idx_courts_image_key;");
        Delete.Column("image_key").FromTable("courts");
    }
}
