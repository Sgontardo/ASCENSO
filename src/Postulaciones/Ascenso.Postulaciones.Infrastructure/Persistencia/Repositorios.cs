using System.Globalization;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Domain.Postulantes;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class RepositorioDePostulantes(
    PostulacionesDbContext db,
    ICifradorDeDatos cifrador,
    IContextoDeUsuario usuario)
    : IRepositorioDePostulantes
{
    public async Task<Postulante?> ObtenerPorCuentaAsync(CuentaId cuentaId, CancellationToken cancellationToken = default)
    {
        // Lectura con seguimiento: el token de concurrencia (xmin) queda asociado al agregado
        // dentro de la unidad de trabajo. Si se leyera con AsNoTracking, ActualizarAsync tendría
        // que releer la fila y perdería la versión original (D-A1-04).
        var reg = await db.Postulantes
            .FirstOrDefaultAsync(x => x.CuentaId == cuentaId.Valor, cancellationToken);
        return reg is null ? null : MapearADominio(reg);
    }

    public async Task<Postulante?> ObtenerPorIdAsync(PostulanteId id, CancellationToken cancellationToken = default)
    {
        var reg = await db.Postulantes
            .FirstOrDefaultAsync(x => x.Id == id.Valor, cancellationToken);
        return reg is null ? null : MapearADominio(reg);
    }

    public async Task<bool> ExisteIdentificacionAsync(
        Identificacion identificacion,
        PostulanteId? excluirId = null,
        CancellationToken cancellationToken = default)
    {
        var tipo = identificacion.Tipo.ToString();
        var query = db.Postulantes.AsNoTracking()
            .Where(x => x.TipoIdentificacion == tipo && x.NumeroIdentificacion == identificacion.NumeroNormalizado);

        if (excluirId.HasValue)
            query = query.Where(x => x.Id != excluirId.Value.Valor);

        return await query.AnyAsync(cancellationToken);
    }

    public Task<bool> TienePostulacionEnviadaEnProgramasAsync(
        PostulanteId postulanteId,
        IReadOnlyCollection<Guid> programasIds,
        CancellationToken cancellationToken = default)
        => db.Postulaciones.AsNoTracking().AnyAsync(p => p.PostulanteId == postulanteId.Valor
            && programasIds.Contains(p.ProgramaId) && p.RecibidaEn != null
            && p.Estado != EstadoPostulacion.Retirada && p.Estado != EstadoPostulacion.SinEfecto, cancellationToken);

    public async Task AgregarAsync(Postulante postulante, CancellationToken cancellationToken = default)
    {
        var reg = new PostulanteRegistro
        {
            Id = postulante.Id.Valor,
            CuentaId = postulante.CuentaId.Valor,
            TipoIdentificacion = postulante.Identificacion.Tipo.ToString(),
            NumeroIdentificacion = postulante.Identificacion.NumeroNormalizado,
            Correo = postulante.Contacto.Correo,
            Telefono = postulante.Contacto.Telefono,
            Direccion = postulante.Contacto.Direccion,
            UniversidadId = postulante.Academicos.UniversidadId.Valor,
            CarreraId = postulante.Academicos.CarreraId.Valor,
            PeriodoAcademico = postulante.Academicos.PeriodoAcademico,
            CondicionAcademica = postulante.Academicos.CondicionAcademica.ToString(),
            IngresoFamiliarCifrado = cifrador.Cifrar(postulante.Socioeconomicos.IngresoFamiliar.ToString(CultureInfo.InvariantCulture)),
            IntegrantesCifrado = cifrador.Cifrar(postulante.Socioeconomicos.Integrantes.ToString(CultureInfo.InvariantCulture)),
            CreadoEn = postulante.CreadoEn,
            ActualizadoEn = postulante.ActualizadoEn
        };

        await db.Postulantes.AddAsync(reg, cancellationToken);
        RegistrarEventos(postulante);
    }

    public Task ActualizarAsync(Postulante postulante, CancellationToken cancellationToken = default)
    {
        // Se usa la instancia ya rastreada por la lectura del agregado: reconsultar la fila
        // reiniciaría el xmin original y anularía la detección del cambio concurrente (D-A1-04).
        var reg = db.Postulantes.Local.FirstOrDefault(x => x.Id == postulante.Id.Valor)
            ?? throw new InvalidOperationException(
                $"El postulante {postulante.Id.Valor} debe leerse con seguimiento en la misma unidad de trabajo antes de actualizarse.");

        reg.TipoIdentificacion = postulante.Identificacion.Tipo.ToString();
        reg.NumeroIdentificacion = postulante.Identificacion.NumeroNormalizado;
        reg.Correo = postulante.Contacto.Correo;
        reg.Telefono = postulante.Contacto.Telefono;
        reg.Direccion = postulante.Contacto.Direccion;
        reg.UniversidadId = postulante.Academicos.UniversidadId.Valor;
        reg.CarreraId = postulante.Academicos.CarreraId.Valor;
        reg.PeriodoAcademico = postulante.Academicos.PeriodoAcademico;
        reg.CondicionAcademica = postulante.Academicos.CondicionAcademica.ToString();
        reg.IngresoFamiliarCifrado = cifrador.Cifrar(postulante.Socioeconomicos.IngresoFamiliar.ToString(CultureInfo.InvariantCulture));
        reg.IntegrantesCifrado = cifrador.Cifrar(postulante.Socioeconomicos.Integrantes.ToString(CultureInfo.InvariantCulture));
        reg.ActualizadoEn = postulante.ActualizadoEn;

        RegistrarEventos(postulante);
        return Task.CompletedTask;
    }

    private void RegistrarEventos(Postulante postulante)
    {
        var actor = usuario.CuentaId ?? postulante.CuentaId.Valor;
        foreach (var evento in postulante.ExtraerEventos())
        {
            var nombre = evento.GetType().Name;
            var datosJson = JsonSerializer.Serialize(evento, evento.GetType());

            db.Bitacora.Add(new BitacoraRegistro
            {
                Id = Guid.NewGuid(),
                Actor = actor,
                Evento = nombre,
                Entidad = nameof(Postulante),
                EntidadId = postulante.Id.Valor,
                DatosJson = datosJson,
                OcurridoEn = evento.OcurridoEn
            });

            db.Outbox.Add(new OutboxRegistro
            {
                EventoId = evento.EventoId,
                Nombre = nombre,
                Version = 1,
                OcurridoEn = evento.OcurridoEn,
                Actor = actor,
                PersonaId = postulante.Id.Valor,
                DatosJson = datosJson
            });
        }
    }

    private Postulante MapearADominio(PostulanteRegistro reg)
    {
        var tipoId = Enum.Parse<TipoIdentificacion>(reg.TipoIdentificacion);
        var condicion = Enum.Parse<CondicionAcademica>(reg.CondicionAcademica);
        var ingreso = decimal.Parse(cifrador.Descifrar(reg.IngresoFamiliarCifrado), CultureInfo.InvariantCulture);
        var integrantes = int.Parse(cifrador.Descifrar(reg.IntegrantesCifrado), CultureInfo.InvariantCulture);

        return Postulante.Restaurar(
            PostulanteId.Desde(reg.Id),
            new CuentaId(reg.CuentaId),
            Identificacion.Restaurar(tipoId, reg.NumeroIdentificacion),
            DatosDeContacto.Restaurar(reg.Correo, reg.Telefono, reg.Direccion),
            DatosAcademicos.Restaurar(new UniversidadId(reg.UniversidadId), new CarreraId(reg.CarreraId), reg.PeriodoAcademico, condicion),
            DatosSocioeconomicos.Restaurar(ingreso, integrantes),
            reg.CreadoEn,
            reg.ActualizadoEn);
    }
}

public sealed class ExcepcionDeReglaDeNegocioEnPersistencia(Error error, Exception inner)
    : Exception(error.Mensaje, inner)
{
    public Error Error { get; } = error;
}

public sealed class UnidadDeTrabajo(PostulacionesDbContext db) : IUnidadDeTrabajo
{
    public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg
            && pg.SqlState == PostgresErrorCodes.ExclusionViolation
            && pg.ConstraintName == RepositorioDeCiclos.RestriccionVentanas)
        {
            var ciclo = ex.Entries.Select(e => e.Entity).OfType<CicloRegistro>().FirstOrDefault();
            var conflicto = ciclo is null ? null : await RepositorioDeCiclos.BuscarSuperpuesto(db,
                ciclo.ProgramaId, ciclo.Apertura, ciclo.Cierre, ciclo.Id, cancellationToken);
            var mensaje = conflicto is null ? "La ventana se superpone con otro ciclo del programa."
                : $"La ventana se superpone con el ciclo existente {conflicto}.";
            throw new ExcepcionDeReglaDeNegocioEnPersistencia(
                Error.ReglaDeNegocio("Ciclo.VentanaSuperpuesta", mensaje), ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            if (pg.ConstraintName == PostulacionesPersistencia.IndiceVigente
                && ex.Entries.Select(e => e.Entity).OfType<PostulacionRegistro>().FirstOrDefault() is { } nueva)
            {
                var existente = await PostulacionesPersistencia.BuscarVigenteAsync(db, nueva.PostulanteId,
                    nueva.CicloId, cancellationToken);
                var error = existente is { } id
                    ? GestionDePostulaciones.YaExiste(id)
                    : Error.Conflicto("Postulacion.YaExisteEnElCiclo", "La postulación cambió. Vuelve a consultar el ciclo.");
                throw new ExcepcionDeReglaDeNegocioEnPersistencia(error, ex);
            }

            if (pg.ConstraintName?.Contains("identificacion", StringComparison.OrdinalIgnoreCase) == true)
                throw new ExcepcionDeReglaDeNegocioEnPersistencia(PostulanteErrors.IdentificacionDuplicada, ex);

            if (pg.ConstraintName?.Contains("cuenta", StringComparison.OrdinalIgnoreCase) == true)
                throw new ExcepcionDeReglaDeNegocioEnPersistencia(PostulanteErrors.CuentaYaTienePerfil, ex);

            throw;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // El xmin cambió entre la lectura y el guardado (D-A1-04): la API lo responde como 409.
            var error = ex.Entries.Any(e => e.Entity is CicloRegistro)
                ? Error.Conflicto("Ciclo.Concurrencia", "El ciclo cambió. Consulte su estado y vuelva a intentarlo.")
                : PostulanteErrors.Concurrencia;
            throw new ExcepcionDeReglaDeNegocioEnPersistencia(error, ex);
        }
    }
}
