using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Comunicaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu63Recordatorios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "plazo",
                schema: "comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    tipo_de_responsable = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    responsable_id = table.Column<Guid>(type: "uuid", nullable: false),
                    referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_limite = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cerrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    recordatorios_enviados = table.Column<List<int>>(type: "integer[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plazo", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "politica_de_comunicacion",
                schema: "comunicaciones",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vigente_desde = table.Column<DateOnly>(type: "date", nullable: false),
                    modificada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    antelaciones = table.Column<List<int>>(type: "integer[]", nullable: false),
                    antelaciones_anteriores = table.Column<List<int>>(type: "integer[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_politica_de_comunicacion", x => x.programa_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_plazo_estado_fecha_limite",
                schema: "comunicaciones",
                table: "plazo",
                columns: new[] { "estado", "fecha_limite" });

            migrationBuilder.CreateIndex(
                name: "ix_plazo_tipo_referencia_id",
                schema: "comunicaciones",
                table: "plazo",
                columns: new[] { "tipo", "referencia_id" },
                unique: true,
                filter: "estado = 'Pendiente'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plazo",
                schema: "comunicaciones");

            migrationBuilder.DropTable(
                name: "politica_de_comunicacion",
                schema: "comunicaciones");
        }
    }
}
