using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(PostulacionesDbContext))]
[Migration("20261201010000_VerificacionDocumental")]
public sealed class VerificacionDocumental : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>("fecha_limite_propia", "postulaciones", schema: "postulaciones", nullable: true);
        migrationBuilder.AddColumn<Guid>("revisor_id", "postulacion_versiones_documento", schema: "postulaciones", nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>("revisada_en", "postulacion_versiones_documento", schema: "postulaciones", nullable: true);
        migrationBuilder.AddColumn<string>("motivo_rechazo", "postulacion_versiones_documento", schema: "postulaciones", maxLength: 500, nullable: true);
        migrationBuilder.CreateTable("conflictos_de_interes", table => new
        {
            declarante_id = table.Column<Guid>(nullable: false),
            persona_id = table.Column<Guid>(nullable: false),
            desde = table.Column<DateTimeOffset>(nullable: false)
        }, schema: "postulaciones", constraints: table =>
            table.PrimaryKey("pk_conflictos_de_interes", c => new { c.declarante_id, c.persona_id }));
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("conflictos_de_interes", "postulaciones");
        migrationBuilder.DropColumn("fecha_limite_propia", "postulaciones", "postulaciones");
        foreach (var columna in new[] { "revisor_id", "revisada_en", "motivo_rechazo" })
            migrationBuilder.DropColumn(columna, "postulacion_versiones_documento", "postulaciones");
    }
}
