using Ascenso.Comunicaciones.Domain.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Ascenso.Demo.Certificacion;
using Ascenso.Reporteria.Domain.Consentimientos;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Demo.Areas67;

internal static class Certificacion67
{
    internal static async Task EjecutarAsync(CadenasDeConexion cadenas, ContextoAreas67 contexto,
        int lote, bool verificar, CancellationToken ct = default)
    {
        var expediente = IdentificadoresCertificacion.Areas123(lote, IdentificadoresCertificacion.CasoRevisionDocumental, 3);
        await using (var origen = Abrir(cadenas, "ascenso_postulacion"))
        {
            await origen.OpenAsync(ct);
            await using var consulta = new NpgsqlCommand("""
                SELECT p.programa_id, p.postulante_id
                FROM postulaciones.postulaciones p JOIN postulaciones.postulantes t ON p.postulante_id = t.id
                WHERE p.id = @id AND t.cuenta_id::text = @cuenta
                """, origen);
            consulta.Parameters.AddWithValue("id", expediente);
            consulta.Parameters.AddWithValue("cuenta", contexto.CuentaPostulanteId.ToString());
            await using var fila = await consulta.ExecuteReaderAsync(ct);
            if (!await fila.ReadAsync(ct))
                throw new InvalidOperationException($"Falta el expediente propio de revisión del lote {lote:D2}.");
            await Comunicaciones(cadenas, contexto, lote, expediente, fila.GetGuid(0), fila.GetGuid(1), verificar, ct);
        }

        var beca = IdentificadoresCertificacion.Areas45(lote, IdentificadoresCertificacion.CasoConsentimiento);
        await using var seguimiento = Abrir(cadenas, "ascenso_seguimiento");
        await seguimiento.OpenAsync(ct);
        await using var consultaBeca = new NpgsqlCommand("""
            SELECT oferta_id, becario_id, programa_id, estado FROM becas
            WHERE id = @id AND persona_id = @persona
            """, seguimiento);
        consultaBeca.Parameters.AddWithValue("id", beca);
        consultaBeca.Parameters.AddWithValue("persona", contexto.CuentaBecarioId);
        await using var datos = await consultaBeca.ExecuteReaderAsync(ct);
        if (!await datos.ReadAsync(ct))
            throw new InvalidOperationException($"Falta la beca para consentimiento del lote {lote:D2}.");
        await using var reporteria = contexto.CrearContextoReporteria(cadenas.Reporteria);
        await using var tx = await reporteria.Database.BeginTransactionAsync(ct);
        var proyeccion = await reporteria.Becas.FindAsync([beca], ct);
        var (oferta, becario, programa, estado) = (datos.GetGuid(0), datos.GetGuid(1), datos.GetGuid(2), datos.GetString(3));
        if (proyeccion == null && !verificar)
        {
            proyeccion = new BecaProyectada
            {
                BecaId = beca, OfertaId = oferta, BecarioId = becario, ProgramaId = programa,
                Estado = estado, OtorgadaEn = contexto.Ahora
            };
            reporteria.Becas.Add(proyeccion);
        }
        var titular = await reporteria.Becarios.FindAsync([becario], ct);
        if (proyeccion == null || proyeccion.OfertaId != oferta || proyeccion.BecarioId != becario ||
            proyeccion.ProgramaId != programa || titular?.UsuarioId != contexto.CuentaBecarioId)
            throw new InvalidOperationException($"Proyección de beca o titular incorrecto para el lote {lote:D2}. Verifique la semilla base.");
        var consentimiento = await reporteria.Consentimientos.FindAsync([beca], ct);
        if (consentimiento == null && !verificar)
        {
            var resultado = ConsentimientoDePresentacion.Otorgar(null,
                new BecaDelConsentimiento(beca, becario, programa, estado, null),
                becario, ["Universidad", "Carrera"], null, contexto.Ahora);
            if (resultado.EsFallo) throw new InvalidOperationException(resultado.Error.Descripcion);
            consentimiento = resultado.Valor;
            reporteria.Consentimientos.Add(consentimiento);
        }
        if (consentimiento?.BecarioId != becario)
            throw new InvalidOperationException($"Falta consentimiento del titular del lote {lote:D2}.");
        if (!verificar) await reporteria.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        Console.WriteLine($"L{lote:D2} | consultas asociadas a {expediente} | consentimiento de beca {beca}");
    }

    internal static async Task Comunicaciones(CadenasDeConexion cadenas, ContextoAreas67 contexto, int lote,
        Guid expediente, Guid programa, Guid persona, bool verificar, CancellationToken ct = default)
    {
        await using var db = contexto.CrearContextoComunicaciones(cadenas.Comunicaciones);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var conocido = await db.Set<ExpedienteConocido>().FindAsync([TipoDeExpediente.Postulacion, expediente], ct);
        if (conocido == null && !verificar)
        {
            conocido = new ExpedienteConocido
            {
                Tipo = TipoDeExpediente.Postulacion, Id = expediente, ProgramaId = programa,
                PostulanteId = persona, CuentaId = contexto.CuentaPostulanteId
            };
            db.Add(conocido);
        }
        if (conocido == null || conocido.ProgramaId != programa || conocido.PostulanteId != persona ||
            conocido.CuentaId != contexto.CuentaPostulanteId)
            throw new InvalidOperationException($"Falta expediente conocido del titular del lote {lote:D2}.");
        await SembradorComunicaciones.AsegurarConsultasQa(db, contexto, persona, expediente, programa, lote, verificar, ct);
        if (!verificar) await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static NpgsqlConnection Abrir(CadenasDeConexion cadenas, string baseDeDatos) =>
        new(new NpgsqlConnectionStringBuilder(cadenas.Identidad) { Database = baseDeDatos }.ConnectionString);
}
