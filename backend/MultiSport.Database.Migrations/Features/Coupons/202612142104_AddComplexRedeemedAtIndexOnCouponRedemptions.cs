using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Coupons;

[Migration(202612142104)]
public class AddComplexRedeemedAtIndexOnCouponRedemptions : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE INDEX IF NOT EXISTS idx_coupon_redemptions_complex_redeemed_at
                ON coupon_redemptions (complex_id, redeemed_at DESC)
                WHERE deleted_at IS NULL;
        ");
    }

    public override void Down()
    {
        Execute.Sql("DROP INDEX IF EXISTS idx_coupon_redemptions_complex_redeemed_at;");
    }
}
