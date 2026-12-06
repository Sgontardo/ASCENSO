using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Administracion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class ConflictosDeInteres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "conflicto_de_interes",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    declarante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rol_del_declarante = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    causa = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    explicacion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    declarado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    origen_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conflicto_de_interes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "responsable_alterno",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conflicto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    responsable_original_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rol_del_original = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    alterno_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    asignado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_responsable_alterno", x => x.id);
                    table.ForeignKey(
                        name: "fk_responsable_alterno_conflicto_de_interes_conflicto_id",
                        column: x => x.conflicto_id,
                        principalSchema: "administracion",
                        principalTable: "conflicto_de_interes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_conflicto_de_interes_declarante_id_postulante_id",
                schema: "administracion",
                table: "conflicto_de_interes",
                columns: new[] { "declarante_id", "postulante_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_conflicto_de_interes_postulante_id",
                schema: "administracion",
                table: "conflicto_de_interes",
                column: "postulante_id");

            migrationBuilder.CreateIndex(
                name: "ix_responsable_alterno_conflicto_id",
                schema: "administracion",
                table: "responsable_alterno",
                column: "conflicto_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_responsable_alterno_estado_creado_en",
                schema: "administracion",
                table: "responsable_alterno",
                columns: new[] { "estado", "creado_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "responsable_alterno",
                schema: "administracion");

            migrationBuilder.DropTable(
                name: "conflicto_de_interes",
                schema: "administracion");
        }
    }
}
