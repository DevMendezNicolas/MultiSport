using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612091510)]
public class CreateTournamentPaymentsTable : Migration
{
    public override void Up()
    {
        // Libro contable financiero append-only: nunca se eliminan filas (sin deleted_at / deleted_by).
        Execute.Sql(@"
            CREATE TABLE tournament_payments (
                id UUID DEFAULT gen_random_uuid(),
                tournament_id UUID NOT NULL,
                team_id UUID NOT NULL,
                match_id UUID NULL,
                charge_concept VARCHAR(30) NOT NULL,
                payment_type VARCHAR(30) NOT NULL,
                payment_method VARCHAR(30) NOT NULL,
                amount NUMERIC(10, 2) NOT NULL,
                receipt_url TEXT NULL,
                notes VARCHAR(255) NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,

                CONSTRAINT pk_tournament_payments PRIMARY KEY (id),
                CONSTRAINT fk_tournament_payments_tournaments FOREIGN KEY (tournament_id)
                    REFERENCES tournaments (id) ON DELETE RESTRICT,
                CONSTRAINT fk_tournament_payments_teams FOREIGN KEY (team_id)
                    REFERENCES tournament_teams (id) ON DELETE RESTRICT,
                CONSTRAINT fk_tournament_payments_matches FOREIGN KEY (match_id)
                    REFERENCES tournament_matches (id) ON DELETE RESTRICT,
                CONSTRAINT ck_tournament_payments_concept CHECK (charge_concept IN ('registration', 'match_fee')),
                CONSTRAINT ck_tournament_payments_type CHECK (payment_type IN ('payment', 'refund', 'adjustment')),
                CONSTRAINT ck_tournament_payments_method CHECK (payment_method IN ('cash', 'transfer', 'card', 'mercadopago')),
                CONSTRAINT ck_tournament_payments_amount CHECK (
                    (payment_type = 'refund' AND amount < 0) OR
                    (payment_type <> 'refund' AND amount > 0)
                )
            );

            CREATE INDEX idx_tournament_payments_team_id
                ON tournament_payments (tournament_id, team_id);

            CREATE INDEX idx_tournament_payments_match_id
                ON tournament_payments (match_id)
                WHERE (match_id IS NOT NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("tournament_payments");
    }
}
