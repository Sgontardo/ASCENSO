using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu37CargaDelCompromiso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "alerta_de_vencimiento_emitida",
                schema: "programas",
                table: "compromisos_del_becario",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "estados_de_beca",
                schema: "programas",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_estados_de_beca", x => x.beca_id);
                });

            migrationBuilder.CreateTable(
                name: "versiones_del_compromiso",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    compromiso_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    archivo_ruta = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    archivo_tipo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    archivo_tamano = table.Column<long>(type: "bigint", nullable: false),
                    cargada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    motivo_de_rechazo = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    revisada_por = table.Column<Guid>(type: "uuid", nullable: true),
                    revisada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_versiones_del_compromiso", x => x.id);
                    table.ForeignKey(
                        name: "fk_versiones_del_compromiso_compromisos_del_becario_compromiso",
                        column: x => x.compromiso_id,
                        principalSchema: "programas",
                        principalTable: "compromisos_del_becario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_versiones_del_compromiso_compromiso_id_numero",
                schema: "programas",
                table: "versiones_del_compromiso",
                columns: new[] { "compromiso_id", "numero" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "estados_de_beca",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "versiones_del_compromiso",
                schema: "programas");

            migrationBuilder.DropColumn(
                name: "alerta_de_vencimiento_emitida",
                schema: "programas",
                table: "compromisos_del_becario");
        }
    }
}
