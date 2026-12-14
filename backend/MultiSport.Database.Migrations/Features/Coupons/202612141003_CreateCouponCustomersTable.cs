using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Coupons;

[Migration(202612141003)]
public class CreateCouponCustomersTable : Migration
{
    public override void Up()
    {
        Create.Table("coupon_customers")
            .WithColumn("id").AsCustom("UUID").PrimaryKey("pk_coupon_customers").WithDefault(SystemMethods.NewGuid)
            .WithColumn("coupon_id").AsCustom("UUID").NotNullable().ForeignKey("fk_coupon_customers_coupons", "coupons", "id")
            .WithColumn("customer_id").AsCustom("UUID").NotNullable().ForeignKey("fk_coupon_customers_customers", "customers", "id")
            .WithColumn("created_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("created_by").AsCustom("UUID").Nullable()
            .WithColumn("updated_at").AsCustom("TIMESTAMPTZ").NotNullable().WithDefault(SystemMethods.CurrentDateTime)
            .WithColumn("updated_by").AsCustom("UUID").Nullable()
            .WithColumn("deleted_at").AsCustom("TIMESTAMPTZ").Nullable()
            .WithColumn("deleted_by").AsCustom("UUID").Nullable();

        Execute.Sql(@"
            CREATE UNIQUE INDEX IF NOT EXISTS uq_coupon_customers_coupon_customer
                ON coupon_customers (coupon_id, customer_id)
                WHERE deleted_at IS NULL;

            CREATE INDEX IF NOT EXISTS idx_coupon_customers_customer_id
                ON coupon_customers (customer_id)
                WHERE deleted_at IS NULL;
        ");
    }

    public override void Down()
    {
        Delete.Table("coupon_customers");
    }
}
