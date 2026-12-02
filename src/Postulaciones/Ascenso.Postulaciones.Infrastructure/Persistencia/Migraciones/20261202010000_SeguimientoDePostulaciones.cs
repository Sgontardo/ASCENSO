using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(PostulacionesDbContext))]
[Migration("20261202010000_SeguimientoDePostulaciones")]
public sealed class SeguimientoDePostulaciones : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>("oferta_id", "postulaciones", schema: "postulaciones", nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>("creada_en", "postulaciones", schema: "postulaciones", nullable: true);
        migrationBuilder.Sql("""
            UPDATE postulaciones.postulaciones p SET creada_en = inicio.fecha
            FROM (
                SELECT datos_json ->> 'postulacionId' AS id, MIN(ocurrido_en) AS fecha
                FROM postulaciones.outbox WHERE nombre = 'PostulacionIniciada'
                GROUP BY datos_json ->> 'postulacionId'
            ) inicio WHERE p.id::text = inicio.id
            """);
        migrationBuilder.CreateTable("eventos_ignorados", table => new
        {
            evento_id = table.Column<Guid>(nullable: false),
            postulacion_id = table.Column<Guid>(nullable: false),
            tipo = table.Column<string>(maxLength: 64, nullable: false),
            motivo = table.Column<string>(maxLength: 64, nullable: false),
            registrado_en = table.Column<DateTimeOffset>(nullable: false)
        }, schema: "postulaciones", constraints: table => table.PrimaryKey("pk_eventos_ignorados", x => x.evento_id));
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("eventos_ignorados", "postulaciones");
        migrationBuilder.DropColumn("oferta_id", "postulaciones", "postulaciones");
        migrationBuilder.DropColumn("creada_en", "postulaciones", "postulaciones");
    }
}
