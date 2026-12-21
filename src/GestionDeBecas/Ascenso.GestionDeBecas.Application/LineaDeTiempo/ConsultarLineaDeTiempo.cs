using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.LineaDeTiempo;

public interface IFuenteDeLineaDeTiempo
{
    Task<FichaBeca[]> Becas(Guid? persona, Guid? id, CancellationToken ct);
    Task<Hecho[]> Hitos(FichaBeca beca, CancellationToken ct);
    Task<Result<Constancia>> Descargar(FichaBeca beca, Referencia documento, CancellationToken ct);
}
public interface IReporteriaDeBecas
{
    Task<FuenteExterna> Leer(Guid beca, CancellationToken ct);
}
public record ContextoPersonal(Guid UsuarioId, string Clase, bool Activo, string Tipo, string Alcance,
    Guid[] Programas, Guid[] PersonasConConflicto, Guid[] PostulantesComoAlterno);
public interface IContextoDePersonal
{
    Task<Result<ContextoPersonal>> Obtener(Guid usuario, string rol, CancellationToken ct);
}
public record Solicitante(Guid PersonaId, string Rol, string[]? Roles = null);
public record ResumenBeca(Guid BecaId, Guid ProgramaId, string Estado, string PeriodoActual);
public record MisBecas(Guid PersonaId) : IRequest<Result<ResumenBeca[]>>;
public record ConsultarHistoria(Solicitante Usuario, Guid? BecaId, string? Tipo = null, string? Periodo = null)
    : IRequest<Result<Cronologia>>;
public record DocumentoDeHito(Solicitante Usuario, Guid? BecaId, Guid EventoId, Guid DocumentoId)
    : IRequest<Result<Constancia>>;

public sealed class ConsultarLineaDeTiempo(IFuenteDeLineaDeTiempo fuente, IReporteriaDeBecas reporteria,
    IContextoDePersonal acceso) : IRequestHandler<ConsultarHistoria, Result<Cronologia>>,
    IRequestHandler<MisBecas, Result<ResumenBeca[]>>, IRequestHandler<DocumentoDeHito, Result<Constancia>>
{
    private record Lectura(FichaBeca Beca, NivelDeDetalle Nivel);
    private async Task<Result<Lectura>> Resolver(Solicitante usuario, Guid? id, CancellationToken ct)
    {
        var titular = usuario.Rol == "Becario";
        if (usuario.PersonaId == Guid.Empty || !titular && id == null) return Error.AccesoDenegado;
        var filas = await fuente.Becas(titular ? usuario.PersonaId : null, id, ct);
        if (filas.Length == 0) return id.HasValue ? Error.AccesoDenegado : Error.NoEncontrado("No tiene becas.");
        if (filas.Length > 1) return Error.Validacion("Seleccione una beca mediante becaId.");
        var b = filas[0];
        if (id.HasValue && id != b.Id) return Error.AccesoDenegado;
        if (titular)
        {
            if (b.PersonaId != usuario.PersonaId) return Error.AccesoDenegado;
            return new Lectura(b, NivelDeDetalle.Becario);
        }
        var roles = (usuario.Roles is { Length: > 0 } ? usuario.Roles : [usuario.Rol])
            .Where(r => r is "Coordinador" or "Direccion" or "AdministradorFinanciero")
            .Distinct()
            .ToArray();
        if (roles.Length == 0)
            return Error.AccesoDenegado;
        var r = await acceso.Obtener(usuario.PersonaId, string.Join(",", roles), ct);
        if (r.EsFallo) return r.Error;
        var c = r.Valor;
        if (c.UsuarioId != usuario.PersonaId || !c.Activo || c.Clase != "Interno" || !roles.Contains(c.Tipo) ||
            c.PersonasConConflicto == null || c.PersonasConConflicto.Contains(b.PersonaId)) return Error.AccesoDenegado;
        if (c.Alcance != "Todos" && !(c.Alcance == "Programas" &&
            (c.Programas?.Contains(b.ProgramaId) == true || c.PostulantesComoAlterno?.Contains(b.PersonaId) == true)))
            return Error.AccesoDenegado;
        return new Lectura(b, c.Tipo == "Coordinador" ? NivelDeDetalle.Coordinador : NivelDeDetalle.Fundacion);
    }

    public async Task<Result<ResumenBeca[]>> Handle(MisBecas q, CancellationToken ct)
    {
        if (q.PersonaId == Guid.Empty) return Error.AccesoDenegado;
        return (await fuente.Becas(q.PersonaId, null, ct)).Where(b => b.PersonaId == q.PersonaId)
            .Select(b => new ResumenBeca(b.Id, b.ProgramaId, b.Estado, b.PeriodoActual)).ToArray();
    }

    public async Task<Result<Cronologia>> Handle(ConsultarHistoria q, CancellationToken ct)
    {
        var lectura = await Resolver(q.Usuario, q.BecaId, ct);
        if (lectura.EsFallo) return lectura.Error;
        var (beca, nivel) = lectura.Valor;
        var periodo = string.IsNullOrWhiteSpace(q.Periodo) ? null : q.Periodo.Trim();
        if (periodo != null && PeriodoAcademico.Crear(periodo).EsFallo) return Error.Validacion("Periodo inválido.");
        var propios = await fuente.Hitos(beca, ct);
        var externa = await reporteria.Leer(beca.Id, ct);
        return ProyectorDeHitos.Proyectar(beca, propios, externa, nivel, q.Tipo?.Trim(), periodo);
    }

    public async Task<Result<Constancia>> Handle(DocumentoDeHito q, CancellationToken ct)
    {
        var lectura = await Resolver(q.Usuario, q.BecaId, ct);
        if (lectura.EsFallo) return lectura.Error;
        var (beca, nivel) = lectura.Valor;
        if (nivel == NivelDeDetalle.Fundacion) return Error.AccesoDenegado;
        var evento = (await fuente.Hitos(beca, ct)).SingleOrDefault(h => h.EventoId == q.EventoId && h.BecaId == beca.Id);
        var d = evento?.Adjuntos?.SingleOrDefault(x => x.Id == q.DocumentoId);
        if (d == null || !ProyectorDeHitos.Permite(d, nivel)) return Error.AccesoDenegado;
        return await fuente.Descargar(beca, d, ct);
    }
}
