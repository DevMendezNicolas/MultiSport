using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Bookings;

[Migration(202612121401)]
public class AlterRecurringBookingRulesForFiniteSeries : Migration
{
    public override void Up()
    {
        Alter.Table("recurring_booking_rules")
            .AddColumn("generation_mode").AsString(30).NotNullable().WithDefaultValue("finite_materialized")
            .AddColumn("planned_occurrences").AsInt32().NotNullable().WithDefaultValue(4);

        Execute.Sql(@"
            -- Marcar reglas heredadas previas a esta migración como legacy_infinite para preservar compatibilidad
            UPDATE recurring_booking_rules
            SET generation_mode = 'legacy_infinite'
            WHERE generation_mode = 'finite_materialized';

            ALTER TABLE recurring_booking_rules
                ADD CONSTRAINT ck_recurring_rules_generation_mode
                CHECK (generation_mode IN ('finite_materialized', 'legacy_infinite'));

            ALTER TABLE recurring_booking_rules
                ADD CONSTRAINT ck_recurring_rules_planned_occurrences
                CHECK (planned_occurrences >= 1);
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            ALTER TABLE recurring_booking_rules
                DROP CONSTRAINT IF EXISTS ck_recurring_rules_planned_occurrences;
            ALTER TABLE recurring_booking_rules
                DROP CONSTRAINT IF EXISTS ck_recurring_rules_generation_mode;
        ");

        Delete.Column("planned_occurrences").FromTable("recurring_booking_rules");
        Delete.Column("generation_mode").FromTable("recurring_booking_rules");
    }
}
