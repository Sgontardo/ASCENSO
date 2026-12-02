using System.Globalization;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Domain.Postulaciones;

public enum EstadoPostulacion
{
    EnPreparacion, SinEfecto, Recibida, EnVerificacion, EnEvaluacion, NoElegible, Otorgada, Rechazada, Retirada
}

public static class TransicionesDePostulacion
{
    public static bool Permite(EstadoPostulacion anterior, EstadoPostulacion siguiente) => (anterior, siguiente) switch
    {
        (EstadoPostulacion.EnPreparacion, EstadoPostulacion.Recibida or EstadoPostulacion.SinEfecto) => true,
        (EstadoPostulacion.Recibida, EstadoPostulacion.EnVerificacion or EstadoPostulacion.Retirada) => true,
        (EstadoPostulacion.EnVerificacion, EstadoPostulacion.EnEvaluacion or EstadoPostulacion.NoElegible or EstadoPostulacion.Retirada) => true,
        (EstadoPostulacion.NoElegible, EstadoPostulacion.EnEvaluacion or EstadoPostulacion.EnVerificacion) => true,
        (EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Otorgada or EstadoPostulacion.Rechazada) => true,
        _ => false
    };
}

public sealed record NumeroPostulacion
{
    public string Valor { get; }
    private NumeroPostulacion(string valor) => Valor = valor;

    public static NumeroPostulacion Crear(int anio, int secuencia)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(secuencia, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(secuencia, 999999);
        return new NumeroPostulacion(FormattableString.Invariant($"POS-{anio:D4}-{secuencia:D6}"));
    }
}

public sealed record CopiaPerfil(string TipoIdentificacion, string NumeroIdentificacion, string Correo, string Telefono,
    string Direccion, Guid UniversidadId, Guid CarreraId, string PeriodoAcademico, string CondicionAcademica,
    decimal IngresoFamiliar, int Integrantes)
{
    public static CopiaPerfil Desde(Postulante perfil) => new(perfil.Identificacion.Tipo.ToString(),
        perfil.Identificacion.NumeroNormalizado, perfil.Contacto.Correo, perfil.Contacto.Telefono, perfil.Contacto.Direccion,
        perfil.Academicos.UniversidadId.Valor, perfil.Academicos.CarreraId.Valor, perfil.Academicos.PeriodoAcademico,
        perfil.Academicos.CondicionAcademica.ToString(), perfil.Socioeconomicos.IngresoFamiliar, perfil.Socioeconomicos.Integrantes);
}

public sealed record DocumentoPostulacion(Guid Id, string Tipo, bool Obligatorio, bool Cargado);
public sealed record CambioDeEstado(EstadoPostulacion Anterior, EstadoPostulacion Nuevo, DateTimeOffset Fecha, string Actor);
public sealed record PostulacionRetirada(Guid PostulacionId, Guid PostulanteId, Guid ProgramaId, Guid CicloId,
    EstadoPostulacion EstadoPrevio, string? Motivo, bool AvisarCoordinador, DateTimeOffset OcurridoEn);

public sealed class Postulacion
{
    public Guid Id { get; private init; }
    public Guid PostulanteId { get; private init; }
    public Guid CicloId { get; private init; }
    public Guid ProgramaId { get; private init; }
    public Guid? BecaAcumuladaId { get; private init; }
    public IReadOnlyList<DocumentoPostulacion> Documentos { get; private init; } = [];
    public EstadoPostulacion Estado { get; private set; }
    public string? Numero { get; private set; }
    public DateTimeOffset? RecibidaEn { get; private set; }
    public CopiaPerfil? Copia { get; private set; }
    public CambioDeEstado? UltimoCambio { get; private set; }
    public MotivoNoElegible? MotivoNoElegible { get; private set; }
    public DateTimeOffset? FechaLimitePropia { get; private set; }
    public Guid? OfertaId { get; private set; }
    public const string ActorDeCierre = "Sistema";

    private Postulacion() { }

    public static Result<Postulacion> Iniciar(Postulante perfil, CicloPostulacion ciclo, Guid? becaAcumuladaId, DateTimeOffset ahora)
    {
        var validacion = ValidarAcceso(perfil, ciclo, ahora);
        if (validacion.EsFallido) return validacion.Error;

        return new Postulacion
        {
            Id = Guid.NewGuid(), PostulanteId = perfil.Id.Valor, CicloId = ciclo.Id, ProgramaId = ciclo.ProgramaId,
            BecaAcumuladaId = becaAcumuladaId, Estado = EstadoPostulacion.EnPreparacion,
            Documentos = ciclo.Documentos.Select(d => new DocumentoPostulacion(Guid.NewGuid(), d.TipoDocumento,
                d.Obligatorio, false)).ToArray()
        };
    }

    public Result ValidarEnvio(Postulante perfil, CicloPostulacion ciclo, DateTimeOffset ahora)
    {
        if (Estado == EstadoPostulacion.Recibida)
            return Result.Fallo(Error.ReglaDeNegocio("Postulacion.YaRecibida", "La postulación ya fue recibida."));
        if (!TransicionesDePostulacion.Permite(Estado, EstadoPostulacion.Recibida))
            return Result.Fallo(Error.ReglaDeNegocio("Postulacion.TransicionNoPermitida", "La postulación no está en preparación."));
        var validacion = ValidarAcceso(perfil, ciclo, ahora);
        if (validacion.EsFallido) return validacion;

        var completitud = PoliticaCompletitudDocumental.Evaluar(Documentos.Where(d => d.Obligatorio)
            .Select(d => new EstadoDeObligatorio(d.Tipo, d.Cargado ? EstadoDocumento.Cargado : null)));
        return completitud.Motivo is null ? Result.Exito() : Result.Fallo(new Error("Postulacion.FaltanObligatorios",
            "Carga los documentos obligatorios antes de enviar la postulación.", Detalles:
            new Dictionary<string, string[]> { ["documentosFaltantes"] = completitud.Motivo.Documentos.ToArray() }));
    }

    public Result Enviar(Postulante perfil, CicloPostulacion ciclo, NumeroPostulacion numero, DateTimeOffset ahora)
    {
        var validacion = ValidarEnvio(perfil, ciclo, ahora);
        if (validacion.EsFallido) return validacion;

        UltimoCambio = new CambioDeEstado(Estado, EstadoPostulacion.Recibida, ahora, perfil.CuentaId.Valor);
        Estado = EstadoPostulacion.Recibida;
        Numero = numero.Valor;
        RecibidaEn = ahora;
        Copia = CopiaPerfil.Desde(perfil);
        return Result.Exito();
    }

    public static Result ValidarAcceso(Postulante perfil, CicloPostulacion ciclo, DateTimeOffset ahora)
    {
        var ventana = ValidarVentana(ciclo.Estado, ciclo.Ventana.Apertura, ciclo.Ventana.Cierre, ahora);
        if (ventana.EsFallido) return ventana;
        if (IndicadorDeElegibilidad.Calcular(ciclo.Elegibilidad, perfil.Academicos.UniversidadId.Valor,
            perfil.Academicos.CarreraId.Valor) != ResultadoDeElegibilidad.Elegible)
        {
            return Result.Fallo(Error.ReglaDeNegocio("Postulacion.NoElegible", "Tu carrera no es elegible en este programa."));
        }
        return Result.Exito();
    }

    public static Result ValidarVentana(EstadoCiclo estado, DateTimeOffset apertura, DateTimeOffset cierre, DateTimeOffset ahora)
    {
        if (estado == EstadoCiclo.Cerrado || ahora < apertura || ahora >= cierre)
        {
            var (mensaje, campo, fecha) = ahora < apertura && estado != EstadoCiclo.Cerrado
                ? ("El ciclo abre el", "apertura", apertura)
                : ("El ciclo cerró el", "cierre", cierre);
            var local = TimeZoneInfo.ConvertTime(fecha, HoraDeLaFundacion);
            return Result.Fallo(new Error("Postulacion.FueraDeVentana",
                $"{mensaje} {local.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)} (hora de Caracas).",
                Detalles: new Dictionary<string, string[]> { [campo] = [fecha.ToString("O")] }));
        }
        return Result.Exito();
    }

    public bool PasarAVerificacion(EstadoCiclo estadoCiclo, DateTimeOffset ahora) =>
        AplicarCierre(estadoCiclo, EstadoPostulacion.Recibida, EstadoPostulacion.EnVerificacion, ahora);

    public bool DejarSinEfecto(EstadoCiclo estadoCiclo, DateTimeOffset ahora) =>
        AplicarCierre(estadoCiclo, EstadoPostulacion.EnPreparacion, EstadoPostulacion.SinEfecto, ahora);

    public bool ResolverCompletitud(ResultadoDeCompletitud resultado, DateTimeOffset limite, DateTimeOffset ahora)
    {
        if (Estado != EstadoPostulacion.EnVerificacion || ahora < limite) return false;
        var nuevo = resultado.Motivo is null ? EstadoPostulacion.EnEvaluacion : EstadoPostulacion.NoElegible;
        UltimoCambio = new CambioDeEstado(Estado, nuevo, ahora, ActorDeCierre);
        Estado = nuevo;
        MotivoNoElegible = resultado.Motivo;
        return true;
    }

    public Result<string> AnularNoElegible(string? justificacion, DestinoDeAnulacion destino, DateTimeOffset? fechaLimite,
        Guid coordinador, bool rankingEmitido, DateTimeOffset ahora)
    {
        if (Estado != EstadoPostulacion.NoElegible) return PoliticaAnulacionNoElegible.NoEsNoElegible;
        if (rankingEmitido) return PoliticaAnulacionNoElegible.RankingEmitido;
        var validacion = PoliticaAnulacionNoElegible.Validar(justificacion, destino, fechaLimite, ahora);
        if (validacion.EsFallido) return validacion;
        var reabrir = destino == DestinoDeAnulacion.Reabrir;
        var nuevo = reabrir ? EstadoPostulacion.EnVerificacion : EstadoPostulacion.EnEvaluacion;
        UltimoCambio = new(Estado, nuevo, ahora, coordinador.ToString());
        Estado = nuevo;
        FechaLimitePropia = reabrir ? fechaLimite!.Value.ToUniversalTime() : null;
        MotivoNoElegible = null;
        return validacion;
    }

    public bool Rechazar(DateTimeOffset ocurridoEn) => AplicarResultado(EstadoPostulacion.Rechazada, ocurridoEn);

    public Result<PostulacionRetirada> Retirar(string? motivo, string actor, DateTimeOffset ahora)
    {
        if (!TransicionesDePostulacion.Permite(Estado, EstadoPostulacion.Retirada))
        {
            var mensaje = Estado switch
            {
                EstadoPostulacion.EnEvaluacion or EstadoPostulacion.Otorgada or EstadoPostulacion.Rechazada =>
                    "La evaluación ya comenzó y la postulación no se puede retirar.",
                EstadoPostulacion.EnPreparacion => "El borrador quedará sin efecto al cerrar el ciclo si no lo envías.",
                _ => $"El estado {EstadoVisibleDePostulacion.Nombre(Estado)} no admite retiro."
            };
            return Error.ReglaDeNegocio("Postulacion.RetiroNoPermitido", mensaje);
        }

        var texto = motivo?.Trim();
        if (texto is { Length: > 500 })
            return Error.Validacion("Postulacion.MotivoRetiroDemasiadoLargo", "El motivo del retiro admite hasta 500 caracteres.");

        var anterior = Estado;
        Estado = EstadoPostulacion.Retirada;
        UltimoCambio = new(anterior, Estado, ahora.ToUniversalTime(), actor);
        return new PostulacionRetirada(Id, PostulanteId, ProgramaId, CicloId, anterior,
            string.IsNullOrEmpty(texto) ? null : texto, anterior == EstadoPostulacion.EnVerificacion, UltimoCambio.Fecha);
    }

    public bool Otorgar(Guid ofertaId, DateTimeOffset ocurridoEn)
    {
        if (ofertaId == Guid.Empty || !AplicarResultado(EstadoPostulacion.Otorgada, ocurridoEn)) return false;
        OfertaId = ofertaId;
        return true;
    }

    private bool AplicarResultado(EstadoPostulacion destino, DateTimeOffset ocurridoEn)
    {
        if (Estado != EstadoPostulacion.EnEvaluacion) return false;
        UltimoCambio = new(Estado, destino, ocurridoEn.ToUniversalTime(), ActorDeCierre);
        Estado = destino;
        return true;
    }

    private bool AplicarCierre(EstadoCiclo estadoCiclo, EstadoPostulacion origen, EstadoPostulacion destino,
        DateTimeOffset ahora)
    {
        if (estadoCiclo != EstadoCiclo.Cerrado || Estado != origen || !TransicionesDePostulacion.Permite(Estado, destino))
            return false;
        UltimoCambio = new CambioDeEstado(Estado, destino, ahora, ActorDeCierre);
        Estado = destino;
        return true;
    }

    public static TimeZoneInfo HoraDeLaFundacion { get; } = TimeZoneInfo.FindSystemTimeZoneById("America/Caracas");

    internal static Postulacion Restaurar(Guid id, Guid postulanteId, Guid cicloId, Guid programaId,
        Guid? becaAcumuladaId, EstadoPostulacion estado, string? numero, DateTimeOffset? recibidaEn,
        IReadOnlyList<DocumentoPostulacion> documentos, MotivoNoElegible? motivoNoElegible = null,
        DateTimeOffset? fechaLimitePropia = null, Guid? ofertaId = null) => new()
        {
            Id = id, PostulanteId = postulanteId, CicloId = cicloId, ProgramaId = programaId,
            BecaAcumuladaId = becaAcumuladaId, Estado = estado, Numero = numero, RecibidaEn = recibidaEn,
            Documentos = documentos, MotivoNoElegible = motivoNoElegible, FechaLimitePropia = fechaLimitePropia, OfertaId = ofertaId
        };
}
