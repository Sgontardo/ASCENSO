using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu52ReporteDesdeUniversidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "discrepancia",
                table: "seguimientos_academicos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "retiro_informado",
                table: "seguimientos_academicos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "sin_certificacion",
                table: "seguimientos_academicos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "version_certificada",
                table: "seguimientos_academicos",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "consultas_academicas_universitarias",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dia = table.Column<DateOnly>(type: "date", nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    proxima = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    estado = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_consultas_academicas_universitarias", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "respuestas_academicas_para_revision",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    consulta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    respuesta = table.Column<string>(type: "text", nullable: false),
                    recibida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_respuestas_academicas_para_revision", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_consultas_academicas_universitarias_beca_id_periodo_id_dia",
                table: "consultas_academicas_universitarias",
                columns: new[] { "beca_id", "periodo_id", "dia" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "consultas_academicas_universitarias");

            migrationBuilder.DropTable(
                name: "respuestas_academicas_para_revision");

            migrationBuilder.DropColumn(
                name: "discrepancia",
                table: "seguimientos_academicos");

            migrationBuilder.DropColumn(
                name: "retiro_informado",
                table: "seguimientos_academicos");

            migrationBuilder.DropColumn(
                name: "sin_certificacion",
                table: "seguimientos_academicos");

            migrationBuilder.DropColumn(
                name: "version_certificada",
                table: "seguimientos_academicos");
        }
    }
}
