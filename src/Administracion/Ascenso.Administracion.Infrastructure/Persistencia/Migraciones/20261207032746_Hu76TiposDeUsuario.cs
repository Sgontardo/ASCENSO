using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Ascenso.Administracion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu76TiposDeUsuario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tipo_de_usuario",
                schema: "administracion",
                columns: table => new
                {
                    codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    es_base = table.Column<bool>(type: "boolean", nullable: false),
                    eliminado = table.Column<bool>(type: "boolean", nullable: false),
                    eliminado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    permisos = table.Column<List<string>>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tipo_de_usuario", x => x.codigo);
                });

            migrationBuilder.InsertData(
                schema: "administracion",
                table: "tipo_de_usuario",
                columns: new[] { "codigo", "eliminado", "eliminado_en", "es_base", "nombre", "permisos" },
                values: new object[,]
                {
                    { "AdministradorFinanciero", false, null, true, "Administrador financiero", new List<string> { "ConfirmarDesembolsos", "ExportarParaAuditoria", "ExportarReportes", "ModificarDatosDePago", "ProgramarDesembolsos", "RegistrarIncidenciasDeDesembolso", "ResponderConsultas" } },
                    { "Coordinador", false, null, true, "Coordinador de programa", new List<string> { "AnularResultadoNoElegible", "AsignarEvaluadores", "CerrarRevision", "ConfigurarComunicacionesDelPrograma", "ConfigurarProgramas", "ConfigurarRubrica", "ConformarComite", "ConsultarBitacora", "DeclararConflictoDeInteres", "EmitirOfertas", "EmitirRanking", "EvaluarPausas", "EvaluarPermanencia", "EvaluarRenovaciones", "PublicarConvocatorias", "ResolverCasosLimite", "ResponderConsultas", "RevisarCompromisos", "RevocarBecas", "SuspenderBecas", "VerDatosSocioeconomicos", "VerificarPostulaciones" } },
                    { "Direccion", false, null, true, "Dirección", new List<string> { "AprobarProgramas", "ConfigurarComunicacionesDelPrograma", "ConsultarBitacora", "DeclararConflictoDeInteres", "ExportarParaAuditoria", "ExportarReportes", "GenerarReporteDeImpacto", "GestionarCalendario", "GestionarTiposDeUsuario", "GestionarUsuarios", "RegistrarConvenios", "RegistrarDonantesYAportes", "RegistrarProgramas", "VerConsolidadoInstitucional", "VerPanelDeIndicadores" } },
                    { "MiembroDelComite", false, null, true, "Miembro del comité evaluador", new List<string> { "EvaluarPostulaciones", "VerDatosSocioeconomicos" } }
                });

            migrationBuilder.AddForeignKey(
                name: "fk_usuario_tipo_de_usuario_tipo",
                schema: "administracion",
                table: "usuario",
                column: "tipo",
                principalSchema: "administracion",
                principalTable: "tipo_de_usuario",
                principalColumn: "codigo",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_usuario_tipo_de_usuario_tipo",
                schema: "administracion",
                table: "usuario");

            migrationBuilder.DropTable(
                name: "tipo_de_usuario",
                schema: "administracion");
        }
    }
}
