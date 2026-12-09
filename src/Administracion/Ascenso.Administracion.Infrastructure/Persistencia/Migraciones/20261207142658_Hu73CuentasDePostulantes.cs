using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Administracion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu73CuentasDePostulantes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cuenta",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    es_becario = table.Column<bool>(type: "boolean", nullable: false),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    acepto_tratamiento_de_datos_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    verificada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    bloqueada_hasta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cuenta", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "evento_de_identidad_procesado",
                schema: "administracion",
                columns: table => new
                {
                    clave = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    tipo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    instante = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evento_de_identidad_procesado", x => x.clave);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cuenta_correo",
                schema: "administracion",
                table: "cuenta",
                column: "correo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_evento_de_identidad_procesado_instante",
                schema: "administracion",
                table: "evento_de_identidad_procesado",
                column: "instante");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cuenta",
                schema: "administracion");

            migrationBuilder.DropTable(
                name: "evento_de_identidad_procesado",
                schema: "administracion");
        }
    }
}
