using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Events;

[Migration(202612121003)]
public class CreateEventCourtsTable : Migration
{
    public override void Up()
    {
        Create.Table("event_courts")
            .WithColumn("id").AsCustom("UUID").PrimaryKey("pk_event_courts").WithDefault(SystemMethods.NewGuid)
            .WithColumn("event_id").AsCustom("UUID").NotNullable()
                .ForeignKey("fk_event_courts_events", "events", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("court_id").AsCustom("UUID").NotNullable()
                .ForeignKey("fk_event_courts_courts", "courts", "id").OnDelete(System.Data.Rule.None)
            .WithColumn("calculated_base_cost").AsDecimal(12, 2).NotNullable().WithDefaultValue(0.00)
            .WithColumn("pricing_breakdown_json").AsCustom("JSONB").NotNullable().WithDefaultValue("[]")
            .WithColumn("created_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime);

        Create.UniqueConstraint("uq_event_courts_event_court")
            .OnTable("event_courts")
            .Columns("event_id", "court_id");

        Execute.Sql(@"
            ALTER TABLE event_courts ADD CONSTRAINT ck_event_courts_base_cost_non_negative
                CHECK (calculated_base_cost >= 0);
        ");

        Create.Index("idx_event_courts_event_id").OnTable("event_courts").OnColumn("event_id");
        Create.Index("idx_event_courts_court_id").OnTable("event_courts").OnColumn("court_id");
    }

    public override void Down()
    {
        Delete.Table("event_courts");
    }
}
