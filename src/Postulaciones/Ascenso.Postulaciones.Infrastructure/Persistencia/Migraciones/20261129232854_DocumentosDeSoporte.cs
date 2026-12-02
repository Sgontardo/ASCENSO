using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class DocumentosDeSoporte : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "estado",
                schema: "postulaciones",
                table: "postulacion_versiones_documento",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Cargado");

            migrationBuilder.AddColumn<string>(
                name: "nombre_original",
                schema: "postulaciones",
                table: "postulacion_versiones_documento",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "documento");

            migrationBuilder.AddColumn<string>(
                name: "sha256",
                schema: "postulaciones",
                table: "postulacion_versiones_documento",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "tamano",
                schema: "postulaciones",
                table: "postulacion_versiones_documento",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "tipo_mime",
                schema: "postulaciones",
                table: "postulacion_versiones_documento",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "application/octet-stream");

            migrationBuilder.CreateTable(
                name: "archivos_huerfanos",
                schema: "postulaciones",
                columns: table => new
                {
                    ruta = table.Column<string>(type: "text", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_archivos_huerfanos", x => x.ruta);
                });

            migrationBuilder.CreateIndex(
                name: "ix_postulacion_versiones_documento_referencia_archivo",
                schema: "postulaciones",
                table: "postulacion_versiones_documento",
                column: "referencia_archivo");

            migrationBuilder.CreateIndex(
                name: "ix_archivos_huerfanos_registrado_en",
                schema: "postulaciones",
                table: "archivos_huerfanos",
                column: "registrado_en");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "archivos_huerfanos",
                schema: "postulaciones");

            migrationBuilder.DropIndex(
                name: "ix_postulacion_versiones_documento_referencia_archivo",
                schema: "postulaciones",
                table: "postulacion_versiones_documento");

            migrationBuilder.DropColumn(
                name: "estado",
                schema: "postulaciones",
                table: "postulacion_versiones_documento");

            migrationBuilder.DropColumn(
                name: "nombre_original",
                schema: "postulaciones",
                table: "postulacion_versiones_documento");

            migrationBuilder.DropColumn(
                name: "sha256",
                schema: "postulaciones",
                table: "postulacion_versiones_documento");

            migrationBuilder.DropColumn(
                name: "tamano",
                schema: "postulaciones",
                table: "postulacion_versiones_documento");

            migrationBuilder.DropColumn(
                name: "tipo_mime",
                schema: "postulaciones",
                table: "postulacion_versiones_documento");
        }
    }
}
