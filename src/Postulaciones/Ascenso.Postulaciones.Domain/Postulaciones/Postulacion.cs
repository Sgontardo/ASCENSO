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

        var faltantes = Documentos.Where(d => d.Obligatorio && !d.Cargado).Select(d => d.Tipo).ToArray();
        return faltantes.Length == 0 ? Result.Exito() : Result.Fallo(new Error("Postulacion.FaltanObligatorios",
            "Carga los documentos obligatorios antes de enviar la postulación.", Detalles:
            new Dictionary<string, string[]> { ["documentosFaltantes"] = faltantes }));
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
        if (ciclo.Estado == EstadoCiclo.Cerrado || !ciclo.AdmiteEnvio(ahora))
        {
            var (mensaje, campo, fecha) = ahora < ciclo.Ventana.Apertura && ciclo.Estado != EstadoCiclo.Cerrado
                ? ("El ciclo abre el", "apertura", ciclo.Ventana.Apertura)
                : ("El ciclo cerró el", "cierre", ciclo.Ventana.Cierre);
            var local = TimeZoneInfo.ConvertTime(fecha, HoraDeLaFundacion);
            return Result.Fallo(new Error("Postulacion.FueraDeVentana",
                $"{mensaje} {local.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)} (hora de Caracas).",
                Detalles: new Dictionary<string, string[]> { [campo] = [fecha.ToString("O")] }));
        }
        if (IndicadorDeElegibilidad.Calcular(ciclo.Elegibilidad, perfil.Academicos.UniversidadId.Valor,
            perfil.Academicos.CarreraId.Valor) != ResultadoDeElegibilidad.Elegible)
        {
            return Result.Fallo(Error.ReglaDeNegocio("Postulacion.NoElegible", "Tu carrera no es elegible en este programa."));
        }
        return Result.Exito();
    }

    public static TimeZoneInfo HoraDeLaFundacion { get; } = TimeZoneInfo.FindSystemTimeZoneById("America/Caracas");

    internal static Postulacion Restaurar(Guid id, Guid postulanteId, Guid cicloId, Guid programaId,
        Guid? becaAcumuladaId, EstadoPostulacion estado, string? numero, DateTimeOffset? recibidaEn,
        IReadOnlyList<DocumentoPostulacion> documentos) => new()
        {
            Id = id, PostulanteId = postulanteId, CicloId = cicloId, ProgramaId = programaId,
            BecaAcumuladaId = becaAcumuladaId, Estado = estado, Numero = numero, RecibidaEn = recibidaEn,
            Documentos = documentos
        };
}
