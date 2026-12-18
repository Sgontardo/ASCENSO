using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using NSubstitute;
using Xunit;
public class ReportesTests
{
    [Theory]
    [InlineData(3, false, false)]
    [InlineData(4, true, false)]
    [InlineData(3, true, true)]
    public async Task Entrega_usa_zona_inyectada_o_Caracas_por_defecto(int horaUtc, bool tarde, bool usarUtc)
    {
        var id = Guid.NewGuid();
        var repo = Substitute.For<ISeguimientos>();
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.PersonaId.Returns(id);
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(new DateTimeOffset(2027, 2, 16, horaUtc, 0, 0, TimeSpan.Zero));
        var raiz = SeguimientoAcademico.Abrir(id, id, "2026-2", new(2027, 2, 15)).Valor;
        var certificado = new Certificado(1, new(15, 4, 0, "Inscrito", new()), 20, "ref");
        var contexto = new ContextoReporte(id, id, id, id, id, id, raiz, certificado);
        repo.Buscar(id, "2026-2", id, null, Arg.Any<bool>(), default).Returns(Result.Exito(contexto));
        var programas = Substitute.For<IConfiguracionDelPrograma>();
        programas.Obtener(id, id, default).Returns(Result.Exito(new ConfiguracionAcademica(0, 20, [new("Horas", 1, true)], id)));
        var servicio = new Reportes(repo, usuario, programas, Substitute.For<IAlmacenDeArchivos>(), reloj,
            usarUtc ? TimeZoneInfo.Utc : null);
        var formulario = (await servicio.Handle(new ObtenerFormulario("2026-2", id), default)).Valor;
        Assert.False(formulario.RequiereMatricula);
        Assert.Equal("Horas", Assert.Single(formulario.Condiciones).Nombre);
        var datos = new DatosAcademicos(null, null, null, null, new() { ["Horas"] = "20" });
        var entrega = await servicio.Handle(new EntregarReporteAcademico("2026-2", id, datos, []), default);
        Assert.Equal("Recibido", entrega.Valor.Estado);
        Assert.Equal(tarde, entrega.Valor.EntregaTardia);
        Assert.Equal(tarde, raiz.EventosPendientes.OfType<ReporteAcademicoTardio>().Any());
    }
    [Fact]
    public void Exige_firma_extension_y_mime()
    {
        var a = new Constancia("notas", "a.pdf", "application/pdf", "%PDF-1"u8.ToArray());
        Assert.True(a.Valida());
        Assert.False((a with { Nombre = "a.png" }).Valida());
        Assert.False((a with { Bytes = [1] }).Valida());
        Assert.False((a with { Mime = "image/png" }).Valida());
    }
    [Fact]
    public async Task Repeticion_no_abre_otra_vez()
    {
        var r = Substitute.For<ISeguimientos>();
        var e = new ProcesarPeriodoDeReporteAbierto(Guid.NewGuid(), Guid.NewGuid(), "2026-2", new(2027, 2, 1), null);
        r.Procesado(e.EventoId, default).Returns(true);
        Assert.True((await new AbrirPeriodo(r, Substitute.For<IConsultaDePeriodos>()).Handle(e, default)).EsExito);
        await r.DidNotReceive().Abrir(e, default);
    }
}
