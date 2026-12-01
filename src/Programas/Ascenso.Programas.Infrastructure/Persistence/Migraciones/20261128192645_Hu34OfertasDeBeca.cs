using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu34OfertasDeBeca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ofertas_de_beca",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origen = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tipo_de_cobertura = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    costo_de_referencia_aplicado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    monto_por_periodo = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    duracion_en_periodos = table.Column<int>(type: "integer", nullable: false),
                    exige_compromiso = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_limite_de_respuesta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    carta_ruta = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    carta_tipo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    carta_tamano = table.Column<long>(type: "bigint", nullable: false),
                    reserva_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    emitida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    condiciones = table.Column<List<string>>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ofertas_de_beca", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "postulaciones_seleccionadas",
                schema: "programas",
                columns: table => new
                {
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_del_postulante = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    identificacion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origen = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tiene_discrepancia = table.Column<bool>(type: "boolean", nullable: false),
                    recibida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atendida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_postulaciones_seleccionadas", x => x.postulacion_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ofertas_de_beca_estado_fecha_limite_de_respuesta",
                schema: "programas",
                table: "ofertas_de_beca",
                columns: new[] { "estado", "fecha_limite_de_respuesta" });

            migrationBuilder.CreateIndex(
                name: "ix_ofertas_de_beca_postulacion_vigente",
                schema: "programas",
                table: "ofertas_de_beca",
                column: "postulacion_id",
                unique: true,
                filter: "estado IN ('Emitida', 'Aceptada')");

            migrationBuilder.CreateIndex(
                name: "ix_ofertas_de_beca_postulante_id_estado",
                schema: "programas",
                table: "ofertas_de_beca",
                columns: new[] { "postulante_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_postulaciones_seleccionadas_programa_id_atendida_en",
                schema: "programas",
                table: "postulaciones_seleccionadas",
                columns: new[] { "programa_id", "atendida_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ofertas_de_beca",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "postulaciones_seleccionadas",
                schema: "programas");
        }
    }
}
