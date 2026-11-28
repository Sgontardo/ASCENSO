using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "programas");

            migrationBuilder.CreateTable(
                name: "bitacora_auditoria",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_rol = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    fecha_hora = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    agregado_id = table.Column<Guid>(type: "uuid", nullable: false),
                    justificacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    datos = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bitacora_auditoria", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "donantes",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    tipo = table.Column<int>(type: "integer", nullable: false),
                    identificacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    identificacion_normalizada = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    identificacion_tipo = table.Column<int>(type: "integer", nullable: false),
                    contacto_persona = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    contacto_correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    contacto_telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    estado = table.Column<int>(type: "integer", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_donantes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "programas_de_beca",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    periodo_inicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cobertura = table.Column<string>(type: "jsonb", nullable: false),
                    cupo = table.Column<int>(type: "integer", nullable: false),
                    duracion = table.Column<int>(type: "integer", nullable: false),
                    coordinador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<int>(type: "integer", nullable: false),
                    permite_acumulacion = table.Column<bool>(type: "boolean", nullable: false),
                    exige_compromiso = table.Column<bool>(type: "boolean", nullable: false),
                    configuracion = table.Column<string>(type: "jsonb", nullable: true),
                    version_de_revision = table.Column<int>(type: "integer", nullable: false),
                    enviado_a_aprobacion_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ultimas_observaciones = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    nombre_normalizado = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    historial_de_revisiones = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_programas_de_beca", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "aportes",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    donante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_del_aporte = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    referencia_del_acuerdo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    fecha_registro = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    registrado_por = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_aportes", x => x.id);
                    table.ForeignKey(
                        name: "fk_aportes_programas_de_beca_programa_id",
                        column: x => x.programa_id,
                        principalSchema: "programas",
                        principalTable: "programas_de_beca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ajustes_de_aporte",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    aporte_original_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    justificacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    registrado_por = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ajustes_de_aporte", x => x.id);
                    table.ForeignKey(
                        name: "fk_ajustes_de_aporte_aportes_aporte_original_id",
                        column: x => x.aporte_original_id,
                        principalSchema: "programas",
                        principalTable: "aportes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ajustes_de_aporte_programas_de_beca_programa_id",
                        column: x => x.programa_id,
                        principalSchema: "programas",
                        principalTable: "programas_de_beca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ajustes_de_aporte_aporte_original_id",
                schema: "programas",
                table: "ajustes_de_aporte",
                column: "aporte_original_id");

            migrationBuilder.CreateIndex(
                name: "ix_ajustes_de_aporte_programa_id",
                schema: "programas",
                table: "ajustes_de_aporte",
                column: "programa_id");

            migrationBuilder.CreateIndex(
                name: "ix_aportes_programa_id",
                schema: "programas",
                table: "aportes",
                column: "programa_id");

            migrationBuilder.CreateIndex(
                name: "ix_donantes_identificacion_normalizada",
                schema: "programas",
                table: "donantes",
                column: "identificacion_normalizada",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_programas_de_beca_periodo_inicio_id_nombre_normalizado",
                schema: "programas",
                table: "programas_de_beca",
                columns: new[] { "periodo_inicio_id", "nombre_normalizado" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ajustes_de_aporte",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "bitacora_auditoria",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "donantes",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "aportes",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "programas_de_beca",
                schema: "programas");
        }
    }
}
