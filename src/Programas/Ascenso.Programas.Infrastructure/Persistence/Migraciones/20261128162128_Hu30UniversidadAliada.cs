using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu30UniversidadAliada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "universidades_aliadas",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    identificacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    identificacion_normalizada = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    contacto_nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    contacto_cargo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    contacto_correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    contacto_telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    datos_bancarios = table.Column<string>(type: "text", nullable: false),
                    integracion_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    integracion_formato = table.Column<int>(type: "integer", nullable: true),
                    integracion_escala_minima = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    integracion_escala_maxima = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    registrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_universidades_aliadas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "carreras_del_convenio",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    agregada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    retirada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_carreras_del_convenio", x => x.id);
                    table.ForeignKey(
                        name: "fk_carreras_del_convenio_universidades_aliadas_universidad_id",
                        column: x => x.universidad_id,
                        principalSchema: "programas",
                        principalTable: "universidades_aliadas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "convenios",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resumen = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    documento_ruta = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    documento_tipo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    documento_tamano = table.Column<long>(type: "bigint", nullable: false),
                    inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    fin = table.Column<DateOnly>(type: "date", nullable: false),
                    estado = table.Column<int>(type: "integer", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    vencido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_convenios", x => x.id);
                    table.ForeignKey(
                        name: "fk_convenios_universidades_aliadas_universidad_id",
                        column: x => x.universidad_id,
                        principalSchema: "programas",
                        principalTable: "universidades_aliadas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "costos_de_matricula",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_costos_de_matricula", x => x.id);
                    table.ForeignKey(
                        name: "fk_costos_de_matricula_universidades_aliadas_universidad_id",
                        column: x => x.universidad_id,
                        principalSchema: "programas",
                        principalTable: "universidades_aliadas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_carreras_del_convenio_universidad_id",
                schema: "programas",
                table: "carreras_del_convenio",
                column: "universidad_id");

            migrationBuilder.CreateIndex(
                name: "ix_convenios_universidad_id",
                schema: "programas",
                table: "convenios",
                column: "universidad_id");

            migrationBuilder.CreateIndex(
                name: "ix_costos_de_matricula_universidad_id_carrera_id_periodo_acade",
                schema: "programas",
                table: "costos_de_matricula",
                columns: new[] { "universidad_id", "carrera_id", "periodo_academico_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_universidades_aliadas_identificacion_normalizada",
                schema: "programas",
                table: "universidades_aliadas",
                column: "identificacion_normalizada",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "carreras_del_convenio",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "convenios",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "costos_de_matricula",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "universidades_aliadas",
                schema: "programas");
        }
    }
}
