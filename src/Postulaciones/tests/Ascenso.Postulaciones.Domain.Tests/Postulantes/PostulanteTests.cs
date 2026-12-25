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
            .Which.Should().BeOfType<PerfilDePostulanteRegistrado>()
            .Which.Identificacion.Should().Be("V-12345678");
    }

    [Fact]
    public void Registrar_con_datos_validos_emite_identificacion_normalizada_sin_contacto_ni_socioeconomicos()
    {
        var cuenta = CuentaId.Crear("sub-123").Valor;
        var resultado = Postulante.Registrar(cuenta, DatosValidos(), Ahora);
        var evento = resultado.Valor.Eventos.Should().ContainSingle()
            .Which.Should().BeOfType<PerfilDePostulanteRegistrado>().Subject;

        evento.Identificacion.Should().Be("V-12345678");
        var json = System.Text.Json.JsonSerializer.Serialize(evento, evento.GetType());
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        doc.RootElement.EnumerateObject().Select(p => p.Name)
            .Should().BeEquivalentTo(["EventoId", "PostulanteId", "CuentaId", "Identificacion", "OcurridoEn"]);
        json.Should().Contain("V-12345678")
            .And.NotContain("ana@correo.com")
            .And.NotContain("04121234567")
            .And.NotContain("Calle 1")
            .And.NotContain("ingresoFamiliar")
            .And.NotContain("integrantes");
    }

    [Fact]
    public void Actualizar_emite_identificacion_vigente_sin_valores_de_contacto_ni_socioeconomicos()
    {
        var postulante = Postulante.Registrar(CuentaId.Crear("sub-123").Valor, DatosValidos(), Ahora).Valor;
        postulante.ExtraerEventos();
        var nuevosDatos = new DatosPerfilPostulante(
            postulante.Identificacion,
            DatosDeContacto.Crear("otra@correo.com", "04990001122", "Calle 2").Valor,
            postulante.Academicos,
            DatosSocioeconomicos.Crear(98765.43m, 6).Valor);

        postulante.Actualizar(nuevosDatos, Ahora.AddMinutes(5));
        var evento = postulante.Eventos.Should().ContainSingle()
            .Which.Should().BeOfType<PerfilDePostulanteActualizado>().Subject;

        evento.Identificacion.Should().Be("V-12345678");
        var json = System.Text.Json.JsonSerializer.Serialize(evento, evento.GetType());
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        doc.RootElement.EnumerateObject().Select(p => p.Name)
            .Should().BeEquivalentTo(["EventoId", "PostulanteId", "CuentaId", "Identificacion", "CamposCambiados", "OcurridoEn"]);
        json.Should().Contain("V-12345678")
            .And.NotContain("otra@correo.com")
            .And.NotContain("04990001122")
            .And.NotContain("Calle 2")
            .And.NotContain("98765.43");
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
        evento.Identificacion.Should().Be("V-12345678");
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
