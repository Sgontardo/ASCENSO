using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class CompletarSolicitudDeRenovacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "monto",
                table: "renovaciones",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<string>(
                name: "moneda",
                table: "renovaciones",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(3)",
                oldMaxLength: 3);

            migrationBuilder.AddColumn<Guid>(
                name: "coordinador_id",
                table: "renovaciones",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "intentos_de_reserva",
                table: "renovaciones",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "operacion_de_reserva_id",
                table: "renovaciones",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "proximo_intento_en",
                table: "renovaciones",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reserva_en_proceso_hasta",
                table: "renovaciones",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "resultado_de_reserva",
                table: "renovaciones",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ultimo_error_de_reserva",
                table: "renovaciones",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ventanas_de_renovacion",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    desde = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    hasta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ventanas_de_renovacion", x => new { x.programa_id, x.periodo_academico_id });
                    table.CheckConstraint("ck_ventana_fechas", "desde < hasta");
                });

            migrationBuilder.CreateIndex(
                name: "ix_renovaciones_operacion_de_reserva_id",
                table: "renovaciones",
                column: "operacion_de_reserva_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_renovaciones_proximo_intento_en",
                table: "renovaciones",
                column: "proximo_intento_en");

            migrationBuilder.Sql("""
                UPDATE renovaciones SET
                    resultado_de_reserva = CASE WHEN reserva_id IS NULL THEN 'ReservaSolicitada' ELSE 'Reservado' END,
                    operacion_de_reserva_id = id,
                    intentos_de_reserva = 1,
                    proximo_intento_en = CASE WHEN reserva_id IS NULL AND estado = 'PendienteDeEvaluacion' THEN CURRENT_TIMESTAMP END;
                ALTER TABLE renovaciones ALTER COLUMN resultado_de_reserva DROP DEFAULT;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_renovacion_reserva",
                table: "renovaciones",
                sql: "(resultado_de_reserva = 'MontoPendienteDeCalcular' AND monto IS NULL AND moneda IS NULL AND reserva_id IS NULL)\r\nOR (monto IS NOT NULL AND monto > 0 AND moneda IS NOT NULL AND\r\n    ((resultado_de_reserva = 'Reservado' AND reserva_id IS NOT NULL)\r\n    OR (resultado_de_reserva IN ('ReservaSolicitada','SinReserva') AND reserva_id IS NULL)))");

            migrationBuilder.CreateIndex(
                name: "ix_ventanas_de_renovacion_evento_id",
                table: "ventanas_de_renovacion",
                column: "evento_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT FROM renovaciones WHERE monto IS NULL OR moneda IS NULL) THEN
                        RAISE EXCEPTION 'Existen renovaciones pendientes de calcular. Resolverlas antes de revertir.';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "ventanas_de_renovacion");

            migrationBuilder.DropIndex(
                name: "ix_renovaciones_operacion_de_reserva_id",
                table: "renovaciones");

            migrationBuilder.DropIndex(
                name: "ix_renovaciones_proximo_intento_en",
                table: "renovaciones");

            migrationBuilder.DropCheckConstraint(
                name: "ck_renovacion_reserva",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "coordinador_id",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "intentos_de_reserva",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "operacion_de_reserva_id",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "proximo_intento_en",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "reserva_en_proceso_hasta",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "resultado_de_reserva",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "ultimo_error_de_reserva",
                table: "renovaciones");

            migrationBuilder.AlterColumn<decimal>(
                name: "monto",
                table: "renovaciones",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "moneda",
                table: "renovaciones",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(3)",
                oldMaxLength: 3,
                oldNullable: true);
        }
    }
}
