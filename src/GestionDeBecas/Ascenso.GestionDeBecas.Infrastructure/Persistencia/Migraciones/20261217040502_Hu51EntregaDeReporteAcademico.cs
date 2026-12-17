using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu51EntregaDeReporteAcademico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "periodos_de_reporte",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    periodo = table.Column<string>(type: "text", nullable: false),
                    limite = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_periodos_de_reporte", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "seguimientos_academicos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo = table.Column<string>(type: "text", nullable: false),
                    limite = table.Column<DateOnly>(type: "date", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_seguimientos_academicos", x => x.id);
                    table.ForeignKey(
                        name: "fk_seguimientos_academicos_becas_beca_id",
                        column: x => x.beca_id,
                        principalTable: "becas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reportes_academicos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    seguimiento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    es_vigente = table.Column<bool>(type: "boolean", nullable: false),
                    datos = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reportes_academicos", x => x.id);
                    table.ForeignKey(
                        name: "fk_reportes_academicos_seguimientos_academicos_seguimiento_id",
                        column: x => x.seguimiento_id,
                        principalTable: "seguimientos_academicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_periodos_de_reporte_periodo_academico_id_programa_id",
                table: "periodos_de_reporte",
                columns: new[] { "periodo_academico_id", "programa_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_reportes_academicos_seguimiento_id",
                table: "reportes_academicos",
                column: "seguimiento_id",
                unique: true,
                filter: "es_vigente");

            migrationBuilder.CreateIndex(
                name: "ix_reportes_academicos_seguimiento_id_version",
                table: "reportes_academicos",
                columns: new[] { "seguimiento_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_seguimientos_academicos_beca_id_periodo",
                table: "seguimientos_academicos",
                columns: new[] { "beca_id", "periodo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_seguimientos_academicos_beca_id_periodo_academico_id",
                table: "seguimientos_academicos",
                columns: new[] { "beca_id", "periodo_academico_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "periodos_de_reporte");

            migrationBuilder.DropTable(
                name: "reportes_academicos");

            migrationBuilder.DropTable(
                name: "seguimientos_academicos");
        }
    }
}
