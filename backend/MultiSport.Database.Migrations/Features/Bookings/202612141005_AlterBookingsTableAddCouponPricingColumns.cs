using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Bookings;

[Migration(202612141005)]
public class AlterBookingsTableAddCouponPricingColumns : Migration
{
    public override void Up()
    {
        Alter.Table("bookings")
            .AddColumn("original_price").AsDecimal(12, 2).Nullable()
            .AddColumn("quick_discount_percent").AsInt32().Nullable()
            .AddColumn("coupon_id").AsCustom("UUID").Nullable().ForeignKey("fk_bookings_coupons", "coupons", "id")
            .AddColumn("coupon_code_snapshot").AsString(40).Nullable()
            .AddColumn("coupon_discount_amount").AsDecimal(12, 2).NotNullable().WithDefaultValue(0);

        Execute.Sql(@"
            ALTER TABLE bookings
                ADD CONSTRAINT ck_bookings_coupon_discount_non_negative
                CHECK (coupon_discount_amount >= 0);

            CREATE INDEX IF NOT EXISTS idx_bookings_coupon_id
                ON bookings (coupon_id)
                WHERE coupon_id IS NOT NULL AND deleted_at IS NULL;
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DROP INDEX IF EXISTS idx_bookings_coupon_id;
            ALTER TABLE bookings DROP CONSTRAINT IF EXISTS ck_bookings_coupon_discount_non_negative;
            ALTER TABLE bookings DROP CONSTRAINT IF EXISTS fk_bookings_coupons;
        ");

        Delete.Column("coupon_discount_amount").FromTable("bookings");
        Delete.Column("coupon_code_snapshot").FromTable("bookings");
        Delete.Column("coupon_id").FromTable("bookings");
        Delete.Column("quick_discount_percent").FromTable("bookings");
        Delete.Column("original_price").FromTable("bookings");
    }
}
