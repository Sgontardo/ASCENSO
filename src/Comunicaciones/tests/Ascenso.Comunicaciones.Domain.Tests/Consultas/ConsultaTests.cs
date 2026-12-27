using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;

namespace Ascenso.Comunicaciones.Domain.Tests.Consultas;

public class ConsultaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly UsuarioId Cuenta = new(Guid.NewGuid());
    private static readonly UsuarioId Coordinador = new(Guid.NewGuid());

    private static Consulta Abrir(Guid? idCliente = null) =>
        Consulta.Abrir(new Solicitante(Cuenta, TipoDeSolicitante.Postulante, Guid.NewGuid(), null),
            new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, Guid.NewGuid(), Guid.NewGuid()),
            "Documento pendiente", "¿Qué documento me falta?", null, idCliente, Ahora).Valor;

    [Fact]
    public void Abrir_QuedaAbiertaConElPrimerMensajeYElEvento()
    {
        var consulta = Abrir();
        consulta.Estado.Should().Be(EstadoDeConsulta.Abierta);
        consulta.Mensajes.Should().ContainSingle().Which.EsDelSolicitante.Should().BeTrue();
        consulta.EventosPendientes.Should().ContainSingle(e => e is ConsultaAbierta);
    }

    [Theory]
    [InlineData("ab", "texto")]
    [InlineData("Asunto válido", "   ")]
    public void Abrir_ValidaAsuntoYTexto(string asunto, string texto) =>
        Consulta.Abrir(new Solicitante(Cuenta, TipoDeSolicitante.Postulante, Guid.NewGuid(), null),
                new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, Guid.NewGuid(), Guid.NewGuid()), asunto, texto, null, null, Ahora)
            .Error.Codigo.Should().StartWith("Validacion.");

    [Fact]
    public void Abrir_AsuntoDeTresCaracteresExactos_SeAcepta()
    {
        // Arrange
        var solicitante = new Solicitante(Cuenta, TipoDeSolicitante.Postulante, Guid.NewGuid(), null);
        var expediente = new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, Guid.NewGuid(), Guid.NewGuid());

        // Act
        var resultado = Consulta.Abrir(solicitante, expediente, "ABC", "Consulta válida", null, null, Ahora);

        // Assert
        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Asunto.Should().Be("ABC");
    }

    [Fact]
    public void Abrir_RechazaUnMensajeDeMasDe4000Caracteres() =>
        Consulta.Abrir(new Solicitante(Cuenta, TipoDeSolicitante.Postulante, Guid.NewGuid(), null),
                new ReferenciaDeExpediente(TipoDeExpediente.Beca, Guid.NewGuid(), Guid.NewGuid()), "Asunto", new string('a', 4001), null, null, Ahora)
            .Error.Should().Be(ConsultasErrors.MensajeMuyLargo);

    [Fact]
    public void Responder_LaDejaRespondidaYEscribirElSolicitanteLaReabre()
    {
        var consulta = Abrir();
        consulta.Responder(Coordinador, "Coordinador", "Le falta la constancia.", null, null, Ahora.AddHours(1)).EsExito.Should().BeTrue();
        consulta.Estado.Should().Be(EstadoDeConsulta.Respondida);

        consulta.EscribirComoSolicitante(Cuenta, "Gracias, ¿y el plazo?", null, null, Ahora.AddDays(3)).EsExito.Should().BeTrue();
        consulta.Estado.Should().Be(EstadoDeConsulta.Abierta);
        consulta.EsperandoDesde.Should().Be(Ahora.AddDays(3));
        consulta.EventosPendientes.Should().Contain(e => e is ConsultaReabierta);
    }

    [Fact]
    public void EscribirConElMismoIdCliente_NoDuplicaElMensaje()
    {
        var consulta = Abrir();
        var idCliente = Guid.NewGuid();
        var primero = consulta.EscribirComoSolicitante(Cuenta, "Hola", null, idCliente, Ahora).Valor;
        var reintento = consulta.EscribirComoSolicitante(Cuenta, "Hola", null, idCliente, Ahora.AddSeconds(5)).Valor;
        reintento.Id.Should().Be(primero.Id);
        consulta.Mensajes.Should().HaveCount(2);
    }

    [Fact]
    public void Cerrada_NoAdmiteMensajesNiRespuestas()
    {
        var consulta = Abrir();
        consulta.Cerrar(Cuenta, porElSolicitante: true, Ahora).EsExito.Should().BeTrue();
        consulta.EscribirComoSolicitante(Cuenta, "Una más", null, null, Ahora).Error.Should().Be(ConsultasErrors.Cerrada);
        consulta.Responder(Coordinador, "Coordinador", "Respuesta", null, null, Ahora).Error.Should().Be(ConsultasErrors.Cerrada);
        consulta.Cerrar(Coordinador, porElSolicitante: false, Ahora).Error.Should().Be(ConsultasErrors.Cerrada);
    }

    [Fact]
    public void OtroUsuario_NoPuedeEscribirComoSolicitanteNiCerrarComoTal()
    {
        var consulta = Abrir();
        var otro = new UsuarioId(Guid.NewGuid());
        consulta.EscribirComoSolicitante(otro, "Hola", null, null, Ahora).Error.Should().Be(Error.AccesoDenegado);
        consulta.Cerrar(otro, porElSolicitante: true, Ahora).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public void Derivar_SoloAlAdministradorFinancieroYUnaSolaVez()
    {
        var consulta = Abrir();
        consulta.Derivar("Direccion", Coordinador, Ahora).Error.Should().Be(ConsultasErrors.DerivacionInvalida);
        consulta.Derivar(Consulta.RolAdministradorFinanciero, Coordinador, Ahora).EsExito.Should().BeTrue();
        consulta.Derivar(Consulta.RolAdministradorFinanciero, Coordinador, Ahora).EsExito.Should().BeTrue();
        consulta.DerivadaA.Should().Be(Consulta.RolAdministradorFinanciero);
        consulta.EventosPendientes.OfType<ConsultaDerivada>().Should().ContainSingle();
    }

    [Fact]
    public void DetectarSinRespuesta_AvisaUnaVezPorAperturaYSoloPasadoElLimite()
    {
        var consulta = Abrir();
        consulta.DetectarSinRespuesta(2, limite: 2, Ahora).Should().BeFalse("igual al límite todavía no se pasó");
        consulta.DetectarSinRespuesta(3, limite: 2, Ahora).Should().BeTrue();
        consulta.DetectarSinRespuesta(4, limite: 2, Ahora).Should().BeFalse("ya se avisó en esta apertura");

        consulta.Responder(Coordinador, "Coordinador", "Listo", null, null, Ahora);
        consulta.EscribirComoSolicitante(Cuenta, "Otra duda", null, null, Ahora);
        consulta.DetectarSinRespuesta(3, limite: 2, Ahora).Should().BeTrue("se reabrió y vuelve a contar");
    }
}

public class CalendarioHabilTests
{
    [Fact]
    public void DeViernesALunes_EsUnDiaHabil() =>
        CalendarioHabil.DiasHabilesEntre(new DateTime(2026, 12, 4, 10, 0, 0), new DateTime(2026, 12, 7, 10, 0, 0)).Should().Be(1);

    [Fact]
    public void AntesDeLaMismaHora_NoCuentaElDia() =>
        CalendarioHabil.DiasHabilesEntre(new DateTime(2026, 12, 7, 10, 0, 0), new DateTime(2026, 12, 8, 9, 59, 0)).Should().Be(0);

    [Fact]
    public void UnaSemanaCompleta_SonCincoDias() =>
        CalendarioHabil.DiasHabilesEntre(new DateTime(2026, 12, 7, 10, 0, 0), new DateTime(2026, 12, 14, 10, 0, 0)).Should().Be(5);

    [Fact]
    public void UnFeriadoEntreSemana_NoCuentaComoDiaHabil()
    {
        var feriados = new HashSet<DateOnly> { new(2026, 12, 9) };

        CalendarioHabil.DiasHabilesEntre(new DateTime(2026, 12, 7, 10, 0, 0), new DateTime(2026, 12, 14, 10, 0, 0), feriados)
            .Should().Be(4);
    }

    [Fact]
    public void PlazoDeRespuesta_FeriadoEnSabado_NoDescuentaDosVeces()
    {
        var feriados = new HashSet<DateOnly> { new(2026, 12, 12) };

        CalendarioHabil.DiasHabilesEntre(new DateTime(2026, 12, 7, 10, 0, 0), new DateTime(2026, 12, 14, 10, 0, 0), feriados)
            .Should().Be(5);
    }
}

public class AdjuntoDeMensajeTests
{
    private static readonly byte[] Pdf = "%PDF-1.7 contenido"u8.ToArray();

    [Fact]
    public void UnPdfValido_SeAceptaConSuTipo() =>
        AdjuntoDeMensaje.Crear("constancia.pdf", Pdf, 1024).Valor.TipoDeContenido.Should().Be("application/pdf");

    [Fact]
    public void UnaExtensionPermitidaConOtroContenido_SeRechaza() =>
        AdjuntoDeMensaje.Crear("falso.pdf", "MZ ejecutable"u8.ToArray(), 1024).Error.Should().Be(ConsultasErrors.AdjuntoInvalido);

    [Fact]
    public void OtraExtension_SeRechaza() =>
        AdjuntoDeMensaje.Crear("hoja.docx", Pdf, 1024).Error.Should().Be(ConsultasErrors.AdjuntoInvalido);

    [Fact]
    public void MasGrandeQueElMaximo_SeRechaza() =>
        AdjuntoDeMensaje.Crear("constancia.pdf", Pdf, 4).Error.Should().Be(ConsultasErrors.AdjuntoMuyGrande);
}
