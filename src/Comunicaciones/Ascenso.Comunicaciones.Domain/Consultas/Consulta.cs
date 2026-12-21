using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Consultas;

// Consultas a la Fundación (HU-65 y HU-66; docs/ddd/area-6/08-agregado-consulta.md).

public enum EstadoDeConsulta
{
    Abierta,
    Respondida,
    Cerrada
}

public enum TipoDeExpediente
{
    Postulacion,
    Beca
}

public enum TipoDeSolicitante
{
    Postulante,
    Becario
}

/// <summary>Quién pregunta: su cuenta, si es postulante o becario y su id de persona (el postulanteId de las otras áreas).</summary>
public sealed record Solicitante(UsuarioId CuentaId, TipoDeSolicitante Tipo, Guid PersonaId, Guid? BecarioId);

/// <summary>La postulación o beca del propio solicitante a la que queda ligada la consulta (RF-32, I-C1).</summary>
public sealed record ReferenciaDeExpediente(TipoDeExpediente Tipo, Guid Id, Guid ProgramaId);

/// <summary>Archivo adjunto de un mensaje (PDF, JPG o PNG, RD-01). El contenido se guarda aparte.</summary>
public sealed record AdjuntoDeMensaje(Guid Id, string Nombre, string TipoDeContenido)
{
    public const int LongitudMaximaDelNombre = 200;

    private static readonly Dictionary<string, (string Tipo, byte[] Firma)> Permitidos = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = ("application/pdf", "%PDF"u8.ToArray()),
        [".png"] = ("image/png", new byte[] { 0x89, 0x50, 0x4E, 0x47 }),
        [".jpg"] = ("image/jpeg", new byte[] { 0xFF, 0xD8, 0xFF }),
        [".jpeg"] = ("image/jpeg", new byte[] { 0xFF, 0xD8, 0xFF })
    };

    /// <summary>Solo PDF, JPG o PNG, comprobado por la extensión y por los primeros bytes; tamaño hasta el máximo.</summary>
    public static Result<AdjuntoDeMensaje> Crear(string? nombre, byte[] contenido, long tamanoMaximo)
    {
        if (string.IsNullOrWhiteSpace(nombre) || contenido.Length == 0) return ConsultasErrors.AdjuntoInvalido;
        if (contenido.Length > tamanoMaximo) return ConsultasErrors.AdjuntoMuyGrande;
        var limpio = Path.GetFileName(nombre.Trim());
        if (!Permitidos.TryGetValue(Path.GetExtension(limpio), out var permitido) || !contenido.AsSpan().StartsWith(permitido.Firma))
            return ConsultasErrors.AdjuntoInvalido;
        if (limpio.Length > LongitudMaximaDelNombre) limpio = limpio[^LongitudMaximaDelNombre..];
        return new AdjuntoDeMensaje(Guid.NewGuid(), limpio, permitido.Tipo);
    }
}

/// <summary>Un mensaje de la conversación, del solicitante o del personal de la Fundación.</summary>
public sealed class MensajeDeConsulta
{
    public const int LongitudMaxima = 4000;
    public const string AutorSolicitante = "Solicitante";

    private MensajeDeConsulta() { } // EF Core

    internal MensajeDeConsulta(UsuarioId autor, string rolDelAutor, string texto, AdjuntoDeMensaje? adjunto, Guid? idCliente, DateTimeOffset ahora)
    {
        Id = Guid.NewGuid();
        AutorId = autor.Valor;
        RolDelAutor = rolDelAutor;
        Texto = texto;
        AdjuntoId = adjunto?.Id;
        NombreDelAdjunto = adjunto?.Nombre;
        TipoDelAdjunto = adjunto?.TipoDeContenido;
        IdCliente = idCliente;
        EnviadoEn = ahora;
    }

    public Guid Id { get; private set; }
    public Guid AutorId { get; private set; }

    /// <summary>"Solicitante" o el rol del personal (Coordinador, AdministradorFinanciero).</summary>
    public string RolDelAutor { get; private set; } = string.Empty;
    public string Texto { get; private set; } = string.Empty;
    public Guid? AdjuntoId { get; private set; }
    public string? NombreDelAdjunto { get; private set; }
    public string? TipoDelAdjunto { get; private set; }

    /// <summary>Generado por el navegador: reenviar el mismo mensaje tras una reconexión no lo duplica (I-C5).</summary>
    public Guid? IdCliente { get; private set; }
    public DateTimeOffset EnviadoEn { get; private set; }

    public bool EsDelSolicitante => RolDelAutor == AutorSolicitante;

    /// <summary>Sin mensajes vacíos ni de solo espacios (I-C3).</summary>
    internal static Result<string> Validar(string? texto)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        if (limpio.Length == 0) return ConsultasErrors.MensajeVacio;
        if (limpio.Length > LongitudMaxima) return ConsultasErrors.MensajeMuyLargo;
        return limpio;
    }
}

public sealed class Consulta : RaizDeAgregado
{
    public const int LongitudMinimaDelAsunto = 3;
    public const int LongitudMaximaDelAsunto = 120;
    public const string RolAdministradorFinanciero = "AdministradorFinanciero";

    private readonly List<MensajeDeConsulta> _mensajes = new();

    private Consulta() { } // EF Core

    public Guid Id { get; private set; }
    public UsuarioId SolicitanteId { get; private set; }
    public TipoDeSolicitante TipoDeSolicitante { get; private set; }
    public Guid PersonaId { get; private set; }
    public Guid? BecarioId { get; private set; }
    public TipoDeExpediente TipoDeExpediente { get; private set; }
    public Guid ExpedienteId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public string Asunto { get; private set; } = string.Empty;
    public EstadoDeConsulta Estado { get; private set; }

    /// <summary>Rol al que el Coordinador la derivó (HU-66 FA-3); sigue ligada al mismo expediente.</summary>
    public string? DerivadaA { get; private set; }
    public DateTimeOffset CreadaEn { get; private set; }

    /// <summary>Desde cuándo espera respuesta: al abrirse o al reabrirse. Mide la "consulta sin respuesta".</summary>
    public DateTimeOffset EsperandoDesde { get; private set; }

    /// <summary>Ya se avisó que está sin respuesta desde la última apertura (un solo aviso por apertura).</summary>
    public bool AvisoSinRespuestaEnviado { get; private set; }
    public DateTimeOffset UltimoMensajeEn { get; private set; }
    public DateTimeOffset? CerradaEn { get; private set; }

    public IReadOnlyList<MensajeDeConsulta> Mensajes => _mensajes;

    public Solicitante Solicitante => new(SolicitanteId, TipoDeSolicitante, PersonaId, BecarioId);
    public ReferenciaDeExpediente Expediente => new(TipoDeExpediente, ExpedienteId, ProgramaId);

    /// <summary>Abre la consulta con su primer mensaje (fábrica). La pertenencia del expediente se verifica antes (I-C1).</summary>
    public static Result<Consulta> Abrir(Solicitante solicitante, ReferenciaDeExpediente expediente, string? asunto, string? texto,
        AdjuntoDeMensaje? adjunto, Guid? idCliente, DateTimeOffset ahora)
    {
        var limpio = asunto?.Trim() ?? string.Empty;
        if (limpio.Length is < LongitudMinimaDelAsunto or > LongitudMaximaDelAsunto) return ConsultasErrors.AsuntoInvalido;
        var mensaje = MensajeDeConsulta.Validar(texto);
        if (mensaje.EsFallo) return mensaje.Error;

        var consulta = new Consulta
        {
            Id = Guid.NewGuid(),
            SolicitanteId = solicitante.CuentaId,
            TipoDeSolicitante = solicitante.Tipo,
            PersonaId = solicitante.PersonaId,
            BecarioId = solicitante.BecarioId,
            TipoDeExpediente = expediente.Tipo,
            ExpedienteId = expediente.Id,
            ProgramaId = expediente.ProgramaId,
            Asunto = limpio,
            Estado = EstadoDeConsulta.Abierta,
            CreadaEn = ahora,
            EsperandoDesde = ahora,
            UltimoMensajeEn = ahora
        };
        var primero = new MensajeDeConsulta(solicitante.CuentaId, MensajeDeConsulta.AutorSolicitante, mensaje.Valor, adjunto, idCliente, ahora);
        consulta._mensajes.Add(primero);
        consulta.Registrar(new ConsultaAbierta(consulta.Id, solicitante.CuentaId.Valor, expediente.Tipo.ToString(), expediente.Id,
            expediente.ProgramaId, primero.Id, ahora));
        return consulta;
    }

    /// <summary>
    /// El solicitante escribe. Si estaba Respondida vuelve a Abierta (FA-1); si está Cerrada no se puede (I-C2). Un mensaje
    /// con el mismo idCliente ya recibido se devuelve sin agregarlo de nuevo (I-C5).
    /// </summary>
    public Result<MensajeDeConsulta> EscribirComoSolicitante(UsuarioId autor, string? texto, AdjuntoDeMensaje? adjunto, Guid? idCliente,
        DateTimeOffset ahora)
    {
        if (autor != SolicitanteId) return Error.AccesoDenegado;
        if (idCliente is { } id && _mensajes.FirstOrDefault(m => m.IdCliente == id) is { } repetido) return repetido;
        if (Estado == EstadoDeConsulta.Cerrada) return ConsultasErrors.Cerrada;
        var limpio = MensajeDeConsulta.Validar(texto);
        if (limpio.EsFallo) return limpio.Error;

        var mensaje = new MensajeDeConsulta(autor, MensajeDeConsulta.AutorSolicitante, limpio.Valor, adjunto, idCliente, ahora);
        _mensajes.Add(mensaje);
        UltimoMensajeEn = ahora;
        Registrar(new MensajeDeConsultaEnviado(Id, mensaje.Id, autor.Valor, false, ProgramaId, ahora));
        if (Estado == EstadoDeConsulta.Respondida)
        {
            Estado = EstadoDeConsulta.Abierta;
            EsperandoDesde = ahora;
            AvisoSinRespuestaEnviado = false;
            Registrar(new ConsultaReabierta(Id, ProgramaId, ahora));
        }
        return mensaje;
    }

    /// <summary>Responde el personal autorizado (I-C4, lo verifica la aplicación): la consulta queda Respondida.</summary>
    public Result<MensajeDeConsulta> Responder(UsuarioId autor, string rolDelAutor, string? texto, AdjuntoDeMensaje? adjunto, Guid? idCliente,
        DateTimeOffset ahora)
    {
        if (idCliente is { } id && _mensajes.FirstOrDefault(m => m.IdCliente == id) is { } repetido) return repetido;
        if (Estado == EstadoDeConsulta.Cerrada) return ConsultasErrors.Cerrada;
        var limpio = MensajeDeConsulta.Validar(texto);
        if (limpio.EsFallo) return limpio.Error;

        var mensaje = new MensajeDeConsulta(autor, rolDelAutor, limpio.Valor, adjunto, idCliente, ahora);
        _mensajes.Add(mensaje);
        UltimoMensajeEn = ahora;
        Estado = EstadoDeConsulta.Respondida;
        Registrar(new MensajeDeConsultaEnviado(Id, mensaje.Id, autor.Valor, true, ProgramaId, ahora));
        Registrar(new ConsultaRespondida(Id, mensaje.Id, autor.Valor, rolDelAutor, SolicitanteId.Valor, ProgramaId, ahora));
        return mensaje;
    }

    /// <summary>El Coordinador la deriva al Administrador financiero (HU-66 FA-3).</summary>
    public Result Derivar(string rol, UsuarioId por, DateTimeOffset ahora)
    {
        if (rol != RolAdministradorFinanciero) return ConsultasErrors.DerivacionInvalida;
        if (Estado == EstadoDeConsulta.Cerrada) return ConsultasErrors.Cerrada;
        if (DerivadaA == rol) return Result.Exito();
        DerivadaA = rol;
        Registrar(new ConsultaDerivada(Id, rol, por.Valor, ProgramaId, ahora));
        return Result.Exito();
    }

    /// <summary>El solicitante o el personal la marca como resuelta (FA-2, CA-66.2).</summary>
    public Result Cerrar(UsuarioId por, bool porElSolicitante, DateTimeOffset ahora)
    {
        if (porElSolicitante && por != SolicitanteId) return Error.AccesoDenegado;
        if (Estado == EstadoDeConsulta.Cerrada) return ConsultasErrors.Cerrada;
        Estado = EstadoDeConsulta.Cerrada;
        CerradaEn = ahora;
        Registrar(new ConsultaCerrada(Id, por.Valor, porElSolicitante, ProgramaId, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// Abierta por más días hábiles que el límite: se resalta y se avisa una sola vez por apertura (HU-66 FA-1).
    /// Devuelve true si avisó.
    /// </summary>
    public bool DetectarSinRespuesta(int diasHabilesTranscurridos, int limite, DateTimeOffset ahora)
    {
        if (Estado != EstadoDeConsulta.Abierta || AvisoSinRespuestaEnviado || diasHabilesTranscurridos <= limite) return false;
        AvisoSinRespuestaEnviado = true;
        Registrar(new ConsultaSinRespuestaDetectada(Id, ProgramaId, diasHabilesTranscurridos, ahora));
        return true;
    }
}

/// <summary>Días hábiles (lunes a viernes, sin feriados configurados) entre dos momentos en hora de la Fundación.</summary>
public static class CalendarioHabil
{
    public const int DiasSinRespuestaPorDefecto = 2;

    /// <summary>Cuenta cada día hábil d posterior al inicio en que, a la misma hora del inicio, ya se llegó a <paramref name="hasta"/>.</summary>
    public static int DiasHabilesEntre(DateTime desde, DateTime hasta, IReadOnlySet<DateOnly>? feriados = null)
    {
        var dias = 0;
        for (var dia = desde.Date.AddDays(1); dia <= hasta.Date; dia = dia.AddDays(1))
            if (dia.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
                && (feriados is null || !feriados.Contains(DateOnly.FromDateTime(dia)))
                && dia + desde.TimeOfDay <= hasta)
                dias++;
        return dias;
    }
}

public static class ConsultasErrors
{
    public static readonly Error NoEncontrada = new("Consulta.NoEncontrado", "La consulta no existe o no tiene acceso a ella.");
    public static readonly Error ExpedienteNoEncontrado = new("Consulta.ExpedienteNoEncontrado",
        "No encontramos esa postulación o beca entre las suyas.");
    public static readonly Error Cerrada = new("Consulta.Cerrada",
        "La consulta está cerrada y no admite mensajes. Puede abrir una nueva consulta sobre el mismo expediente.");
    public static readonly Error AsuntoInvalido = new("Validacion.AsuntoDeConsulta", "El asunto debe tener entre 3 y 120 caracteres.");
    public static readonly Error MensajeVacio = new("Validacion.MensajeVacio", "Escriba un mensaje antes de enviarlo.");
    public static readonly Error MensajeMuyLargo = new("Validacion.MensajeMuyLargo", "El mensaje no puede pasar de 4.000 caracteres.");
    public static readonly Error AdjuntoInvalido = new("Validacion.AdjuntoDeConsulta", "Solo se pueden adjuntar archivos PDF, JPG o PNG.");
    public static readonly Error AdjuntoMuyGrande = new("Validacion.AdjuntoMuyGrande", "El adjunto supera el tamaño máximo permitido.");
    public static readonly Error DerivacionInvalida = new("Validacion.Derivacion", "Solo se puede derivar al Administrador financiero.");
    public static readonly Error TipoDeExpedienteInvalido = new("Validacion.TipoDeExpediente", "El expediente debe ser una postulación o una beca.");
}

// Eventos sin el texto de los mensajes: la conversación se queda en la consulta, no en la bitácora ni en el outbox.

public sealed record ConsultaAbierta(Guid ConsultaId, Guid SolicitanteId, string TipoDeExpediente, Guid ExpedienteId, Guid ProgramaId,
    Guid MensajeId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record MensajeDeConsultaEnviado(Guid ConsultaId, Guid MensajeId, Guid AutorId, bool DeLaFundacion, Guid ProgramaId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record ConsultaReabierta(Guid ConsultaId, Guid ProgramaId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record ConsultaRespondida(Guid ConsultaId, Guid MensajeId, Guid RespondidaPor, string Rol, Guid SolicitanteId, Guid ProgramaId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record ConsultaDerivada(Guid ConsultaId, string Rol, Guid DerivadaPor, Guid ProgramaId, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

public sealed record ConsultaCerrada(Guid ConsultaId, Guid CerradaPor, bool PorElSolicitante, Guid ProgramaId, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

public sealed record ConsultaSinRespuestaDetectada(Guid ConsultaId, Guid ProgramaId, int DiasHabiles, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);
