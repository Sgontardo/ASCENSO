using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu33ReservasDePresupuesto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reservas_de_presupuesto",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origen = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto_reservado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    monto_desembolsado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ocupa_cupo = table.Column<bool>(type: "boolean", nullable: false),
                    operacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reservada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    liberada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    operacion_de_liberacion_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reservas_de_presupuesto", x => x.id);
                    table.ForeignKey(
                        name: "fk_reservas_de_presupuesto_programas_de_beca_programa_id",
                        column: x => x.programa_id,
                        principalSchema: "programas",
                        principalTable: "programas_de_beca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reservas_de_presupuesto_operacion_id",
                schema: "programas",
                table: "reservas_de_presupuesto",
                column: "operacion_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_reservas_de_presupuesto_programa_id_origen_id",
                schema: "programas",
                table: "reservas_de_presupuesto",
                columns: new[] { "programa_id", "origen_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reservas_de_presupuesto",
                schema: "programas");
        }
    }
}
