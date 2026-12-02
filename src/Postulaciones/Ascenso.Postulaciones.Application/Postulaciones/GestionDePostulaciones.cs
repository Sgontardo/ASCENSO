using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using MediatR;

namespace Ascenso.Postulaciones.Application.Postulaciones;

public interface IPostulacionesPersistencia
{
    Task<Guid?> BuscarVigenteAsync(Guid postulanteId, Guid cicloId, CancellationToken ct);
    Task<Postulacion?> ObtenerAsync(Guid id, Guid postulanteId, CancellationToken ct);
    Task<Result> AgregarAsync(Postulacion postulacion, CicloPostulacion ciclo, string actor, CancellationToken ct);
    Task<Result<PostulacionDto>> ConBloqueoAsync(Guid id, string cuentaId,
        Func<Postulacion?, Task<Result<PostulacionDto>>> ejecutar, CancellationToken ct);
    Task<int?> SiguienteNumeroAsync(int anio, CancellationToken ct);
    Task RegistrarRecepcionAsync(Postulacion postulacion, CicloPostulacion ciclo, CancellationToken ct);
}

public sealed record AvanceDocumental(int Cargados, int Total);
public sealed record PostulacionDto(Guid Id, Guid CicloId, Guid ProgramaId, string Estado, string EstadoVisible,
    string? Numero, DateTimeOffset? RecibidaEn, bool ConAcumulacion, Guid? BecaAcumuladaId,
    DateTimeOffset Cierre, bool AdmiteEnvio, AvanceDocumental Obligatorios, IReadOnlyList<DocumentoPostulacion> Documentos,
    MotivoNoElegible? MotivoNoElegible = null)
{
    internal static PostulacionDto Desde(Postulacion p, CicloPostulacion ciclo, DateTimeOffset ahora) =>
        new(p.Id, p.CicloId, p.ProgramaId, p.Estado.ToString(),
            p.Estado switch
            {
                EstadoPostulacion.EnPreparacion => "No enviada",
                EstadoPostulacion.SinEfecto => "Sin efecto",
                EstadoPostulacion.EnVerificacion => "En verificación",
                EstadoPostulacion.EnEvaluacion => "En evaluación",
                EstadoPostulacion.NoElegible => "No elegible",
                _ => p.Estado.ToString()
            }, p.Numero, p.RecibidaEn,
            p.BecaAcumuladaId != null, p.BecaAcumuladaId, ciclo.Ventana.Cierre, ciclo.Estado != EstadoCiclo.Cerrado && ciclo.AdmiteEnvio(ahora),
            new AvanceDocumental(p.Documentos.Count(d => d.Obligatorio && d.Cargado), p.Documentos.Count(d => d.Obligatorio)),
            p.Documentos, p.Estado == EstadoPostulacion.NoElegible ? p.MotivoNoElegible : null);
}

// El inicio confirma mientras sostiene el bloqueo compartido del ciclo.
public sealed record IniciarPostulacionCommand(Guid CicloId) : IRequest<Result<PostulacionDto>>;
public sealed record ObtenerMiPostulacionQuery(Guid Id) : IConsulta<PostulacionDto>;
// El envío guarda dentro de su propia transacción para mantener el bloqueo durante toda la operación.
public sealed record EnviarPostulacionCommand(Guid Id) : IRequest<Result<PostulacionDto>>;

public sealed class GestionDePostulaciones(IContextoDeUsuario usuario, IRepositorioDePostulantes perfiles,
    IRepositorioDeCiclos ciclos, IPostulacionesPersistencia postulaciones, VerificadorDeDobleBeneficio dobleBeneficio, IReloj reloj)
    : IRequestHandler<IniciarPostulacionCommand, Result<PostulacionDto>>,
      IRequestHandler<ObtenerMiPostulacionQuery, Result<PostulacionDto>>,
      IRequestHandler<EnviarPostulacionCommand, Result<PostulacionDto>>
{
    public static Error YaExiste(Guid id) => new("Postulacion.YaExisteEnElCiclo",
        "Ya tienes una postulación en este ciclo.", TipoDeError.Conflicto,
        new Dictionary<string, string[]> { ["postulacionId"] = [id.ToString()] });

    private static readonly Error NoEncontrada = Error.NoEncontrado("Postulacion.NoEncontrada", "No se encontró la postulación.");

    public async Task<Result<PostulacionDto>> Handle(IniciarPostulacionCommand comando, CancellationToken ct)
    {
        var cuenta = CuentaId.Crear(usuario.CuentaId);
        var perfil = cuenta.EsExitoso ? await perfiles.ObtenerPorCuentaAsync(cuenta.Valor, ct) : null;
        if (perfil is null)
            return Error.ReglaDeNegocio("Postulacion.RequierePerfil", "Registra tu perfil antes de postular.");

        var existente = await postulaciones.BuscarVigenteAsync(perfil.Id.Valor, comando.CicloId, ct);
        if (existente is { } id) return YaExiste(id);
        var ciclo = await ciclos.ObtenerPorIdAsync(comando.CicloId, ct);
        if (ciclo is null) return Error.NoEncontrado("Ciclo.NoEncontrado", "No se encontró el ciclo de postulación.");

        var acceso = Postulacion.ValidarAcceso(perfil, ciclo, reloj.AhoraUtc);
        if (acceso.EsFallido) return acceso.Error;
        var resultado = await dobleBeneficio.VerificarAsync(perfil, ciclo.Id, registrarBloqueo: true, ct);
        var ahora = reloj.AhoraUtc;
        if (resultado.EsFallido)
        {
            if (resultado.Error.Codigo == "Ciclo.NoAbierto")
            {
                var ventana = Postulacion.ValidarAcceso(perfil, ciclo, ahora);
                if (ventana.EsFallido) return ventana.Error;
            }
            return resultado.Error;
        }

        var inicio = Postulacion.Iniciar(perfil, ciclo, resultado.Valor.BecaAcumuladaId, ahora);
        if (inicio.EsFallido) return inicio.Error;
        var registro = await postulaciones.AgregarAsync(inicio.Valor, ciclo, perfil.CuentaId.Valor, ct);
        if (registro.EsFallido) return registro.Error;
        return PostulacionDto.Desde(inicio.Valor, ciclo, ahora);
    }

    public async Task<Result<PostulacionDto>> Handle(ObtenerMiPostulacionQuery consulta, CancellationToken ct)
    {
        var cuenta = CuentaId.Crear(usuario.CuentaId);
        var perfil = cuenta.EsExitoso ? await perfiles.ObtenerPorCuentaAsync(cuenta.Valor, ct) : null;
        if (perfil is null) return NoEncontrada;
        var postulacion = await postulaciones.ObtenerAsync(consulta.Id, perfil.Id.Valor, ct);
        if (postulacion is null) return NoEncontrada;
        var ciclo = await ciclos.ObtenerPorIdAsync(postulacion.CicloId, ct);
        return ciclo is null ? NoEncontrada : PostulacionDto.Desde(postulacion, ciclo, reloj.AhoraUtc);
    }

    public async Task<Result<PostulacionDto>> Handle(EnviarPostulacionCommand comando, CancellationToken ct)
    {
        var cuenta = CuentaId.Crear(usuario.CuentaId);
        if (cuenta.EsFallido) return NoEncontrada;

        return await postulaciones.ConBloqueoAsync(comando.Id, cuenta.Valor.Valor, async postulacion =>
        {
            if (postulacion is null) return NoEncontrada;
            var perfil = await perfiles.ObtenerPorCuentaAsync(cuenta.Valor, ct);
            var ciclo = await ciclos.ObtenerPorIdAsync(postulacion.CicloId, ct);
            if (perfil is null || ciclo is null) return NoEncontrada;

            var ahora = reloj.AhoraUtc;
            var validacion = postulacion.ValidarEnvio(perfil, ciclo, ahora);
            if (validacion.EsFallido) return validacion.Error;
            var anio = TimeZoneInfo.ConvertTime(ahora, Postulacion.HoraDeLaFundacion).Year;
            var secuencia = await postulaciones.SiguienteNumeroAsync(anio, ct);
            if (secuencia is null)
                return Error.ServicioNoDisponible("Postulacion.NumeracionAgotada", "No se pudo asignar un número de postulación.");

            var recepcion = reloj.AhoraUtc;
            if (TimeZoneInfo.ConvertTime(recepcion, Postulacion.HoraDeLaFundacion).Year != anio)
                return Error.Conflicto("Postulacion.CambioDeAnio", "Cambió el año de recepción. Vuelve a enviar la postulación.");

            var resultado = postulacion.Enviar(perfil, ciclo, NumeroPostulacion.Crear(anio, secuencia.Value), recepcion);
            if (resultado.EsFallido) return resultado.Error;
            await postulaciones.RegistrarRecepcionAsync(postulacion, ciclo, ct);
            return PostulacionDto.Desde(postulacion, ciclo, recepcion);
        }, ct);
    }
}
