using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261211223500_ContextosDeRenovacion")]
public sealed class ContextosDeRenovacion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE contextos_de_renovacion (
            beca_id uuid NOT NULL REFERENCES becas(id),
            periodo_vigente_id uuid NOT NULL,
            version bigint NOT NULL CHECK (version > 0),
            datos jsonb NOT NULL,
            PRIMARY KEY (beca_id, periodo_vigente_id)
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE contextos_de_renovacion;");
}
