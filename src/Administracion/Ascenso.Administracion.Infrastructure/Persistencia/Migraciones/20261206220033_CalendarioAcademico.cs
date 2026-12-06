using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Administracion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class CalendarioAcademico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "calendario_academico",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    aviso_de_periodo_faltante_enviado_para = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_calendario_academico", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "periodo_academico",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    fecha_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_fin = table.Column<DateOnly>(type: "date", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    calendario_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_periodo_academico", x => x.id);
                    table.ForeignKey(
                        name: "fk_periodo_academico_calendario_academico_calendario_id",
                        column: x => x.calendario_id,
                        principalSchema: "administracion",
                        principalTable: "calendario_academico",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_periodo_academico_calendario_id",
                schema: "administracion",
                table: "periodo_academico",
                column: "calendario_id");

            migrationBuilder.CreateIndex(
                name: "ix_periodo_academico_codigo",
                schema: "administracion",
                table: "periodo_academico",
                column: "codigo",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "periodo_academico",
                schema: "administracion");

            migrationBuilder.DropTable(
                name: "calendario_academico",
                schema: "administracion");
        }
    }
}
