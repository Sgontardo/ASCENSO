using System.Globalization;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

internal sealed class ExpedientesDeEvaluacion(PostulacionesDbContext db, ICifradorDeDatos cifrador,
    IAlmacenDeArchivos almacen, IReloj reloj) : IExpedientesDeEvaluacion
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<PostulacionParaEvaluacion>> ListarAsync(Guid ciclo, CancellationToken ct)
    {
        var filas = await Expedientes().Where(p => p.CicloId == ciclo).OrderBy(p => p.RecibidaEn).ThenBy(p => p.Id)
            .ToListAsync(ct);
        return filas.Select(p =>
        {
            var perfil = LeerPerfil(p.Copia);
            var (universidad, carrera) = NombresAcademicos(perfil, p.Elegibilidad);
            return new PostulacionParaEvaluacion(p.Id, p.PostulanteId, p.CicloId, p.ProgramaId,
                Identificacion(perfil), p.RecibidaEn, universidad, carrera);
        }).ToArray();
    }

    public async Task<Result<ExpedienteParaEvaluacion>> ObtenerAsync(Guid id, CancellationToken ct)
    {
        var fila = await Expedientes().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (fila is null) return Error.NoEncontrado("Expediente.NoEncontrado", "No se encontró el expediente en evaluación.");
        var perfil = LeerPerfil(fila.Copia);
        var (universidad, carrera) = NombresAcademicos(perfil, fila.Elegibilidad);
        DatoDeExpediente[] datos =
        [
            new("Identificación", Identificacion(perfil)), new("Correo", perfil.Correo), new("Teléfono", perfil.Telefono),
            new("Dirección", perfil.Direccion), new("Universidad", universidad), new("Carrera", carrera),
            new("Periodo académico", perfil.PeriodoAcademico), new("Condición académica", perfil.CondicionAcademica),
            new("Ingreso familiar", perfil.IngresoFamiliar.ToString(CultureInfo.InvariantCulture)),
            new("Integrantes", perfil.Integrantes.ToString(CultureInfo.InvariantCulture))
        ];
        var vigentes = await (from d in db.DocumentosDePostulacion.AsNoTracking()
                              from v in d.Versiones
                              where d.PostulacionId == id && v.Vigente
                              orderby d.Tipo
                              select new { d.Tipo, v.NombreOriginal, v.ReferenciaArchivo }).ToListAsync(ct);
        var documentos = new List<DocumentoDeExpediente>(vigentes.Count);
        try
        {
            foreach (var version in vigentes)
            {
                var enlace = await almacen.FirmarDescargaAsync(version.ReferenciaArchivo,
                    reloj.AhoraUtc.Add(GestionDeDocumentos.VigenciaDeEnlace), ct);
                documentos.Add(new(version.NombreOriginal, version.Tipo, enlace.Url));
            }
        }
        catch (AlmacenDeArchivosNoDisponible)
        {
            return Error.ServicioNoDisponible("Expediente.AlmacenNoDisponible", "No se pudieron generar los enlaces del expediente.");
        }
        return new ExpedienteParaEvaluacion(datos, documentos);
    }

    public async Task<DatosDeSeleccion?> ObtenerDatosDeSeleccionAsync(Guid id, CancellationToken ct)
    {
        var fila = await (from p in db.Postulaciones.AsNoTracking()
                          join copia in db.CopiasDePerfil on p.Id equals copia.PostulacionId
                          join ciclo in db.Ciclos on p.CicloId equals ciclo.Id
                          where p.Id == id && p.RecibidaEn != null
                          select new { p.Id, p.PostulanteId, p.CicloId, p.ProgramaId,
                              ciclo.PeriodoAcademicoId, copia.CopiaCifrada }).SingleOrDefaultAsync(ct);
        if (fila is null) return null;
        var perfil = LeerPerfil(fila.CopiaCifrada);
        return new(fila.Id, fila.PostulanteId, fila.CicloId, fila.ProgramaId, perfil.UniversidadId,
            perfil.CarreraId, fila.PeriodoAcademicoId, Identificacion(perfil));
    }

    private IQueryable<Fila> Expedientes() =>
        from p in db.Postulaciones.AsNoTracking()
        join copia in db.CopiasDePerfil on p.Id equals copia.PostulacionId
        join ciclo in db.Ciclos on p.CicloId equals ciclo.Id
        where p.Estado == EstadoPostulacion.EnEvaluacion && p.RecibidaEn != null
        select new Fila
        {
            Id = p.Id, PostulanteId = p.PostulanteId, CicloId = p.CicloId, ProgramaId = p.ProgramaId,
            RecibidaEn = p.RecibidaEn!.Value, Copia = copia.CopiaCifrada, Elegibilidad = ciclo.Elegibilidad
        };

    private CopiaPerfil LeerPerfil(string copia) => JsonSerializer.Deserialize<CopiaPerfil>(cifrador.Descifrar(copia), Json)!;
    private static string Identificacion(CopiaPerfil perfil) => $"{perfil.TipoIdentificacion}-{perfil.NumeroIdentificacion}";

    private static (string Universidad, string Carrera) NombresAcademicos(CopiaPerfil perfil, string elegibilidad)
    {
        var universidad = JsonSerializer.Deserialize<ElegibilidadHeredada>(elegibilidad, Json)?.Universidades?
            .FirstOrDefault(u => u.UniversidadId == perfil.UniversidadId);
        return (universidad?.Nombre ?? perfil.UniversidadId.ToString(),
            universidad?.Carreras?.FirstOrDefault(c => c.Id == perfil.CarreraId)?.Nombre ?? perfil.CarreraId.ToString());
    }

    private sealed class Fila
    {
        public Guid Id { get; init; }
        public Guid PostulanteId { get; init; }
        public Guid CicloId { get; init; }
        public Guid ProgramaId { get; init; }
        public DateTimeOffset RecibidaEn { get; init; }
        public required string Copia { get; init; }
        public required string Elegibilidad { get; init; }
    }
}
