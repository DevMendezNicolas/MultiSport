using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Coupons;

[Migration(202612141002)]
public class CreateCouponSportsTable : Migration
{
    public override void Up()
    {
        Create.Table("coupon_sports")
            .WithColumn("id").AsCustom("UUID").PrimaryKey("pk_coupon_sports").WithDefault(SystemMethods.NewGuid)
            .WithColumn("coupon_id").AsCustom("UUID").NotNullable().ForeignKey("fk_coupon_sports_coupons", "coupons", "id")
            .WithColumn("sport_id").AsCustom("UUID").NotNullable().ForeignKey("fk_coupon_sports_sports", "sports", "id")
            .WithColumn("created_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("created_by").AsCustom("UUID").Nullable()
            .WithColumn("updated_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("updated_by").AsCustom("UUID").Nullable()
            .WithColumn("deleted_at").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("deleted_by").AsCustom("UUID").Nullable();

        Execute.Sql(@"
            CREATE UNIQUE INDEX IF NOT EXISTS uq_coupon_sports_coupon_sport
                ON coupon_sports (coupon_id, sport_id)
                WHERE deleted_at IS NULL;

            CREATE INDEX IF NOT EXISTS idx_coupon_sports_sport_id
                ON coupon_sports (sport_id)
                WHERE deleted_at IS NULL;
        ");
    }

    public override void Down()
    {
        Delete.Table("coupon_sports");
    }
}
