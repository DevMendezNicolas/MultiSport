using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Events;

[Migration(202612122001)]
public class AlterEventsTableAddPricingModeAndReferenceCost : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            ALTER TABLE events
                ADD COLUMN pricing_mode VARCHAR(30) NOT NULL DEFAULT 'automatic_calculated',
                ADD COLUMN reference_base_cost DECIMAL(12, 2) NULL;

            ALTER TABLE events
                ADD CONSTRAINT ck_events_pricing_mode
                CHECK (pricing_mode IN ('automatic_calculated', 'manual_custom'));

            ALTER TABLE events
                ADD CONSTRAINT ck_events_reference_base_cost_non_negative
                CHECK (reference_base_cost IS NULL OR reference_base_cost >= 0);
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            ALTER TABLE events DROP CONSTRAINT IF EXISTS ck_events_reference_base_cost_non_negative;
            ALTER TABLE events DROP CONSTRAINT IF EXISTS ck_events_pricing_mode;
            ALTER TABLE events
                DROP COLUMN IF EXISTS reference_base_cost,
                DROP COLUMN IF EXISTS pricing_mode;
        ");
    }
}
