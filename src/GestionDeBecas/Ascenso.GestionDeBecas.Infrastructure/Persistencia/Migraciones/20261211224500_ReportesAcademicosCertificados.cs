using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261211224500_ReportesAcademicosCertificados")]
public sealed class ReportesAcademicosCertificados : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE reportes_academicos_certificados (
            beca_id uuid NOT NULL REFERENCES becas(id),
            periodo_academico_id uuid NOT NULL,
            version bigint NOT NULL CHECK (version > 0),
            datos jsonb NOT NULL,
            PRIMARY KEY (beca_id, periodo_academico_id)
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE reportes_academicos_certificados;");
}
