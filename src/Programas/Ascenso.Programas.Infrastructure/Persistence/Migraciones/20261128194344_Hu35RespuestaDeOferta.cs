using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu35RespuestaDeOferta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "beca_id",
                schema: "programas",
                table: "ofertas_de_beca",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_de_rechazo",
                schema: "programas",
                table: "ofertas_de_beca",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "respondida_en",
                schema: "programas",
                table: "ofertas_de_beca",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "becarios",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    identificacion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    oferta_de_origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    habilitado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_becarios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "compromisos_del_becario",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    oferta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coordinador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    texto_de_obligaciones = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    fecha_limite_de_entrega = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requerido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_compromisos_del_becario", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_becarios_postulante_id",
                schema: "programas",
                table: "becarios",
                column: "postulante_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_compromisos_del_becario_beca_id",
                schema: "programas",
                table: "compromisos_del_becario",
                column: "beca_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_compromisos_del_becario_programa_id_estado",
                schema: "programas",
                table: "compromisos_del_becario",
                columns: new[] { "programa_id", "estado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "becarios",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "compromisos_del_becario",
                schema: "programas");

            migrationBuilder.DropColumn(
                name: "beca_id",
                schema: "programas",
                table: "ofertas_de_beca");

            migrationBuilder.DropColumn(
                name: "motivo_de_rechazo",
                schema: "programas",
                table: "ofertas_de_beca");

            migrationBuilder.DropColumn(
                name: "respondida_en",
                schema: "programas",
                table: "ofertas_de_beca");
        }
    }
}
