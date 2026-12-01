using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu24ListaDeEspera : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lista_de_espera",
                schema: "evaluacion",
                columns: table => new
                {
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vigencia_hasta = table.Column<DateOnly>(type: "date", nullable: false),
                    esta_cerrada = table.Column<bool>(type: "boolean", nullable: false),
                    conformada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cerrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lista_de_espera", x => x.ciclo_id);
                });

            migrationBuilder.CreateTable(
                name: "entrada_de_lista_de_espera",
                schema: "evaluacion",
                columns: table => new
                {
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_del_postulante = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    posicion = table.Column<int>(type: "integer", nullable: false),
                    puntaje_consolidado = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    monto_estimado = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    propuesta_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    monto_liberado_propuesta = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    llamada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_entrada_de_lista_de_espera", x => new { x.ciclo_id, x.postulacion_id });
                    table.ForeignKey(
                        name: "fk_entrada_de_lista_de_espera_lista_de_espera_ciclo_id",
                        column: x => x.ciclo_id,
                        principalSchema: "evaluacion",
                        principalTable: "lista_de_espera",
                        principalColumn: "ciclo_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_entrada_de_lista_de_espera_ciclo_id_posicion",
                schema: "evaluacion",
                table: "entrada_de_lista_de_espera",
                columns: new[] { "ciclo_id", "posicion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lista_de_espera_esta_cerrada_vigencia_hasta",
                schema: "evaluacion",
                table: "lista_de_espera",
                columns: new[] { "esta_cerrada", "vigencia_hasta" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "entrada_de_lista_de_espera",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "lista_de_espera",
                schema: "evaluacion");
        }
    }
}
