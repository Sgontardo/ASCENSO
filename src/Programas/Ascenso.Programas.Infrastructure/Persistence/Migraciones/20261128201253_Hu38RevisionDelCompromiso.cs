using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu38RevisionDelCompromiso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "conflictos_de_interes",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    declarante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    persona_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recibido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conflictos_de_interes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_conflictos_de_interes_declarante_id_persona_id",
                schema: "programas",
                table: "conflictos_de_interes",
                columns: new[] { "declarante_id", "persona_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "conflictos_de_interes",
                schema: "programas");
        }
    }
}
