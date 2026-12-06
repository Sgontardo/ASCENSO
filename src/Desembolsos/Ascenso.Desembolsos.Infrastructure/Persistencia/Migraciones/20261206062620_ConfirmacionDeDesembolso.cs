using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class ConfirmacionDeDesembolso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "confirmado_en",
                schema: "desembolsos",
                table: "desembolsos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pago_cuenta_destino_enmascarada",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "pago_destinatario_id",
                schema: "desembolsos",
                table: "desembolsos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pago_destinatario_tipo",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "pago_fecha",
                schema: "desembolsos",
                table: "desembolsos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pago_metodo",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pago_moneda",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "pago_monto",
                schema: "desembolsos",
                table: "desembolsos",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pago_referencia",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "conciliaciones_de_pago",
                schema: "desembolsos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    desembolso_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    estado_de_la_beca = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    instante_del_cambio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    confirmado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    detectada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    pendiente = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conciliaciones_de_pago", x => x.id);
                    table.ForeignKey(
                        name: "fk_conciliaciones_de_pago_desembolsos_desembolso_id",
                        column: x => x.desembolso_id,
                        principalSchema: "desembolsos",
                        principalTable: "desembolsos",
                        principalColumn: "desembolso_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_desembolsos_desembolso_origen_id",
                schema: "desembolsos",
                table: "desembolsos",
                column: "desembolso_origen_id");

            migrationBuilder.CreateIndex(
                name: "ix_desembolsos_estado_fecha_programada",
                schema: "desembolsos",
                table: "desembolsos",
                columns: new[] { "estado", "fecha_programada" });

            migrationBuilder.CreateIndex(
                name: "ix_conciliaciones_de_pago_beca_id",
                schema: "desembolsos",
                table: "conciliaciones_de_pago",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_conciliaciones_de_pago_pendiente_detectada_en",
                schema: "desembolsos",
                table: "conciliaciones_de_pago",
                columns: new[] { "pendiente", "detectada_en" });

            migrationBuilder.CreateIndex(
                name: "ux_conciliaciones_desembolso",
                schema: "desembolsos",
                table: "conciliaciones_de_pago",
                column: "desembolso_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_desembolsos_desembolsos_desembolso_origen_id",
                schema: "desembolsos",
                table: "desembolsos",
                column: "desembolso_origen_id",
                principalSchema: "desembolsos",
                principalTable: "desembolsos",
                principalColumn: "desembolso_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_desembolsos_desembolsos_desembolso_origen_id",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropTable(
                name: "conciliaciones_de_pago",
                schema: "desembolsos");

            migrationBuilder.DropIndex(
                name: "ix_desembolsos_desembolso_origen_id",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropIndex(
                name: "ix_desembolsos_estado_fecha_programada",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "confirmado_en",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "pago_cuenta_destino_enmascarada",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "pago_destinatario_id",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "pago_destinatario_tipo",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "pago_fecha",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "pago_metodo",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "pago_moneda",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "pago_monto",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "pago_referencia",
                schema: "desembolsos",
                table: "desembolsos");
        }
    }
}
