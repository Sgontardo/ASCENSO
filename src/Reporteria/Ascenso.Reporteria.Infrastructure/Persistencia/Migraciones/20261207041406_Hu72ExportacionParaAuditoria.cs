using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Reporteria.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu72ExportacionParaAuditoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "aporte_proyectado",
                schema: "reporteria",
                columns: table => new
                {
                    aporte_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    donante_id = table.Column<Guid>(type: "uuid", nullable: true),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ajuste_de = table.Column<Guid>(type: "uuid", nullable: true),
                    justificacion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_aporte_proyectado", x => x.aporte_id);
                });

            migrationBuilder.CreateTable(
                name: "beca_proyectada",
                schema: "reporteria",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    oferta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    otorgada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_beca_proyectada", x => x.beca_id);
                });

            migrationBuilder.CreateTable(
                name: "desembolso_proyectado",
                schema: "reporteria",
                columns: table => new
                {
                    desembolso_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    moneda = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    referencia = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    destinatario_tipo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    destinatario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_enmascarada = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    pagado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    monto_devuelto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    devuelto_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_desembolso_proyectado", x => x.desembolso_id);
                });

            migrationBuilder.CreateTable(
                name: "documento_de_soporte",
                schema: "reporteria",
                columns: table => new
                {
                    tipo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    vigente_desde = table.Column<DateOnly>(type: "date", nullable: true),
                    vigente_hasta = table.Column<DateOnly>(type: "date", nullable: true),
                    descripcion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_documento_de_soporte", x => new { x.tipo, x.referencia_id });
                });

            migrationBuilder.CreateTable(
                name: "exportacion_para_auditoria",
                schema: "reporteria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitante_rol = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    desde = table.Column<DateOnly>(type: "date", nullable: false),
                    hasta = table.Column<DateOnly>(type: "date", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    solicitada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    terminada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    vence_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    desembolsos = table.Column<int>(type: "integer", nullable: false),
                    aportes = table.Column<int>(type: "integer", nullable: false),
                    documentos_incluidos = table.Column<int>(type: "integer", nullable: false),
                    tamano_en_bytes = table.Column<long>(type: "bigint", nullable: false),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    regenerada_de = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    faltantes = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exportacion_para_auditoria", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "paquete_de_auditoria",
                schema: "reporteria",
                columns: table => new
                {
                    exportacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contenido = table.Column<byte[]>(type: "bytea", nullable: false),
                    guardado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_paquete_de_auditoria", x => x.exportacion_id);
                });

            migrationBuilder.CreateTable(
                name: "presupuesto_proyectado",
                schema: "reporteria",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    comprometido = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    desembolsado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    disponible = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_presupuesto_proyectado", x => x.programa_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_aporte_proyectado_programa_id_registrado_en",
                schema: "reporteria",
                table: "aporte_proyectado",
                columns: new[] { "programa_id", "registrado_en" });

            migrationBuilder.CreateIndex(
                name: "ix_beca_proyectada_programa_id",
                schema: "reporteria",
                table: "beca_proyectada",
                column: "programa_id");

            migrationBuilder.CreateIndex(
                name: "ix_desembolso_proyectado_beca_id",
                schema: "reporteria",
                table: "desembolso_proyectado",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_desembolso_proyectado_pagado_en",
                schema: "reporteria",
                table: "desembolso_proyectado",
                column: "pagado_en");

            migrationBuilder.CreateIndex(
                name: "ix_documento_de_soporte_beca_id",
                schema: "reporteria",
                table: "documento_de_soporte",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_documento_de_soporte_programa_id_fecha",
                schema: "reporteria",
                table: "documento_de_soporte",
                columns: new[] { "programa_id", "fecha" });

            migrationBuilder.CreateIndex(
                name: "ix_exportacion_para_auditoria_estado",
                schema: "reporteria",
                table: "exportacion_para_auditoria",
                column: "estado");

            migrationBuilder.CreateIndex(
                name: "ix_exportacion_para_auditoria_solicitante_id_solicitada_en",
                schema: "reporteria",
                table: "exportacion_para_auditoria",
                columns: new[] { "solicitante_id", "solicitada_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aporte_proyectado",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "beca_proyectada",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "desembolso_proyectado",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "documento_de_soporte",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "exportacion_para_auditoria",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "paquete_de_auditoria",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "presupuesto_proyectado",
                schema: "reporteria");
        }
    }
}
