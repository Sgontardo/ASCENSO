using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Becarios;
using Ascenso.Programas.Domain.Ofertas.Events;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Programas.Domain.Donantes.Events;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades.Events;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>Mensaje de integración listo para el outbox: tipo (nombre del evento), instante y contenido JSON.</summary>
public sealed record MensajeDeIntegracion(string Tipo, DateTimeOffset OcurridoEn, string Contenido);

/// <summary>
/// Traducción explícita de cada evento de dominio a su contenido de integración (design decisión 6).
/// No se serializa el evento tal cual: cada tipo decide qué datos salen del servicio. Ningún contenido lleva la
/// identificación, el correo ni el teléfono del donante. Todos llevan el actor (actorId, actorRol) para que el Área 6
/// consolide la bitácora. Contenido en camelCase, enums como texto, ids como uuid (sobre del Área 2).
/// </summary>
public sealed class TraductorDeEventosDeIntegracion
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Dictionary<Type, Func<DomainEvent, object>> _contenidos = new()
    {
        // HU-29 · donantes (sin datos personales)
        [typeof(DonanteRegistrado)] = e => e is DonanteRegistrado d ? new { d.DonanteId, d.Tipo } : null!,
        [typeof(DonanteActualizado)] = e => e is DonanteActualizado d ? new { d.DonanteId, d.CamposModificados } : null!,
        [typeof(DonanteDesactivado)] = e => e is DonanteDesactivado d ? new { d.DonanteId } : null!,

        // HU-26 · registro y datos del programa
        [typeof(ProgramaDeBecaRegistrado)] = e => e is ProgramaDeBecaRegistrado p ? new { p.ProgramaId, p.CoordinadorId } : null!,
        [typeof(ProgramaDeBecaModificado)] = e => e is ProgramaDeBecaModificado p
            ? new { p.ProgramaId, p.NombreAnterior, p.NombreNuevo } : null!,
        [typeof(CoordinadorDeProgramaAsignado)] = e => e is CoordinadorDeProgramaAsignado p
            ? new { p.ProgramaId, p.CoordinadorAnteriorId, p.CoordinadorNuevoId } : null!,

        // HU-27 · configuración
        [typeof(ConfiguracionDeProgramaGuardada)] = e => e is ConfiguracionDeProgramaGuardada c
            ? new { c.ProgramaId, c.ApartadosModificados } : null!,
        [typeof(ConfiguracionDeProgramaEnviada)] = e => e is ConfiguracionDeProgramaEnviada c ? new { c.ProgramaId } : null!,

        // HU-28 · decisión de la Dirección
        [typeof(ProgramaDeBecaAprobado)] = e => e is ProgramaDeBecaAprobado a
            ? new { a.ProgramaId, a.DecisorId, a.CoordinadorId, a.VersionRevisada, a.Comentario } : null!,
        [typeof(ProgramaDeBecaDevuelto)] = e => e is ProgramaDeBecaDevuelto d
            ? new { d.ProgramaId, d.DecisorId, d.CoordinadorId, d.VersionRevisada, d.Observaciones } : null!,

        // HU-29 · aportes y ajustes
        [typeof(AporteRegistrado)] = e => e is AporteRegistrado a
            ? new { a.ProgramaId, a.AporteId, a.DonanteId, a.PeriodoAcademicoId, a.Monto, a.PresupuestoTotal } : null!,
        [typeof(AporteAjustado)] = e => e is AporteAjustado a
            ? new { a.ProgramaId, a.AjusteId, a.AporteOriginalId, a.Monto, a.Justificacion, a.PresupuestoTotal } : null!,

        // HU-30 · universidades aliadas (sin contacto designado ni número de cuenta completo)
        [typeof(UniversidadAliadaRegistrada)] = e => e is UniversidadAliadaRegistrada u
            ? new { u.UniversidadId, u.Nombre, u.ConvenioId, u.Inicio, u.Fin, u.Carreras } : null!,
        [typeof(ConvenioRenovado)] = e => e is ConvenioRenovado c
            ? new { c.UniversidadId, c.ConvenioId, c.ConvenioAnteriorId, c.Inicio, c.Fin } : null!,
        [typeof(ConvenioVencido)] = e => e is ConvenioVencido c
            ? new { c.UniversidadId, c.ConvenioId, c.Fin, c.ProgramaIds } : null!,
        [typeof(CarreraDelConvenioAgregada)] = e => e is CarreraDelConvenioAgregada c ? new { c.UniversidadId, c.CarreraId, c.Nombre } : null!,
        [typeof(CarreraDelConvenioRetirada)] = e => e is CarreraDelConvenioRetirada c ? new { c.UniversidadId, c.CarreraId, c.Nombre } : null!,
        [typeof(DatosBancariosDeLaUniversidadCambiados)] = e => e is DatosBancariosDeLaUniversidadCambiados d
            ? new { d.UniversidadId, d.Banco, d.CuentaEnmascarada } : null!,

        // HU-34 · ofertas (sin datos personales del postulante: el Área 1 y el Área 6 los tienen por su id)
        [typeof(OfertaEmitida)] = e => e is OfertaEmitida o
            ? new { o.OfertaId, o.ProgramaId, o.CicloId, o.PostulacionId, o.PostulanteId, o.UniversidadId, o.CarreraId, o.PeriodoAcademicoId,
                o.MontoPorPeriodo, o.DuracionEnPeriodos, o.ExigeCompromiso, o.FechaLimiteDeRespuesta, o.Carta, o.Origen } : null!,
        // HU-35 · respuesta a la oferta (D-A3-03: el Área 5 crea la beca con BecaId)
        [typeof(OfertaAceptada)] = e => e is OfertaAceptada a
            ? new { a.OfertaId, a.ProgramaId, a.CicloId, a.PostulacionId, a.PostulanteId, a.BecaId, a.BecarioId, a.UniversidadId, a.PeriodoAcademicoId,
                a.MontoPorPeriodo, a.DuracionEnPeriodos, a.Condiciones, a.ExigeCompromiso } : null!,
        [typeof(OfertaRechazada)] = e => e is OfertaRechazada r
            ? new { r.OfertaId, r.ProgramaId, r.CicloId, r.PostulacionId, r.PostulanteId, r.Motivo, r.MontoLiberado } : null!,
        [typeof(OfertaExpirada)] = e => e is OfertaExpirada x
            ? new { x.OfertaId, x.ProgramaId, x.CicloId, x.PostulacionId, x.PostulanteId, x.FechaLimiteDeRespuesta, x.MontoLiberado } : null!,
        [typeof(BecarioHabilitado)] = e => e is BecarioHabilitado b ? new { b.BecarioId, b.PostulanteId, b.UsuarioId, b.OfertaId } : null!,
        // El nombre de HU-68 se agrega de forma condicional en Traducir para no emitir un campo nulo.
        [typeof(CompromisoRequerido)] = e => e is CompromisoRequerido c
            ? new { c.CompromisoId, c.BecaId, c.BecarioId, c.OfertaId, c.ProgramaId, c.CoordinadorId, c.FechaLimiteDeEntrega } : null!,
        // HU-37 · entrega del compromiso
        [typeof(CompromisoCargado)] = e => e is CompromisoCargado c
            ? new { c.CompromisoId, c.BecaId, c.BecarioId, c.ProgramaId, c.CoordinadorId, c.NumeroDeVersion } : null!,
        [typeof(CompromisoNoEntregadoATiempo)] = e => e is CompromisoNoEntregadoATiempo c
            ? new { c.CompromisoId, c.BecaId, c.BecarioId, c.ProgramaId, c.CoordinadorId, c.FechaLimiteDeEntrega } : null!,
        // HU-38 · revisión del compromiso (D-A3-03: el Área 5 activa la beca con CompromisoAprobado)
        [typeof(CompromisoAprobado)] = e => e is CompromisoAprobado c
            ? new { c.CompromisoId, c.BecaId, c.BecarioId, c.ProgramaId, c.CoordinadorId } : null!,
        [typeof(CompromisoRechazado)] = e => e is CompromisoRechazado c
            ? new { c.CompromisoId, c.BecaId, c.BecarioId, c.ProgramaId, c.CoordinadorId, c.Motivo, c.FechaLimiteDeEntrega } : null!,
        [typeof(PostulacionRechazadaPorDobleBeneficio)] = e => e is PostulacionRechazadaPorDobleBeneficio r
            ? new { r.PostulacionId, r.PostulanteId, r.ProgramaId, r.CicloId, r.Regla, r.ProgramaDeLaBecaVigente, Motivo = "no doble beneficio" } : null!,
        [typeof(CostoDeMatriculaFaltante)] = e => e is CostoDeMatriculaFaltante c
            ? new { c.UniversidadId, c.CarreraId, c.PeriodoAcademicoId, c.ProgramaId, c.PostulacionId, c.OperacionBloqueada } : null!,

        // HU-32 · cifras nuevas para la actualización en vivo (SignalR en el servicio de notificaciones)
        [typeof(PresupuestoDelProgramaActualizado)] = e => e is PresupuestoDelProgramaActualizado p
            ? new { p.ProgramaId, p.CoordinadorId, p.PresupuestoTotal, p.Comprometido, p.Desembolsado, p.Disponible, p.Cupo, p.CupoDisponible } : null!,

        // HU-33 · reservas de presupuesto y cupo
        [typeof(PresupuestoReservado)] = e => e is PresupuestoReservado r
            ? new { r.ProgramaId, r.ReservaId, r.Origen, r.OrigenId, r.PeriodoAcademicoId, r.Monto, r.Disponible, r.CupoDisponible } : null!,
        [typeof(ReservaDePresupuestoRechazada)] = e => e is ReservaDePresupuestoRechazada r
            ? new { r.ProgramaId, r.Origen, r.OrigenId, r.MontoSolicitado, r.Disponible, r.CupoDisponible, r.Motivo } : null!,
        [typeof(PresupuestoLiberado)] = e => e is PresupuestoLiberado l
            ? new { l.ProgramaId, l.ReservaId, l.Origen, l.OrigenId, l.Monto, l.Disponible } : null!,

        // HU-31 · costos de matrícula por periodo
        [typeof(CostoDeMatriculaRegistrado)] = e => e is CostoDeMatriculaRegistrado c
            ? new { c.UniversidadId, c.PeriodoAcademicoId, c.Costos } : null!,
        [typeof(CostoDeMatriculaCorregido)] = e => e is CostoDeMatriculaCorregido c
            ? new { c.UniversidadId, c.CarreraId, c.PeriodoAcademicoId, c.MontoAnterior, c.MontoNuevo, c.Justificacion } : null!,
    };

    /// <summary>Tipos de evento que tienen traducción (los demás no salen del servicio).</summary>
    public IReadOnlyCollection<Type> TiposTraducidos => _contenidos.Keys;

    public MensajeDeIntegracion? Traducir(DomainEvent evento, Guid actorId, string actorRol)
    {
        if (!_contenidos.TryGetValue(evento.GetType(), out var contenidoDe))
            return null;

        // El contenido propio del evento más el actor, en un solo objeto JSON.
        var datos = JsonSerializer.SerializeToNode(contenidoDe(evento), Json)!.AsObject();
        if (evento is BecarioHabilitado { Nombre: { } nombre } && !string.IsNullOrWhiteSpace(nombre))
            datos["nombre"] = nombre.Trim();
        datos["actorId"] = actorId;
        datos["actorRol"] = actorRol;

        return new MensajeDeIntegracion(evento.GetType().Name, evento.OcurridoEn, datos.ToJsonString(Json));
    }
}
