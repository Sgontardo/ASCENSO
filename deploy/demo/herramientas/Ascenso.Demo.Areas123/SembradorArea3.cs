using Ascenso.Programas.Domain.Becarios;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Dinero = Ascenso.Programas.Domain.Programas.Dinero;

namespace Ascenso.Demo.Areas123;

internal static class SembradorArea3
{
    public static async Task SembrarAsync(CadenasDeConexion cadenas, ContextoAreas123 contexto, CancellationToken ct)
    {
        contexto.ConfigurarCifradoDeProgramas();
        await using var db = contexto.CrearContextoProgramas(cadenas.Programas);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ahora = contexto.Ahora;
        var m = contexto.Manifiesto;

        await AsegurarDonanteAsync(db, m, ahora, ct);
        await AsegurarUniversidadAsync(db, contexto, ahora, ct);
        await AsegurarProgramaAsync(db, contexto, ahora, ct);
        await AsegurarProgramaHu02Async(db, contexto, ahora, ct);

        var postulacionDiscrepancia = m.PostulacionEnCurso("evaluacionDiscrepancia");
        var candidatoDiscrepancia = m.Candidato(postulacionDiscrepancia.CandidatoClave);
        var postulacionPendiente = m.PostulacionEnCurso("evaluacionPendiente");
        var candidatoPendiente = m.Candidato(postulacionPendiente.CandidatoClave);

        var datosOfertaEmitida = new DatosDeOferta(
            Identificadores.Id(postulacionDiscrepancia.NumeroReservado),
            Ids.CicloEnCursoId,
            contexto.ProgramaId,
            Identificadores.Id(candidatoDiscrepancia.NumeroReservado),
            Ids.UniversidadId,
            Ids.CarreraId,
            contexto.PeriodoActual.Id,
            OrigenDeOferta.Ranking);
        await AsegurarOfertaAsync(db, contexto, datosOfertaEmitida, Ids.OfertaEmitidaId,
            Ids.ReservaOfertaEmitidaId, aceptada: false, becaId: null, becarioId: null, ahora, ct);

        var datosOfertaAceptada = new DatosDeOferta(
            Identificadores.Id(postulacionPendiente.NumeroReservado),
            Ids.CicloEnCursoId,
            contexto.ProgramaId,
            Identificadores.Id(candidatoPendiente.NumeroReservado),
            Ids.UniversidadId,
            Ids.CarreraId,
            contexto.PeriodoActual.Id,
            OrigenDeOferta.Ranking);
        await AsegurarOfertaAsync(db, contexto, datosOfertaAceptada, Ids.OfertaAceptadaId,
            Ids.ReservaBecaId, aceptada: true, Ids.BecaId, Ids.BecarioId, ahora, ct);

        await AsegurarBecarioAsync(db, contexto, candidatoPendiente, ahora, ct);
        await AsegurarCompromisoAsync(db, contexto, ahora, ct);
        await AsegurarEstadoBecaAsync(db, contexto, candidatoPendiente, ahora, ct);

        await db.SaveChangesAsync(ct);
        await ActualizarVistaDemoAsync(db, contexto, ct);
        await transaccion.CommitAsync(ct);
    }

    internal static async Task ActualizarVistaDemoAsync(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ContextoAreas123 contexto, CancellationToken ct)
    {
        // Recargar el agregado completo, incluidos ajustes y reservas: la semilla
        // guarda directamente con EF y no pasa por los handlers de presupuesto.
        db.ChangeTracker.Clear();
        var vista = new VistaDePresupuesto(db);
        foreach (var programaId in new[] { contexto.ProgramaId, Ids.ProgramaHu02Id }.Distinct())
        {
            if (await vista.ProyectarAsync(programaId, contexto.Ahora, ct) is null && programaId == contexto.ProgramaId)
                throw new InvalidOperationException("No existe el programa principal de demo; no se puede reparar su vista de presupuesto.");
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task AsegurarDonanteAsync(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ManifiestoAreas123 m, DateTimeOffset ahora, CancellationToken ct)
    {
        if (await db.Donantes.AnyAsync(d => d.Id == Ids.DonanteId, ct)) return;

        var tipo = Enum.Parse<TipoDeDonante>(m.Donante.Tipo, ignoreCase: true);
        var donante = Valor(Donante.Registrar(
            Valor(NombreODenominacion.Crear(m.Donante.Nombre), "nombre del donante"),
            tipo,
            Valor(IdentificacionFiscal.Crear(tipo, m.Donante.Identificacion), "identificación del donante"),
            Valor(ContactoDelDonante.Crear(m.Donante.ContactoPersona, m.Donante.ContactoCorreo, m.Donante.ContactoTelefono),
                "contacto del donante"),
            ahora), "registrar donante");
        ReflexionDeEntidades.FijarId(donante, Ids.DonanteId);
        db.Donantes.Add(donante);
    }

    private static async Task AsegurarUniversidadAsync(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ContextoAreas123 contexto, DateTimeOffset ahora, CancellationToken ct)
    {
        if (await db.Universidades.AnyAsync(u => u.Id == Ids.UniversidadId, ct)) return;

        var m = contexto.Manifiesto.Universidad;
        var hoy = DateOnly.FromDateTime(ahora.UtcDateTime);
        var convenio = new NuevoConvenio(
            Valor(ResumenDelConvenio.Crear(m.Convenio.Resumen), "resumen del convenio"),
            Valor(ReferenciaDeArchivo.Crear(m.Convenio.DocumentoRuta, ReferenciaDeArchivo.TipoPdf,
                m.Convenio.DocumentoTamanoEnBytes), "documento del convenio"),
            Valor(VigenciaDelConvenio.Crear(
                hoy.AddDays(m.Convenio.VigenciaInicioDias),
                hoy.AddDays(m.Convenio.VigenciaFinDias)), "vigencia del convenio"));
        var carreras = m.Carreras.Select(c => new CarreraConCosto(
            Valor(NombreDeCarrera.Crear(c.Nombre), "nombre de carrera"),
            contexto.PeriodoActual.Id,
            Valor(Dinero.Crear(c.Costo), "costo de matrícula"))).ToList();
        IntegracionAcademica? integracion = null;
        if (!string.IsNullOrWhiteSpace(m.Integracion.UrlDeLaApi))
        {
            integracion = Valor(IntegracionAcademica.Crear(
                m.Integracion.UrlDeLaApi,
                Enum.Parse<FormatoDeNotas>(m.Integracion.FormatoDeNotas, ignoreCase: true),
                m.Integracion.EscalaMinima,
                m.Integracion.EscalaMaxima), "integración académica");
        }

        var datos = new NuevaUniversidad(
            Valor(NombreDeUniversidad.Crear(m.Nombre), "nombre de la universidad"),
            Valor(IdentificacionLegal.Crear(m.Identificacion), "identificación legal"),
            convenio,
            carreras,
            Valor(ContactoDesignado.Crear(m.ContactoNombre, m.ContactoCargo, m.ContactoCorreo, m.ContactoTelefono),
                "contacto designado"),
            Valor(DatosBancariosDeLaUniversidad.Crear(
                m.DatosBancarios.Banco,
                Enum.Parse<TipoDeCuenta>(m.DatosBancarios.TipoDeCuenta, ignoreCase: true),
                m.DatosBancarios.NumeroDeCuenta,
                m.DatosBancarios.Titular), "datos bancarios"),
            integracion);

        var universidad = Valor(UniversidadAliada.Registrar(datos, ahora), "registrar universidad aliada");
        ReflexionDeEntidades.FijarId(universidad, Ids.UniversidadId);

        var convenioCreado = universidad.Convenios.Single();
        ReflexionDeEntidades.FijarId(convenioCreado, Ids.ConvenioId);
        ReflexionDeEntidades.Fijar(convenioCreado, "UniversidadId", Ids.UniversidadId);

        var carreraCreada = universidad.Carreras.Single();
        ReflexionDeEntidades.FijarId(carreraCreada, Ids.CarreraId);
        ReflexionDeEntidades.Fijar(carreraCreada, "UniversidadId", Ids.UniversidadId);

        var costoCreado = universidad.Costos.Single();
        ReflexionDeEntidades.FijarId(costoCreado, Ids.CostoMatriculaId);
        ReflexionDeEntidades.Fijar(costoCreado, "UniversidadId", Ids.UniversidadId);
        ReflexionDeEntidades.Fijar(costoCreado, "CarreraId", Ids.CarreraId);

        db.Universidades.Add(universidad);
    }

    private static async Task AsegurarProgramaAsync(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ContextoAreas123 contexto, DateTimeOffset ahora, CancellationToken ct)
    {
        var existente = await db.Programas
            .Include(p => p.Aportes)
            .Include(p => p.Reservas)
            .SingleOrDefaultAsync(p => p.Id == contexto.ProgramaId, ct);
        if (existente is not null) return;

        var m = contexto.Manifiesto;
        var p = m.Programa;
        var programa = CrearProgramaVigente(contexto, contexto.ProgramaId, Ids.AporteId,
            p.Nombre, p.Descripcion, p.Cupo, p.PermiteAcumulacion, m.Aporte.Referencia, ahora);

        var montoOfertaEmitida = m.Oferta.MontoPorPeriodo * m.Oferta.DuracionEnPeriodos;
        var reservaEmitida = programa.Reservar(new SolicitudDeReserva(
            OrigenDeReserva.Oferta, Ids.OfertaEmitidaId, contexto.PeriodoActual.Id,
            montoOfertaEmitida, Ids.OperacionReservaOfertaEmitidaId), ahora);
        if (reservaEmitida.EsFallo || !reservaEmitida.Valor.Aceptada)
            throw new InvalidOperationException("No se pudo reservar presupuesto y cupo para la oferta emitida.");
        ReflexionDeEntidades.FijarId(programa.Reservas.Last(), Ids.ReservaOfertaEmitidaId);

        var reservaBeca = programa.Reservar(new SolicitudDeReserva(
            OrigenDeReserva.Oferta, Ids.OfertaAceptadaId, contexto.PeriodoActual.Id,
            m.BecaActiva.MontoReservado, Ids.OperacionReservaOfertaAceptadaId), ahora);
        if (reservaBeca.EsFallo || !reservaBeca.Valor.Aceptada)
            throw new InvalidOperationException("No se pudo reservar presupuesto y cupo para la oferta aceptada.");
        ReflexionDeEntidades.FijarId(programa.Reservas.Last(), Ids.ReservaBecaId);

        Exigir(programa.VincularReservaABeca(Ids.ReservaBecaId, Ids.OfertaAceptadaId, Ids.BecaId),
            "vincular reserva a la beca activa");
        db.Programas.Add(programa);
    }

    private static async Task AsegurarProgramaHu02Async(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ContextoAreas123 contexto, DateTimeOffset ahora, CancellationToken ct)
    {
        if (await db.Programas.AnyAsync(p => p.Id == Ids.ProgramaHu02Id, ct)) return;

        var hu02 = contexto.Manifiesto.Hu02;
        db.Programas.Add(CrearProgramaVigente(contexto, Ids.ProgramaHu02Id, Ids.AporteHu02Id,
            hu02.Nombre, "Programa local de prueba HU02; no corresponde a una beca real.",
            hu02.Cupo, false, "DEMO LOCAL HU02", ahora));
    }

    internal static ProgramaDeBeca CrearProgramaVigente(ContextoAreas123 contexto, Guid programaId, Guid aporteId,
        string nombre, string descripcion, int cupo, bool permiteAcumulacion, string referenciaAporte,
        DateTimeOffset ahora, bool pendienteAprobacion = false)
    {
        var m = contexto.Manifiesto;
        var p = m.Programa;
        var nuevoAporte = new NuevoAporte(Ids.DonanteId,
            Valor(Dinero.Crear(m.Aporte.Monto), "monto del aporte"), contexto.PeriodoActual.Id,
            ahora, referenciaAporte);
        var programa = Valor(ProgramaDeBeca.Registrar(
            Valor(NombrePrograma.Crear(nombre), "nombre del programa"), descripcion, contexto.PeriodoActual.Id,
            CrearCobertura(p.Cobertura), Valor(Cupo.Crear(cupo), "cupo del programa"),
            Valor(DuracionEnPeriodos.Crear(p.DuracionEnPeriodos), "duración del programa"),
            permiteAcumulacion, p.ExigeCompromiso, contexto.Identidades.CoordinadorId,
            [nuevoAporte], ahora), "registrar programa");

        ReflexionDeEntidades.FijarId(programa, programaId);
        foreach (var aporte in programa.Aportes)
        {
            ReflexionDeEntidades.FijarId(aporte, aporteId);
            ReflexionDeEntidades.Fijar(aporte, "ProgramaId", programaId);
            ReflexionDeEntidades.Fijar(aporte, "RegistradoPor", contexto.Identidades.CoordinadorId);
        }

        Exigir(programa.GuardarConfiguracion(CrearConfiguracion(m, contexto), contexto.Identidades.CoordinadorId, ahora),
            "guardar configuración del programa");
        Exigir(programa.EnviarAAprobacion(contexto.Identidades.CoordinadorId, ahora), "enviar programa a aprobación");
        if (!pendienteAprobacion) Exigir(programa.Aprobar(contexto.Identidades.DireccionId, programa.VersionDeRevision,
            "Programa aprobado para demostración.", ahora), "aprobar programa");
        return programa;
    }

    private static Cobertura CrearCobertura(CoberturaManifiesto cobertura) =>
        cobertura.Tipo.Trim().ToLowerInvariant() switch
        {
            "total" => Cobertura.Total(),
            "parcial" => Valor(Cobertura.Parcial(cobertura.Porcentaje
                ?? throw new InvalidOperationException("La cobertura parcial exige porcentaje.")), "cobertura parcial"),
            "montofijo" => Valor(Cobertura.MontoFijo(Valor(Dinero.Crear(cobertura.Monto
                ?? throw new InvalidOperationException("La cobertura de monto fijo exige monto.")), "monto fijo")),
                "cobertura de monto fijo"),
            _ => throw new InvalidOperationException($"Tipo de cobertura desconocido: {cobertura.Tipo}.")
        };

    private static ConfiguracionDelPrograma CrearConfiguracion(ManifiestoAreas123 m, ContextoAreas123 contexto)
    {
        var c = m.Configuracion;
        var universidad = Valor(UniversidadElegible.Crear(Ids.UniversidadId, [Ids.CarreraId]), "universidad elegible");
        var condicion = Valor(CondicionDePermanencia.Crear(
            "Promedio mínimo", TipoDeDato.Numero, c.PromedioMinimo, null, true,
            Consecuencia.LlamadoDeAtencion, esPromedioMinimo: true), "condición de permanencia");
        var renovacion = Valor(ReglasDeRenovacion.Crear(
            c.Renovacion.PromedioMinimo, c.Renovacion.VentanaDeSolicitudEnDias,
            c.Renovacion.ExcepcionAConclusionAutomatica), "reglas de renovación");
        var plazos = Valor(PlazosDelPrograma.Crear(
            c.Plazos.DiasParaResponderOferta,
            c.Plazos.DiasParaEntregarCompromiso,
            c.Plazos.DuracionMaximaDePausaEnDias,
            c.Plazos.DiasParaReporteAcademico,
            c.Plazos.DiasDeAntelacionDeRecordatorios), "plazos del programa");
        var borrador = new BorradorDeConfiguracion([universidad], [condicion], renovacion, plazos, c.TextoDelCompromiso);
        return Valor(ConfiguracionDelPrograma.Crear(borrador, m.Programa.ExigeCompromiso), "configuración del programa");
    }

    private static async Task AsegurarOfertaAsync(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ContextoAreas123 contexto,
        DatosDeOferta datos,
        Guid ofertaId,
        Guid reservaId,
        bool aceptada,
        Guid? becaId,
        Guid? becarioId,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        if (await db.Ofertas.AnyAsync(o => o.Id == ofertaId, ct)) return;

        var m = contexto.Manifiesto;
        var tipoCobertura = Enum.Parse<TipoCobertura>(m.Programa.Cobertura.Tipo, ignoreCase: true);
        var costo = m.Universidad.Carreras.Count > 0 ? m.Universidad.Carreras[0].Costo : (decimal?)null;
        var oferta = Valor(OfertaDeBeca.Emitir(
            ofertaId,
            datos,
            tipoCobertura,
            costo,
            Valor(Dinero.Crear(m.Oferta.MontoPorPeriodo), "monto por periodo"),
            m.Oferta.DuracionEnPeriodos,
            m.Oferta.Condiciones,
            m.Programa.ExigeCompromiso,
            m.Oferta.DiasParaResponder,
            Valor(ReferenciaDeArchivo.Crear(m.Oferta.CartaRuta, ReferenciaDeArchivo.TipoPdf,
                m.Oferta.CartaTamanoEnBytes), "carta de la oferta"),
            reservaId,
            ahora), "emitir oferta");

        if (aceptada)
        {
            Exigir(oferta.Aceptar(
                datos.PostulanteId,
                VerificacionDeDobleBeneficio.Permitida,
                becaId ?? throw new InvalidOperationException("La oferta aceptada requiere beca."),
                becarioId ?? throw new InvalidOperationException("La oferta aceptada requiere becario."),
                ahora), "aceptar oferta");
        }

        db.Ofertas.Add(oferta);
    }

    private static async Task AsegurarBecarioAsync(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ContextoAreas123 contexto, CandidatoManifiesto candidato, DateTimeOffset ahora, CancellationToken ct)
    {
        if (await db.Becarios.AnyAsync(b => b.Id == Ids.BecarioId, ct)) return;

        var m = contexto.Manifiesto;
        var becario = Valor(Becario.Habilitar(
            Identificadores.Id(candidato.NumeroReservado),
            contexto.Identidades.BecarioCuentaId,
            m.BecaActiva.IdentificacionBecario,
            Ids.OfertaAceptadaId,
            ahora,
            m.BecaActiva.NombreBecario), "habilitar becario");
        ReflexionDeEntidades.FijarId(becario, Ids.BecarioId);
        db.Becarios.Add(becario);
    }

    private static async Task AsegurarCompromisoAsync(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ContextoAreas123 contexto, DateTimeOffset ahora, CancellationToken ct)
    {
        if (await db.Compromisos.AnyAsync(c => c.Id == Ids.CompromisoId, ct)) return;

        var m = contexto.Manifiesto;
        var compromiso = Valor(CompromisoDelBecario.Requerir(
            Ids.BecaId,
            Ids.BecarioId,
            Ids.OfertaAceptadaId,
            contexto.ProgramaId,
            contexto.Identidades.CoordinadorId,
            m.Configuracion.TextoDelCompromiso,
            m.Configuracion.Plazos.DiasParaEntregarCompromiso,
            ahora), "requerir compromiso");
        ReflexionDeEntidades.FijarId(compromiso, Ids.CompromisoId);
        Exigir(compromiso.Cargar(
            Ids.BecarioId,
            Valor(ArchivoFirmado.Crear(m.BecaActiva.CompromisoArchivoRuta, "application/pdf",
                m.BecaActiva.CompromisoArchivoTamanoEnBytes), "archivo del compromiso"),
            ahora), "cargar compromiso");
        ReflexionDeEntidades.FijarId(compromiso.Versiones.Single(), Ids.VersionCompromisoId);
        db.Compromisos.Add(compromiso);
    }

    private static async Task AsegurarEstadoBecaAsync(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ContextoAreas123 contexto, CandidatoManifiesto candidato, DateTimeOffset ahora, CancellationToken ct)
    {
        if (!await db.EstadosDeBeca.AnyAsync(e => e.BecaId == Ids.BecaId, ct))
        {
            db.EstadosDeBeca.Add(new EstadoDeBeca
            {
                BecaId = Ids.BecaId,
                Estado = "Activa",
                ActualizadoEn = ahora
            });
        }

        if (!await db.HistorialBecas.AnyAsync(h => h.BecaId == Ids.BecaId, ct))
        {
            var m = contexto.Manifiesto;
            db.HistorialBecas.Add(new HistorialBecaFila
            {
                BecaId = Ids.BecaId,
                PostulanteId = Identificadores.Id(candidato.NumeroReservado),
                Identificacion = m.BecaActiva.IdentificacionBecario,
                ProgramaId = contexto.ProgramaId,
                PeriodoAcademicoId = contexto.PeriodoActual.Id,
                Cobertura = m.Programa.Cobertura.Tipo,
                EsCompleta = string.Equals(m.Programa.Cobertura.Tipo, "Total", StringComparison.OrdinalIgnoreCase),
                Estado = "Activa",
                MontoPorPeriodo = m.Oferta.MontoPorPeriodo,
                Motivo = null,
                OtorgadaEn = ahora,
                ActualizadaEn = ahora
            });
        }
    }

    private static T Valor<T>(Result<T> resultado, string accion) =>
        resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException($"{accion}: {resultado.Error.Codigo} - {resultado.Error.Descripcion}");

    private static void Exigir(Result resultado, string accion)
    {
        if (resultado.EsFallo)
            throw new InvalidOperationException($"{accion}: {resultado.Error.Codigo} - {resultado.Error.Descripcion}");
    }
}
