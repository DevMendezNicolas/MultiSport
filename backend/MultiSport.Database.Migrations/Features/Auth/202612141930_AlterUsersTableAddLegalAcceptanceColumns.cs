using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Auth;

[Migration(202612141930)]
public class AlterUsersTableAddLegalAcceptanceColumns : Migration
{
    public override void Up()
    {
        Alter.Table("users")
            .AddColumn("terms_accepted_at_utc").AsCustom("TIMESTAMPTZ").Nullable()
            .AddColumn("privacy_accepted_at_utc").AsCustom("TIMESTAMPTZ").Nullable()
            .AddColumn("terms_version").AsString(32).Nullable();
    }

    public override void Down()
    {
        Delete.Column("terms_version").FromTable("users");
        Delete.Column("privacy_accepted_at_utc").FromTable("users");
        Delete.Column("terms_accepted_at_utc").FromTable("users");
    }
}
