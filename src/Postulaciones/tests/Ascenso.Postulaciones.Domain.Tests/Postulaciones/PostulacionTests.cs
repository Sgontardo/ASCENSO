using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class PostulacionTests
{
    private static readonly DateTimeOffset Ahora = new(2038, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Universidad = Guid.NewGuid();
    private static readonly Guid Carrera = Guid.NewGuid();

    [Theory]
    [InlineData(EstadoPostulacion.EnPreparacion, EstadoPostulacion.Recibida, true)]
    [InlineData(EstadoPostulacion.EnPreparacion, EstadoPostulacion.EnEvaluacion, false)]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.EnPreparacion, false)]
    [InlineData(EstadoPostulacion.Retirada, EstadoPostulacion.Recibida, false)]
    public void Transicionar_EtapasDePostulacion_NoPermiteSaltos(EstadoPostulacion origen, EstadoPostulacion destino, bool permite) =>
        Assert.Equal(permite, TransicionesDePostulacion.Permite(origen, destino));

    [Fact]
    public void Enviar_ConAcumulacionYObligatorios_ConservaCopia()
    {
        var perfil = Perfil(Carrera);
        var ciclo = Ciclo();
        var beca = Guid.NewGuid();
        var borrador = Postulacion.Iniciar(perfil, ciclo, beca, Ahora).Valor;
        var persistida = CargarObligatorio(borrador);
        var resultado = persistida.Enviar(perfil, ciclo, NumeroPostulacion.Crear(2038, 7), Ahora);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadoPostulacion.Recibida, persistida.Estado);
        Assert.Equal("POS-2038-000007", persistida.Numero);
        Assert.Equal(beca, persistida.BecaAcumuladaId);
        Assert.Equal(Carrera, persistida.Copia!.CarreraId);
        Assert.Equal(EstadoPostulacion.EnPreparacion, persistida.UltimoCambio!.Anterior);
        Assert.Equal("Postulacion.YaRecibida", persistida.ValidarEnvio(perfil, ciclo, Ahora).Error.Codigo);
    }

    [Fact]
    public void ActualizarPerfil_PostulacionRecibida_ConservaCarreraOriginal_CA016()
    {
        var perfil = Perfil(Carrera);
        var ciclo = Ciclo();
        var postulacion = CargarObligatorio(Postulacion.Iniciar(perfil, ciclo, null, Ahora).Valor);
        Assert.True(postulacion.Enviar(perfil, ciclo, NumeroPostulacion.Crear(2038, 8), Ahora).EsExitoso);
        var carreraNueva = Guid.NewGuid();

        perfil.Actualizar(new DatosPerfilPostulante(perfil.Identificacion, perfil.Contacto,
            DatosAcademicos.Crear(new(Universidad), new(carreraNueva), "2038-1", CondicionAcademica.Admitido).Valor,
            perfil.Socioeconomicos), Ahora.AddMinutes(1));

        Assert.Equal(carreraNueva, perfil.Academicos.CarreraId.Valor);
        Assert.Equal(Carrera, postulacion.Copia!.CarreraId);
    }

    [Fact]
    public void Enviar_CarreraDocumentosYCierre_RevalidaReglas()
    {
        var perfil = Perfil(Carrera);
        var ciclo = Ciclo();
        var borrador = Postulacion.Iniciar(perfil, ciclo, null, Ahora).Valor;
        Assert.Equal("Postulacion.FaltanObligatorios", borrador.ValidarEnvio(perfil, ciclo, Ahora).Error.Codigo);

        var cargada = CargarObligatorio(borrador);
        Assert.Equal("Postulacion.NoElegible", cargada.ValidarEnvio(Perfil(Guid.NewGuid()), ciclo, Ahora).Error.Codigo);
        Assert.Equal("Postulacion.FueraDeVentana", cargada.ValidarEnvio(perfil, ciclo, ciclo.Ventana.Cierre).Error.Codigo);
        Assert.Equal(EstadoPostulacion.EnPreparacion, cargada.Estado);
        Assert.Null(cargada.Copia);
    }

    private static CicloPostulacion Ciclo() => CicloPostulacion.Publicar(Guid.NewGuid(), "Vigente", "2038-1",
        VentanaCiclo.Crear(Ahora, Ahora.AddHours(1), Ahora.AddDays(1), Ahora).Valor, Cupo.Crear(5, 5).Valor,
        CriteriosAdicionales.Crear(null, null).Valor, [new("ConstanciaAcademica", true), new("Referencia", false)],
        new([Universidad], [Carrera], "Total", "4 periodos", [new(Universidad, [Carrera])]), Ahora, true).Valor;

    private static Postulante Perfil(Guid carrera) => Postulante.Registrar(CuentaId.Crear("cuenta").Valor,
        new(Identificacion.Crear("V", "12345678").Valor, DatosDeContacto.Crear("perfil@correo.com", "04121234567", "Dirección").Valor,
            DatosAcademicos.Crear(new(Universidad), new(carrera), "2038-1", CondicionAcademica.Admitido).Valor,
            DatosSocioeconomicos.Crear(50, 2).Valor), Ahora).Valor;

    private static Postulacion CargarObligatorio(Postulacion p) => Postulacion.Restaurar(p.Id, p.PostulanteId, p.CicloId,
        p.ProgramaId, p.BecaAcumuladaId, p.Estado, null, null,
        p.Documentos.Select(d => d with { Cargado = d.Obligatorio }).ToArray());
}
