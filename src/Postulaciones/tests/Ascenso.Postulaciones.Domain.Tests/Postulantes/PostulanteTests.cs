using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Domain.Tests.Postulantes;

public sealed class PostulanteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private static DatosPerfilPostulante DatosValidos() => new(
        Identificacion.Crear("V", "12.345.678").Valor,
        DatosDeContacto.Crear("ana@correo.com", "04121234567", "Calle 1").Valor,
        DatosAcademicos.Crear(
            new UniversidadId(Guid.NewGuid()),
            new CarreraId(Guid.NewGuid()),
            "2026-I",
            CondicionAcademica.Matriculado).Valor,
        DatosSocioeconomicos.Crear(500m, 3).Valor);

    [Fact]
    public void Registrar_con_datos_validos_crea_postulante_y_emite_evento()
    {
        var cuenta = CuentaId.Crear("sub-123").Valor;
        var datos = DatosValidos();

        var resultado = Postulante.Registrar(cuenta, datos, Ahora);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.CuentaId.Should().Be(cuenta);
        resultado.Valor.PuedePostular().Should().BeTrue();
        resultado.Valor.Eventos.Should().ContainSingle()
            .Which.Should().BeOfType<PerfilDePostulanteRegistrado>();
    }

    [Fact]
    public void Actualizar_con_cambios_devuelve_campos_sin_valores_socioeconomicos_y_emite_evento_RD104()
    {
        var postulante = Postulante.Registrar(CuentaId.Crear("sub-123").Valor, DatosValidos(), Ahora).Valor;
        postulante.ExtraerEventos();

        var nuevosDatos = new DatosPerfilPostulante(
            postulante.Identificacion,
            DatosDeContacto.Crear(postulante.Contacto.Correo, "04149998877", postulante.Contacto.Direccion).Valor,
            postulante.Academicos,
            DatosSocioeconomicos.Crear(900m, postulante.Socioeconomicos.Integrantes).Valor);

        var camposCambiados = postulante.Actualizar(nuevosDatos, Ahora.AddMinutes(5));

        camposCambiados.Should().BeEquivalentTo(new[] { "telefono", "ingresoFamiliar" });
        var evento = postulante.Eventos.Should().ContainSingle()
            .Which.Should().BeOfType<PerfilDePostulanteActualizado>().Subject;
        evento.CamposCambiados.Should().BeEquivalentTo(new[] { "telefono", "ingresoFamiliar" });
    }

    [Fact]
    public void Actualizar_sin_cambios_no_emite_evento_RD104()
    {
        var datos = DatosValidos();
        var postulante = Postulante.Registrar(CuentaId.Crear("sub-123").Valor, datos, Ahora).Valor;
        postulante.ExtraerEventos();

        var camposCambiados = postulante.Actualizar(datos, Ahora.AddMinutes(5));

        camposCambiados.Should().BeEmpty();
        postulante.Eventos.Should().BeEmpty();
    }
}
