using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Domain.Consentimientos;
using Ascenso.Reporteria.Infrastructure.Impacto;
using Ascenso.Reporteria.Infrastructure.Indicadores;
using Ascenso.Reporteria.Infrastructure.Institucional;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Demo.Areas67;

internal static class SembradorReporteria
{
    public static async Task SembrarAsync(CadenasDeConexion cadenas, ContextoAreas67 contexto, CancellationToken ct)
    {
        await using var db = contexto.CrearContextoReporteria(cadenas.Reporteria);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ahora = contexto.Ahora;
        var m = contexto.Manifiesto.Reporteria;

        if (await db.Donantes.FindAsync(new object[] { m.Donante.DonanteId }, ct) is null)
        {
            db.Donantes.Add(new DonanteProyectado
            {
                DonanteId = m.Donante.DonanteId,
                Nombre = m.Donante.Nombre,
                Tipo = m.Donante.Tipo
            });
        }

        if (await db.Aportes.FindAsync(new object[] { m.Aporte.AporteId }, ct) is null)
        {
            db.Aportes.Add(new AporteProyectado
            {
                AporteId = m.Aporte.AporteId,
                ProgramaId = contexto.ProgramaId,
                DonanteId = m.Aporte.DonanteId,
                Monto = m.Aporte.Monto,
                RegistradoEn = ahora.AddDays(m.Aporte.Dias),
                PeriodoAcademicoId = Ids.PeriodoActualId
            });
        }

        if (await db.Presupuestos.FindAsync(new object[] { contexto.ProgramaId }, ct) is null)
        {
            db.Presupuestos.Add(new PresupuestoProyectado
            {
                ProgramaId = contexto.ProgramaId,
                Total = m.Presupuesto.Total,
                Comprometido = m.Presupuesto.Comprometido,
                Desembolsado = m.Presupuesto.Desembolsado,
                Disponible = m.Presupuesto.Disponible,
                ActualizadoEn = ahora.AddDays(m.Presupuesto.Dias)
            });
        }

        foreach (var definicion in m.Becas)
        {
            if (await db.Becas.FindAsync(new object[] { definicion.BecaId }, ct) is not null) continue;
            db.Becas.Add(new BecaProyectada
            {
                BecaId = definicion.BecaId,
                ProgramaId = contexto.ProgramaId,
                OfertaId = definicion.OfertaId,
                BecarioId = definicion.BecarioId,
                OtorgadaEn = ahora.AddDays(definicion.OtorgadaDias),
                Estado = definicion.Estado
            });
        }

        foreach (var definicion in m.Becarios)
        {
            if (await db.Becarios.FindAsync(new object[] { definicion.BecarioId }, ct) is not null) continue;
            db.Becarios.Add(new BecarioProyectado
            {
                BecarioId = definicion.BecarioId,
                UsuarioId = ResolverCuenta(contexto, definicion.Usuario),
                PostulanteId = definicion.PostulanteId ?? contexto.CuentaBecarioId,
                Nombre = definicion.Nombre
            });
        }

        foreach (var definicion in m.Desembolsos)
        {
            if (await db.Desembolsos.FindAsync(new object[] { definicion.DesembolsoId }, ct) is not null) continue;
            db.Desembolsos.Add(new DesembolsoProyectado
            {
                DesembolsoId = definicion.DesembolsoId,
                BecaId = definicion.BecaId,
                Monto = definicion.Monto,
                Moneda = definicion.Moneda,
                Referencia = definicion.Referencia,
                DestinatarioTipo = definicion.DestinatarioTipo,
                DestinatarioId = definicion.DestinatarioId,
                CuentaEnmascarada = definicion.CuentaEnmascarada,
                PagadoEn = ahora.AddDays(definicion.PagadoDias),
                MontoDevuelto = definicion.MontoDevuelto,
                DevueltoEn = definicion.DevueltoDias is { } dias ? ahora.AddDays(dias) : null
            });
        }

        foreach (var definicion in m.Postulaciones)
        {
            if (await db.Set<PostulacionProyectada>().FindAsync(new object[] { definicion.PostulacionId }, ct) is not null) continue;
            var fecha = ahora.AddDays(definicion.Dias);
            db.Set<PostulacionProyectada>().Add(new PostulacionProyectada
            {
                PostulacionId = definicion.PostulacionId,
                ProgramaId = contexto.ProgramaId,
                CicloId = m.CicloId,
                UniversidadId = m.UniversidadId,
                CarreraId = m.CarreraId,
                Estado = definicion.Estado,
                Fecha = fecha,
                ActualizadoEn = fecha.AddHours(1)
            });
        }

        foreach (var definicion in m.Riesgos)
        {
            if (await db.Set<RiesgoDeBecaProyectado>().FindAsync(new object[] { definicion.BecaId }, ct) is not null) continue;
            db.Set<RiesgoDeBecaProyectado>().Add(new RiesgoDeBecaProyectado
            {
                BecaId = definicion.BecaId,
                PermanenciaIncumplida = definicion.PermanenciaIncumplida,
                CompromisoVencido = definicion.CompromisoVencido,
                ReporteVencido = definicion.ReporteVencido,
                ActualizadoEn = ahora
            });
        }

        var definicionConsentimiento = m.Consentimiento;
        if (await db.Consentimientos.FindAsync(new object[] { definicionConsentimiento.BecaId }, ct) is null)
        {
            var beca = new BecaDelConsentimiento(
                definicionConsentimiento.BecaId,
                definicionConsentimiento.BecarioId,
                contexto.ProgramaId,
                "Activa",
                null);
            var consentimiento = Valor(ConsentimientoDePresentacion.Otorgar(
                null, beca, definicionConsentimiento.BecarioId,
                definicionConsentimiento.Datos, definicionConsentimiento.Testimonio,
                ahora.AddDays(definicionConsentimiento.Dias)), "otorgar consentimiento de presentaciÃ³n");
            db.Consentimientos.Add(consentimiento);
        }

        await AsegurarBitacoraAsync(db, contexto, ct);

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    private static async Task AsegurarBitacoraAsync(
        ReporteriaDbContext db, ContextoAreas67 contexto, CancellationToken ct)
    {
        var faltantes = new List<BitacoraManifiesto>();
        foreach (var definicion in contexto.Manifiesto.Reporteria.Bitacora)
        {
            var clave = Identificadores.Id(definicion.NumeroReservado);
            if (!await db.RegistrosDeBitacora.AnyAsync(r => r.ClaveDeIdempotencia == clave, ct))
                faltantes.Add(definicion);
        }
        if (faltantes.Count == 0) return;

        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(70070070)", ct);
        var ultimo = await db.RegistrosDeBitacora.AsNoTracking()
            .OrderByDescending(r => r.Secuencia)
            .Select(r => new { r.Secuencia, r.Hash })
            .FirstOrDefaultAsync(ct);
        var secuencia = ultimo?.Secuencia ?? 0;
        var hashAnterior = ultimo?.Hash ?? RegistroDeBitacora.HashDeOrigen;
        var ahora = contexto.Ahora;

        foreach (var definicion in faltantes)
        {
            var actor = CrearActor(contexto, definicion);
            var entidad = Valor(EntidadAfectada.Crear(definicion.EntidadTipo, definicion.EntidadId),
                "entidad afectada de bitÃ¡cora");
            var ocurrido = ahora.AddDays(definicion.Dias);
            var entrada = new EntradaDeBitacora(
                Identificadores.Id(definicion.NumeroReservado),
                definicion.Origen,
                ocurrido,
                actor,
                definicion.Accion,
                entidad,
                contexto.ProgramaId,
                definicion.PersonaAfectadaId,
                definicion.EstadoAnterior,
                definicion.EstadoNuevo,
                definicion.Justificacion,
                definicion.Datos,
                definicion.Correlacion);
            var validacion = RegistroDeBitacora.Validar(entrada);
            if (validacion.EsFallo)
                throw new InvalidOperationException(
                    $"Registro de bitÃ¡cora invÃ¡lido: {validacion.Error.Codigo} - {validacion.Error.Descripcion}");

            var registro = RegistroDeBitacora.Sellar(entrada, secuencia + 1, hashAnterior, ocurrido.AddMinutes(1));
            ReflexionDeEntidades.Fijar(registro, "Id", Identificadores.Id(definicion.NumeroReservado + 1000));
            ReflexionDeEntidades.Fijar(registro, "Hash", registro.CalcularHash());
            db.RegistrosDeBitacora.Add(registro);
            secuencia = registro.Secuencia;
            hashAnterior = registro.Hash;
        }
    }

    private static Actor CrearActor(ContextoAreas67 contexto, BitacoraManifiesto definicion) =>
        string.Equals(definicion.ActorTipo, nameof(TipoDeActor.Sistema), StringComparison.OrdinalIgnoreCase)
            ? Valor(Actor.DelSistema(definicion.ActorNombre ?? "Demo"), "actor del sistema")
            : Valor(Actor.DeUsuario(
                ResolverCuenta(contexto, definicion.ActorUsuario ?? string.Empty),
                definicion.ActorRol,
                definicion.ActorNombre), "actor usuario");

    private static Guid ResolverCuenta(ContextoAreas67 contexto, string cuenta) =>
        cuenta.Trim().ToLowerInvariant() switch
        {
            "postulante" => contexto.CuentaPostulanteId,
            "becario" => contexto.CuentaBecarioId,
            "coordinador" => contexto.CoordinadorId,
            "finanzas" => contexto.FinanzasId,
            _ => throw new InvalidOperationException($"Cuenta de demostraciÃ³n desconocida: {cuenta}.")
        };

    private static T Valor<T>(Ascenso.Reporteria.Domain.Comun.Result<T> resultado, string accion) =>
        resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException($"{accion}: {resultado.Error.Codigo} - {resultado.Error.Descripcion}");
}

