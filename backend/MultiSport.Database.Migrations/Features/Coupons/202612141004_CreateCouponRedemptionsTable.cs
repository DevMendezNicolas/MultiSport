using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Coupons;

[Migration(202612141004)]
public class CreateCouponRedemptionsTable : Migration
{
    public override void Up()
    {
        Create.Table("coupon_redemptions")
            .WithColumn("id").AsCustom("UUID").PrimaryKey("pk_coupon_redemptions").WithDefault(SystemMethods.NewGuid)
            .WithColumn("complex_id").AsCustom("UUID").NotNullable().ForeignKey("fk_coupon_redemptions_complexes", "complexes", "id")
            .WithColumn("coupon_id").AsCustom("UUID").NotNullable().ForeignKey("fk_coupon_redemptions_coupons", "coupons", "id")
            .WithColumn("booking_id").AsCustom("UUID").NotNullable().ForeignKey("fk_coupon_redemptions_bookings", "bookings", "id")
            .WithColumn("customer_id").AsCustom("UUID").NotNullable().ForeignKey("fk_coupon_redemptions_customers", "customers", "id")
            .WithColumn("base_price_before_coupon").AsDecimal(12, 2).NotNullable()
            .WithColumn("discount_applied").AsDecimal(12, 2).NotNullable()
            .WithColumn("final_price").AsDecimal(12, 2).NotNullable()
            .WithColumn("status").AsString(20).NotNullable().WithDefaultValue("applied")
            .WithColumn("redeemed_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("redeemed_by").AsCustom("UUID").Nullable()
            .WithColumn("released_at").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("released_by").AsCustom("UUID").Nullable()
            .WithColumn("release_reason").AsString(300).Nullable()
            .WithColumn("created_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("created_by").AsCustom("UUID").Nullable()
            .WithColumn("updated_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("updated_by").AsCustom("UUID").Nullable()
            .WithColumn("deleted_at").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("deleted_by").AsCustom("UUID").Nullable();

        Execute.Sql(@"
            ALTER TABLE coupon_redemptions
                ADD CONSTRAINT ck_coupon_redemptions_status
                CHECK (status IN ('applied', 'released'));

            ALTER TABLE coupon_redemptions
                ADD CONSTRAINT ck_coupon_redemptions_amounts
                CHECK (
                    base_price_before_coupon >= 0
                    AND discount_applied >= 0
                    AND final_price >= 0
                );

            CREATE UNIQUE INDEX IF NOT EXISTS uq_coupon_redemptions_active_booking
                ON coupon_redemptions (booking_id)
                WHERE status = 'applied' AND deleted_at IS NULL;

            CREATE INDEX IF NOT EXISTS idx_coupon_redemptions_coupon_customer_active
                ON coupon_redemptions (coupon_id, customer_id)
                WHERE status = 'applied' AND deleted_at IS NULL;

            CREATE INDEX IF NOT EXISTS idx_coupon_redemptions_coupon_history
                ON coupon_redemptions (coupon_id, redeemed_at DESC)
                WHERE deleted_at IS NULL;
        ");
    }

    public override void Down()
    {
        Delete.Table("coupon_redemptions");
    }
}
