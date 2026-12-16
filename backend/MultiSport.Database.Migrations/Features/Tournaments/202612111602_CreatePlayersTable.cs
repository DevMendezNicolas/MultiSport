using FluentMigrator;

namespace MultiSport.Database.Migrations.Features.Tournaments;

[Migration(202612111602)]
public class CreatePlayersTable : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE players (
                id UUID DEFAULT gen_random_uuid(),
                complex_id UUID NOT NULL,
                full_name VARCHAR(150) NOT NULL,
                document_number VARCHAR(30) NOT NULL,
                phone VARCHAR(50) NULL,
                email VARCHAR(255) NULL,
                is_active BOOLEAN NOT NULL DEFAULT TRUE,
                created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by UUID NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_by UUID NULL,
                deleted_at TIMESTAMPTZ NULL,
                deleted_by UUID NULL,

                CONSTRAINT pk_players PRIMARY KEY (id),
                CONSTRAINT fk_players_complexes FOREIGN KEY (complex_id)
                    REFERENCES complexes (id) ON DELETE CASCADE
            );

            CREATE UNIQUE INDEX uq_players_complex_dni
                ON players (complex_id, UPPER(document_number))
                WHERE (deleted_at IS NULL);

            CREATE INDEX idx_players_complex_id
                ON players (complex_id)
                WHERE (deleted_at IS NULL);
        ");
    }

    public override void Down()
    {
        Delete.Table("players");
    }
}
