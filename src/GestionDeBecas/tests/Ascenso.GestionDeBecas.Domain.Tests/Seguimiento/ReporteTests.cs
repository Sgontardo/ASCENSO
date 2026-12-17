using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Xunit;
public class ReporteTests
{
    readonly Guid id = Guid.NewGuid();
    readonly DateOnly fin = new(2027, 2, 15);
    [Fact]
    public void Informa_todos_los_campos_incorrectos()
    {
        var datos = new DatosAcademicos(16, 3, -1, "Inscrito", new());
        var errores = datos.Errores(new(0, 20, [], id), ["notas"]).ToArray();
        Assert.Contains(errores, x => x.Contains("Reprobadas"));
        Assert.Contains(errores, x => x.Contains("inscripcion"));
    }
    [Fact]
    public void Certificado_sin_matricula_vigente_exige_aclaracion_y_respeta_notas()
    {
        var s = new SeguimientoAcademico(id, id, id, "2026-2", fin, []);
        var d = ContextoDeDecision.Crear(id, "Becario", DateTimeOffset.UtcNow, "Entrega").Valor;
        var c = new ConfiguracionAcademica(0, 10, [new("Horas", 1, true)], id);
        var certificado = new Certificado(1, new(8, 5, 0, null, new()), 10, "universidad");
        var datos = new DatosAcademicos(null, null, null, null, new() { { "Horas", "5" } });
        Result Completar(DatosAcademicos x) => s.Recibir(x, c, new(), null, certificado, fin, d, id, id, id);
        Assert.True(Completar(datos).EsFallo);
        Assert.True(Completar(datos with { Matricula = "Inscrito" }).EsFallo);
        Assert.True(Completar(datos with { Matricula = "Retirado", Promedio = 10 }).EsFallo);
        Assert.True(Completar(datos with { Matricula = "NoInscrito" }).EsExito);
        Assert.Equal(8, s.Vigente!.Datos.Promedio);
    }
    [Fact]
    public void Apertura_exige_beca_y_fecha()
    {
        Assert.True(SeguimientoAcademico.Abrir(Guid.Empty, id, "2026-2", fin).EsFallo);
        Assert.True(SeguimientoAcademico.Abrir(id, id, "2026-2", default).EsFallo);
        Assert.True(SeguimientoAcademico.Abrir(id, id, "2026-2", fin).EsExito);
    }
    [Fact]
    public void Valida_escala_matricula_y_condiciones()
    {
        Assert.Equal(16.8m, Promedio.Crear(8.4m, 0, 10).Valor.NormalizarA20());
        Assert.True(Promedio.Crear(4, 5, 10).EsFallo);
        Assert.True(Promedio.Crear(5, 5, 5).EsFallo);
        Assert.False(ValorDeCondicion.Valido(2, "sí", false));
        Assert.True(ValorDeCondicion.Valido(2, "false", false));
        Assert.True(ValorDeCondicion.Valido(3, null, true));
        Assert.False(ValorDeCondicion.Valido(4, " ", false));
        Assert.False(ReferenciaDeArchivo.Valida("../fuera"));
        Assert.False(EstadoDeMatricula.Valido("0"));
    }
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Recibe_y_conserva_la_primera_fecha(int dias, bool tarde)
    {
        var s = new SeguimientoAcademico(id, id, id, "2026-2", fin, []);
        var d = ContextoDeDecision.Crear(id, "Becario", DateTimeOffset.UtcNow, "Entrega").Valor;
        var datos = new DatosAcademicos(16, 4, 0, "Inscrito", new());
        var config = new ConfiguracionAcademica(0, 20, [], id);
        Assert.NotEmpty(datos.Errores(config, []));
        Assert.NotEmpty((datos with { Promedio = 21, Aprobadas = -1 }).Errores(config, ["notas", "inscripcion"]));
        var archivos = new Dictionary<string, string> { { "notas", "a" }, { "inscripcion", "b" } };
        Assert.True(s.Recibir(datos, config, archivos, null, null, fin.AddDays(dias), d, id, id, id).EsExito);
        Assert.Equal(tarde, s.Vigente!.EntregaTardia);
        Assert.Equal(tarde ? 2 : 1, s.ExtraerEventos().Count);
        Assert.True(s.Recibir(datos, config, archivos, s.Vigente.Id, null, fin.AddDays(3), d, id, id, id).EsExito);
        Assert.Single(s.EventosPendientes);
        Assert.Equal("Reemplazado", s.Reportes.First().Estado);
        Assert.Equal(tarde, s.Vigente!.EntregaTardia);
        var evaluado = new SeguimientoAcademico(id, id, id, "2026-2", fin, [s.Vigente with { Estado = "Evaluado" }]);
        Assert.True(evaluado.Recibir(datos, config, archivos, s.Vigente.Id, null, fin, d, id, id, id).EsFallo);
    }
}
