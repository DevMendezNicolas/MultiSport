using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Events;

[Migration(202612121004)]
public class CreateEventPaymentsTable : Migration
{
    public override void Up()
    {
        Create.Table("event_payments")
            .WithColumn("id").AsCustom("UUID").PrimaryKey("pk_event_payments").WithDefault(SystemMethods.NewGuid)
            .WithColumn("event_id").AsCustom("UUID").NotNullable()
                .ForeignKey("fk_event_payments_events", "events", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("amount").AsDecimal(12, 2).NotNullable()
            .WithColumn("payment_method").AsString(30).NotNullable()
            .WithColumn("payment_type").AsString(30).NotNullable()
            .WithColumn("status").AsString(30).NotNullable().WithDefaultValue("approved")
            .WithColumn("receipt_url").AsCustom("TEXT").Nullable()
            .WithColumn("notes").AsString(255).Nullable()
            .WithColumn("created_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("created_by").AsCustom("UUID").Nullable();

        Execute.Sql(@"
            ALTER TABLE event_payments ADD CONSTRAINT ck_event_payments_type
                CHECK (payment_type IN ('deposit', 'partial', 'full', 'refund'));

            ALTER TABLE event_payments ADD CONSTRAINT ck_event_payments_valid_amount
                CHECK (
                    (payment_type = 'refund' AND amount < 0)
                    OR (payment_type <> 'refund' AND amount > 0)
                );
        ");

        Create.Index("idx_event_payments_event_id").OnTable("event_payments").OnColumn("event_id");
    }

    public override void Down()
    {
        Delete.Table("event_payments");
    }
}
