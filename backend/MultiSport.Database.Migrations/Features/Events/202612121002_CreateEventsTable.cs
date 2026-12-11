using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Events;

[Migration(202612121002)]
public class CreateEventsTable : Migration
{
    public override void Up()
    {
        Create.Table("events")
            .WithColumn("id").AsCustom("UUID").PrimaryKey("pk_events").WithDefault(SystemMethods.NewGuid)
            .WithColumn("complex_id").AsCustom("UUID").NotNullable()
                .ForeignKey("fk_events_complexes", "complexes", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("customer_id").AsCustom("UUID").NotNullable()
                .ForeignKey("fk_events_customers", "customers", "id").OnDelete(System.Data.Rule.None)
            .WithColumn("title").AsString(180).NotNullable()
            .WithColumn("event_type").AsString(40).NotNullable().WithDefaultValue("other")
            .WithColumn("status").AsString(30).NotNullable().WithDefaultValue("confirmed")
            .WithColumn("start_time_utc").AsCustom("TIMESTAMPTZ").NotNullable()
            .WithColumn("end_time_utc").AsCustom("TIMESTAMPTZ").NotNullable()
            .WithColumn("estimated_attendees").AsInt32().Nullable()
            .WithColumn("allow_outside_operating_hours").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("base_cost").AsDecimal(12, 2).NotNullable().WithDefaultValue(0.00)
            .WithColumn("surcharge_percentage").AsDecimal(5, 2).NotNullable().WithDefaultValue(0.00)
            .WithColumn("surcharge_amount").AsDecimal(12, 2).NotNullable().WithDefaultValue(0.00)
            .WithColumn("discount_type").AsString(20).Nullable()
            .WithColumn("discount_value").AsDecimal(12, 2).NotNullable().WithDefaultValue(0.00)
            .WithColumn("discount_amount").AsDecimal(12, 2).NotNullable().WithDefaultValue(0.00)
            .WithColumn("final_price").AsDecimal(12, 2).NotNullable().WithDefaultValue(0.00)
            .WithColumn("paid_amount").AsDecimal(12, 2).NotNullable().WithDefaultValue(0.00)
            .WithColumn("notes").AsCustom("TEXT").Nullable()
            .WithColumn("cancellation_reason").AsCustom("TEXT").Nullable()
            .WithColumn("created_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("created_by").AsCustom("UUID").Nullable()
            .WithColumn("updated_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("updated_by").AsCustom("UUID").Nullable()
            .WithColumn("deleted_at").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("deleted_by").AsCustom("UUID").Nullable();

        Execute.Sql(@"
            ALTER TABLE events ADD CONSTRAINT ck_events_valid_timerange
                CHECK (end_time_utc > start_time_utc AND end_time_utc <= start_time_utc + INTERVAL '24 hours');

            ALTER TABLE events ADD CONSTRAINT ck_events_status
                CHECK (status IN ('confirmed', 'completed', 'cancelled'));

            ALTER TABLE events ADD CONSTRAINT ck_events_type
                CHECK (event_type IN ('birthday', 'corporate', 'private_sports', 'full_day_rental', 'other'));

            ALTER TABLE events ADD CONSTRAINT ck_events_discount_type
                CHECK (discount_type IS NULL OR discount_type IN ('percentage', 'fixed'));

            ALTER TABLE events ADD CONSTRAINT ck_events_non_negative_prices
                CHECK (
                    base_cost >= 0
                    AND surcharge_percentage >= 0
                    AND surcharge_amount >= 0
                    AND discount_value >= 0
                    AND discount_amount >= 0
                    AND final_price >= 0
                    AND paid_amount >= 0
                );

            ALTER TABLE events ADD CONSTRAINT ck_events_estimated_attendees
                CHECK (estimated_attendees IS NULL OR estimated_attendees > 0);

            CREATE INDEX idx_events_complex_timerange
                ON events (complex_id, start_time_utc)
                WHERE (deleted_at IS NULL);

            CREATE INDEX idx_events_customer_id
                ON events (customer_id)
                WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("events");
    }
}
