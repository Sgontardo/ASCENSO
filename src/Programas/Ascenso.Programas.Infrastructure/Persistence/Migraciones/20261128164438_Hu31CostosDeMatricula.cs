using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu31CostosDeMatricula : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "correcciones_de_costo",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    costo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto_anterior = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    monto_nuevo = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    justificacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    registrado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_correcciones_de_costo", x => x.id);
                    table.ForeignKey(
                        name: "fk_correcciones_de_costo_costos_de_matricula_costo_id",
                        column: x => x.costo_id,
                        principalSchema: "programas",
                        principalTable: "costos_de_matricula",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "usos_de_costos",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origen = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usos_de_costos", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_correcciones_de_costo_costo_id",
                schema: "programas",
                table: "correcciones_de_costo",
                column: "costo_id");

            migrationBuilder.CreateIndex(
                name: "ix_usos_de_costos_universidad_id_carrera_id_periodo_academico_",
                schema: "programas",
                table: "usos_de_costos",
                columns: new[] { "universidad_id", "carrera_id", "periodo_academico_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "correcciones_de_costo",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "usos_de_costos",
                schema: "programas");
        }
    }
}
