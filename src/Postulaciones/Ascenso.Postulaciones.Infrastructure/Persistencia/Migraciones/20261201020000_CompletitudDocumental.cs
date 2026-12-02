using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(PostulacionesDbContext))]
[Migration("20261201020000_CompletitudDocumental")]
public sealed class CompletitudDocumental : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>("subsanacion_procesada", "ciclos", schema: "postulaciones", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<string>("motivo_no_elegible", "postulaciones", type: "jsonb", schema: "postulaciones", nullable: true);
        migrationBuilder.CreateIndex("ix_postulaciones_subsanacion_propia", "postulaciones", "fecha_limite_propia",
            schema: "postulaciones", filter: "estado = 'EnVerificacion' AND fecha_limite_propia IS NOT NULL");
        migrationBuilder.CreateIndex("ix_ciclos_subsanacion_pendiente", "ciclos", "limite_subsanacion",
            schema: "postulaciones", filter: "estado = 3 AND cierre_procesado AND NOT subsanacion_procesada");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("ix_postulaciones_subsanacion_propia", "postulaciones", "postulaciones");
        migrationBuilder.DropIndex("ix_ciclos_subsanacion_pendiente", "ciclos", "postulaciones");
        migrationBuilder.DropColumn("motivo_no_elegible", "postulaciones", "postulaciones");
        migrationBuilder.DropColumn("subsanacion_procesada", "ciclos", "postulaciones");
    }
}
