using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class CalendarioDeDesembolsos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "becas_para_pagos",
                schema: "desembolsos",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    monto_aprobado_del_periodo = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    periodo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    periodo_anio = table.Column<int>(type: "integer", nullable: false),
                    periodo_numero = table.Column<int>(type: "integer", nullable: false),
                    compromiso_exigido = table.Column<bool>(type: "boolean", nullable: false),
                    compromiso_aprobado = table.Column<bool>(type: "boolean", nullable: false),
                    version_de_estado = table.Column<long>(type: "bigint", nullable: false),
                    actualizada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_becas_para_pagos", x => x.beca_id);
                });

            migrationBuilder.CreateTable(
                name: "calendarios_de_desembolsos",
                schema: "desembolsos",
                columns: table => new
                {
                    calendario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    periodo_anio = table.Column<int>(type: "integer", nullable: false),
                    periodo_numero = table.Column<int>(type: "integer", nullable: false),
                    modalidad = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    monto_aprobado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_calendarios_de_desembolsos", x => x.calendario_id);
                });

            migrationBuilder.CreateTable(
                name: "desembolsos",
                schema: "desembolsos",
                columns: table => new
                {
                    desembolso_id = table.Column<Guid>(type: "uuid", nullable: false),
                    calendario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    fecha_programada = table.Column<DateOnly>(type: "date", nullable: false),
                    destinatario_tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    destinatario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    desembolso_origen_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_desembolsos", x => x.desembolso_id);
                    table.ForeignKey(
                        name: "fk_desembolsos_calendarios_de_desembolsos_calendario_id",
                        column: x => x.calendario_id,
                        principalSchema: "desembolsos",
                        principalTable: "calendarios_de_desembolsos",
                        principalColumn: "calendario_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_becas_para_pagos_periodo_anio_periodo_numero_estado",
                schema: "desembolsos",
                table: "becas_para_pagos",
                columns: new[] { "periodo_anio", "periodo_numero", "estado" });

            migrationBuilder.CreateIndex(
                name: "ux_calendarios_beca_periodo",
                schema: "desembolsos",
                table: "calendarios_de_desembolsos",
                columns: new[] { "beca_id", "periodo_anio", "periodo_numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_desembolsos_calendario_id",
                schema: "desembolsos",
                table: "desembolsos",
                column: "calendario_id");

            migrationBuilder.CreateIndex(
                name: "ix_desembolsos_estado",
                schema: "desembolsos",
                table: "desembolsos",
                column: "estado");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "becas_para_pagos",
                schema: "desembolsos");

            migrationBuilder.DropTable(
                name: "desembolsos",
                schema: "desembolsos");

            migrationBuilder.DropTable(
                name: "calendarios_de_desembolsos",
                schema: "desembolsos");
        }
    }
}
