using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class HistorialDeDatosDePago : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "actualizado_en",
                schema: "desembolsos",
                table: "datos_de_pago",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "identificacion_del_becario",
                schema: "desembolsos",
                table: "datos_de_pago",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "datos_de_pago_historial",
                schema: "desembolsos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    banco = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tipo_de_cuenta = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    numero_cifrado = table.Column<string>(type: "text", nullable: false),
                    ultimos_cuatro = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    titular_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    titular_identificacion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    titular_tercero_confirmado = table.Column<bool>(type: "boolean", nullable: false),
                    vigente_desde = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    vigente_hasta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_datos_de_pago_historial", x => x.id);
                    table.ForeignKey(
                        name: "fk_datos_de_pago_historial_datos_de_pago_becario_id",
                        column: x => x.becario_id,
                        principalSchema: "desembolsos",
                        principalTable: "datos_de_pago",
                        principalColumn: "becario_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_datos_de_pago_historial_becario_id_vigente_hasta",
                schema: "desembolsos",
                table: "datos_de_pago_historial",
                columns: new[] { "becario_id", "vigente_hasta" });

            migrationBuilder.Sql(
                "UPDATE desembolsos.datos_de_pago SET actualizado_en = registrado_en;");
            migrationBuilder.Sql(
                "UPDATE desembolsos.datos_de_pago SET identificacion_del_becario = titular_identificacion " +
                "WHERE titular_tercero_confirmado = false;");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION desembolsos.fn_historial_inmutable() RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'datos_de_pago_historial es de solo inserción: no se permite %.', TG_OP;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_historial_inmutable
    BEFORE UPDATE OR DELETE ON desembolsos.datos_de_pago_historial
    FOR EACH ROW EXECUTE FUNCTION desembolsos.fn_historial_inmutable();

CREATE TRIGGER trg_historial_sin_truncate
    BEFORE TRUNCATE ON desembolsos.datos_de_pago_historial
    FOR EACH STATEMENT EXECUTE FUNCTION desembolsos.fn_historial_inmutable();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_historial_sin_truncate ON desembolsos.datos_de_pago_historial;
DROP TRIGGER IF EXISTS trg_historial_inmutable ON desembolsos.datos_de_pago_historial;
DROP FUNCTION IF EXISTS desembolsos.fn_historial_inmutable();");

            migrationBuilder.DropTable(
                name: "datos_de_pago_historial",
                schema: "desembolsos");

            migrationBuilder.DropColumn(
                name: "actualizado_en",
                schema: "desembolsos",
                table: "datos_de_pago");

            migrationBuilder.DropColumn(
                name: "identificacion_del_becario",
                schema: "desembolsos",
                table: "datos_de_pago");
        }
    }
}
