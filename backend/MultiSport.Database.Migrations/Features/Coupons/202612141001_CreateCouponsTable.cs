using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Coupons;

[Migration(202612141001)]
public class CreateCouponsTable : Migration
{
    public override void Up()
    {
        Create.Table("coupons")
            .WithColumn("id").AsCustom("UUID").PrimaryKey("pk_coupons").WithDefault(SystemMethods.NewGuid)
            .WithColumn("complex_id").AsCustom("UUID").NotNullable().ForeignKey("fk_coupons_complexes", "complexes", "id")
            .WithColumn("code").AsString(40).NotNullable()
            .WithColumn("name").AsString(120).NotNullable()
            .WithColumn("description").AsString(500).Nullable()
            .WithColumn("discount_type").AsString(20).NotNullable()
            .WithColumn("discount_value").AsDecimal(12, 2).NotNullable()
            .WithColumn("valid_from").AsCustom("TIMESTAMPTZ").NotNullable()
            .WithColumn("valid_until").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("has_time_window").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("is_sport_restricted").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("is_customer_restricted").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("max_uses_total").AsInt32().Nullable()
            .WithColumn("max_uses_per_customer").AsInt32().Nullable()
            .WithColumn("exhausted_at").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("cancelled_at").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("cancelled_by").AsCustom("UUID").Nullable()
            .WithColumn("cancellation_reason").AsString(300).Nullable()
            .WithColumn("created_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("created_by").AsCustom("UUID").Nullable()
            .WithColumn("updated_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("updated_by").AsCustom("UUID").Nullable()
            .WithColumn("deleted_at").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("deleted_by").AsCustom("UUID").Nullable();

        Execute.Sql(@"
            ALTER TABLE coupons
                ADD CONSTRAINT ck_coupons_discount_type
                CHECK (discount_type IN ('percentage', 'fixed_amount'));

            ALTER TABLE coupons
                ADD CONSTRAINT ck_coupons_discount_value
                CHECK (
                    discount_value > 0
                    AND (discount_type <> 'percentage' OR discount_value <= 100)
                );

            ALTER TABLE coupons
                ADD CONSTRAINT ck_coupons_valid_range
                CHECK (valid_until IS NULL OR valid_until >= valid_from);

            ALTER TABLE coupons
                ADD CONSTRAINT ck_coupons_max_uses
                CHECK (
                    (max_uses_total IS NULL OR max_uses_total >= 1)
                    AND (max_uses_per_customer IS NULL OR max_uses_per_customer >= 1)
                );

            CREATE UNIQUE INDEX IF NOT EXISTS uq_coupons_complex_code
                ON coupons (complex_id, UPPER(code))
                WHERE deleted_at IS NULL;

            CREATE INDEX IF NOT EXISTS idx_coupons_complex_listing
                ON coupons (complex_id, cancelled_at, exhausted_at, valid_until, valid_from)
                WHERE deleted_at IS NULL;
        ");
    }

    public override void Down()
    {
        Delete.Table("coupons");
    }
}
