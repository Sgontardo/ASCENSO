using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulantes;

public sealed record DatosPerfilPostulante(
    Identificacion Identificacion,
    DatosDeContacto Contacto,
    DatosAcademicos Academicos,
    DatosSocioeconomicos Socioeconomicos);

public sealed class Postulante : RaizDeAgregado<PostulanteId>
{
    public CuentaId CuentaId { get; private set; }
    public Identificacion Identificacion { get; private set; } = default!;
    public DatosDeContacto Contacto { get; private set; } = default!;
    public DatosAcademicos Academicos { get; private set; } = default!;
    public DatosSocioeconomicos Socioeconomicos { get; private set; } = default!;
    public DateTimeOffset CreadoEn { get; private set; }
    public DateTimeOffset ActualizadoEn { get; private set; }

    private Postulante() { }

    private Postulante(
        PostulanteId id,
        CuentaId cuentaId,
        DatosPerfilPostulante datos,
        DateTimeOffset ahora)
    {
        Id = id;
        CuentaId = cuentaId;
        Identificacion = datos.Identificacion;
        Contacto = datos.Contacto;
        Academicos = datos.Academicos;
        Socioeconomicos = datos.Socioeconomicos;
        CreadoEn = ahora;
        ActualizadoEn = ahora;
    }

    public static Result<Postulante> Registrar(
        CuentaId cuentaId,
        DatosPerfilPostulante datos,
        DateTimeOffset ahora)
    {
        var postulante = new Postulante(PostulanteId.Nuevo(), cuentaId, datos, ahora);
        postulante.AgregarEvento(new PerfilDePostulanteRegistrado(
            Guid.NewGuid(),
            postulante.Id,
            cuentaId,
            postulante.Identificacion.ToString(),
            ahora));
        return postulante;
    }

    public IReadOnlyList<string> Actualizar(DatosPerfilPostulante datos, DateTimeOffset ahora)
    {
        var cambiados = new List<string>();

        if (Identificacion != datos.Identificacion)
        {
            Identificacion = datos.Identificacion;
            cambiados.Add("identificacion");
        }

        if (Contacto.Correo != datos.Contacto.Correo)
            cambiados.Add("correo");
        if (Contacto.Telefono != datos.Contacto.Telefono)
            cambiados.Add("telefono");
        if (Contacto.Direccion != datos.Contacto.Direccion)
            cambiados.Add("direccion");
        Contacto = datos.Contacto;

        if (Academicos.UniversidadId != datos.Academicos.UniversidadId)
            cambiados.Add("universidad");
        if (Academicos.CarreraId != datos.Academicos.CarreraId)
            cambiados.Add("carrera");
        if (Academicos.PeriodoAcademico != datos.Academicos.PeriodoAcademico)
            cambiados.Add("periodoAcademico");
        if (Academicos.CondicionAcademica != datos.Academicos.CondicionAcademica)
            cambiados.Add("condicionAcademica");
        Academicos = datos.Academicos;

        if (Socioeconomicos.IngresoFamiliar != datos.Socioeconomicos.IngresoFamiliar)
            cambiados.Add("ingresoFamiliar");
        if (Socioeconomicos.Integrantes != datos.Socioeconomicos.Integrantes)
            cambiados.Add("composicionFamiliar");
        Socioeconomicos = datos.Socioeconomicos;

        if (cambiados.Count == 0)
            return cambiados;

        ActualizadoEn = ahora;
        AgregarEvento(new PerfilDePostulanteActualizado(
            Guid.NewGuid(),
            Id,
            CuentaId,
            Identificacion.ToString(),
            cambiados.AsReadOnly(),
            ahora));

        return cambiados;
    }

    public bool PuedePostular() => true;

    internal static Postulante Restaurar(
        PostulanteId id,
        CuentaId cuentaId,
        Identificacion identificacion,
        DatosDeContacto contacto,
        DatosAcademicos academicos,
        DatosSocioeconomicos socioeconomicos,
        DateTimeOffset creadoEn,
        DateTimeOffset actualizadoEn)
    {
        return new Postulante
        {
            Id = id,
            CuentaId = cuentaId,
            Identificacion = identificacion,
            Contacto = contacto,
            Academicos = academicos,
            Socioeconomicos = socioeconomicos,
            CreadoEn = creadoEn,
            ActualizadoEn = actualizadoEn
        };
    }
}
