using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu32VistaDePresupuesto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "vista_presupuesto_de_programas",
                schema: "programas",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    coordinador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    presupuesto_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ofertas_emitidas = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    becas_sin_desembolsar = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    renovaciones_pendientes = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    comprometido = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    desembolsado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    disponible = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    cupo = table.Column<int>(type: "integer", nullable: false),
                    cupo_disponible = table.Column<int>(type: "integer", nullable: false),
                    calculado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vista_presupuesto_de_programas", x => x.programa_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_vista_presupuesto_de_programas_coordinador_id",
                schema: "programas",
                table: "vista_presupuesto_de_programas",
                column: "coordinador_id");

            // Carga inicial (design decisión 2): las mismas fórmulas del agregado para los programas existentes.
            migrationBuilder.Sql(CargaInicialDeLaVistaDePresupuesto.Sql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "vista_presupuesto_de_programas",
                schema: "programas");
        }
    }
}
