using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Customers;

[Migration(202612121001)]
public class AlterCustomersTableAddTypeDocumentAndStatus : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            ALTER TABLE customers
                ADD COLUMN customer_type VARCHAR(20) NOT NULL DEFAULT 'individual',
                ADD COLUMN document_number VARCHAR(30) NULL,
                ADD COLUMN is_active BOOLEAN NOT NULL DEFAULT TRUE;

            ALTER TABLE customers
                ADD CONSTRAINT ck_customers_type
                CHECK (customer_type IN ('individual', 'organization'));

            CREATE UNIQUE INDEX uq_customers_complex_document
                ON customers (complex_id, document_number)
                WHERE (document_number IS NOT NULL AND deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Execute.Sql(@"
            DROP INDEX IF EXISTS uq_customers_complex_document;
            ALTER TABLE customers DROP CONSTRAINT IF EXISTS ck_customers_type;
            ALTER TABLE customers
                DROP COLUMN IF EXISTS is_active,
                DROP COLUMN IF EXISTS document_number,
                DROP COLUMN IF EXISTS customer_type;
        ");
    }
}
