using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class ReservarEntregasEIndicesDeConsulta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reencolado_en",
                schema: "desembolsos",
                table: "reportes_financieros",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reserva_id",
                schema: "desembolsos",
                table: "outbox",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reservado_hasta",
                schema: "desembolsos",
                table: "outbox",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_calendarios_de_desembolsos_becario_id",
                schema: "desembolsos",
                table: "calendarios_de_desembolsos",
                column: "becario_id");

            migrationBuilder.CreateIndex(
                name: "ix_becas_para_pagos_becario_id",
                schema: "desembolsos",
                table: "becas_para_pagos",
                column: "becario_id");

            migrationBuilder.CreateIndex(
                name: "ix_becas_para_pagos_programa_id",
                schema: "desembolsos",
                table: "becas_para_pagos",
                column: "programa_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_calendarios_de_desembolsos_becario_id",
                schema: "desembolsos",
                table: "calendarios_de_desembolsos");

            migrationBuilder.DropIndex(
                name: "ix_becas_para_pagos_becario_id",
                schema: "desembolsos",
                table: "becas_para_pagos");

            migrationBuilder.DropIndex(
                name: "ix_becas_para_pagos_programa_id",
                schema: "desembolsos",
                table: "becas_para_pagos");

            migrationBuilder.DropColumn(
                name: "reencolado_en",
                schema: "desembolsos",
                table: "reportes_financieros");

            migrationBuilder.DropColumn(
                name: "reserva_id",
                schema: "desembolsos",
                table: "outbox");

            migrationBuilder.DropColumn(
                name: "reservado_hasta",
                schema: "desembolsos",
                table: "outbox");
        }
    }
}
