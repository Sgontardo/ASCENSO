using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu46RevisionesDeSuspension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "suspension_vigente_id",
                schema: "desembolsos",
                table: "becas_para_pagos",
                type: "uuid",
                nullable: true,
                computedColumnSql: "(suspension::jsonb ->> 'SuspensionId')::uuid",
                stored: true);

            migrationBuilder.CreateTable(
                name: "cierres_de_revision",
                schema: "desembolsos",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cierres_de_revision", x => x.beca_id);
                });

            migrationBuilder.CreateTable(
                name: "posposiciones_de_revision_pendientes",
                schema: "desembolsos",
                columns: table => new
                {
                    suspension_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nueva_fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    version_de_estado = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_posposiciones_de_revision_pendientes", x => x.suspension_id);
                });

            migrationBuilder.CreateTable(
                name: "revisiones_de_suspension",
                schema: "desembolsos",
                columns: table => new
                {
                    suspension_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "text", nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: false),
                    fecha_de_revision = table.Column<DateOnly>(type: "date", nullable: true),
                    suspendida_desde = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    estado = table.Column<string>(type: "text", nullable: false),
                    avisos_enviados = table.Column<int>(type: "integer", nullable: false),
                    ultimo_aviso_en = table.Column<DateOnly>(type: "date", nullable: true),
                    ultimo_aviso_historico_en = table.Column<DateOnly>(type: "date", nullable: true),
                    version_de_estado = table.Column<long>(type: "bigint", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_revisiones_de_suspension", x => x.suspension_id);
                });

            migrationBuilder.CreateTable(
                name: "alertas_de_revision_de_suspension",
                schema: "desembolsos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    suspension_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coordinador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_del_becario = table.Column<string>(type: "text", nullable: false),
                    nombre_del_programa = table.Column<string>(type: "text", nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: false),
                    dias_suspendida = table.Column<int>(type: "integer", nullable: false),
                    numero_de_aviso = table.Column<int>(type: "integer", nullable: false),
                    fecha_de_revision = table.Column<DateOnly>(type: "date", nullable: false),
                    enlace = table.Column<string>(type: "text", nullable: false),
                    accion_esperada = table.Column<string>(type: "text", nullable: true),
                    generada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alertas_de_revision_de_suspension", x => x.id);
                    table.ForeignKey(
                        name: "fk_alertas_de_revision_de_suspension_revisiones_de_suspension_",
                        column: x => x.suspension_id,
                        principalSchema: "desembolsos",
                        principalTable: "revisiones_de_suspension",
                        principalColumn: "suspension_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_alertas_de_revision_de_suspension_programa_id_generada_en",
                schema: "desembolsos",
                table: "alertas_de_revision_de_suspension",
                columns: new[] { "programa_id", "generada_en" });

            migrationBuilder.CreateIndex(
                name: "ix_alertas_de_revision_de_suspension_suspension_id",
                schema: "desembolsos",
                table: "alertas_de_revision_de_suspension",
                column: "suspension_id");

            migrationBuilder.CreateIndex(
                name: "ix_revisiones_de_suspension_beca_id",
                schema: "desembolsos",
                table: "revisiones_de_suspension",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_revisiones_de_suspension_estado_fecha_de_revision",
                schema: "desembolsos",
                table: "revisiones_de_suspension",
                columns: new[] { "estado", "fecha_de_revision" });

            migrationBuilder.Sql("""
                INSERT INTO desembolsos.revisiones_de_suspension
                    (suspension_id, beca_id, programa_id, tipo, motivo, fecha_de_revision,
                     suspendida_desde, estado, avisos_enviados, version_de_estado)
                SELECT suspension_vigente_id, beca_id, programa_id,
                       suspension::jsonb ->> 'Tipo', suspension::jsonb ->> 'Motivo',
                       (suspension::jsonb ->> 'FechaDeRevision')::date,
                       actualizada_en, 'Vigente', 0, version_financiera
                FROM desembolsos.becas_para_pagos
                WHERE estado = 'Suspendida' AND version_financiera > 0
                  AND suspension_vigente_id <> '00000000-0000-0000-0000-000000000000'
                  AND programa_id <> '00000000-0000-0000-0000-000000000000'
                  AND NULLIF(btrim(suspension::jsonb ->> 'Tipo'), '') IS NOT NULL
                  AND NULLIF(btrim(suspension::jsonb ->> 'Motivo'), '') IS NOT NULL
                ON CONFLICT (suspension_id) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alertas_de_revision_de_suspension",
                schema: "desembolsos");

            migrationBuilder.DropTable(
                name: "cierres_de_revision",
                schema: "desembolsos");

            migrationBuilder.DropTable(
                name: "posposiciones_de_revision_pendientes",
                schema: "desembolsos");

            migrationBuilder.DropTable(
                name: "revisiones_de_suspension",
                schema: "desembolsos");

            migrationBuilder.DropColumn(
                name: "suspension_vigente_id",
                schema: "desembolsos",
                table: "becas_para_pagos");
        }
    }
}
