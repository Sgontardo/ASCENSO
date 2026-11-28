using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Domain.Universidades.Events;

namespace Ascenso.Programas.Domain.Tests.Universidades;

/// <summary>
/// HU-30 tarea 2.3: agregado UniversidadAliada (CA-30.1, CA-30.3, CA-30.4, FA-2 a FA-5, reglas implícitas RI-30.1 a
/// RI-30.6, cambio de datos bancarios con OTP).
/// </summary>
public class UniversidadAliadaTests
{
    // 2026-06-15 12:00 hora de Caracas
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid Periodo = Guid.NewGuid();

    internal static ReferenciaDeArchivo Documento() => ReferenciaDeArchivo.Crear("convenios/u/convenio.pdf", "application/pdf", 2048).Valor;

    internal static NuevoConvenio Convenio(int inicio = 2026, int fin = 2028) => new(
        ResumenDelConvenio.Crear("Convenio marco de becas").Valor,
        Documento(),
        VigenciaDelConvenio.Crear(new DateOnly(inicio, 1, 1), new DateOnly(fin, 12, 31)).Valor);

    internal static CarreraConCosto Carrera(string nombre, decimal costo = 1_200m, Guid? periodo = null)
        => new(NombreDeCarrera.Crear(nombre).Valor, periodo ?? Periodo, Dinero.Crear(costo).Valor);

    internal static NuevaUniversidad Datos(NuevoConvenio? convenio = null, params CarreraConCosto[] carreras) => new(
        NombreDeUniversidad.Crear("Universidad Católica Andrés Bello").Valor,
        IdentificacionLegal.Crear("J-00012345-0").Valor,
        convenio ?? Convenio(),
        carreras.Length > 0 ? carreras : [Carrera("Ingeniería Informática"), Carrera("Derecho")],
        ContactoDesignado.Crear("María Gómez", "Coordinadora de becas", "becas@ucab.edu.ve", "0212-4074444").Valor,
        DatosBancariosDeLaUniversidad.Crear("Banco Mercantil", TipoDeCuenta.Corriente, "01050123450000001234", "UCAB").Valor,
        null);

    internal static UniversidadAliada Registrada(NuevoConvenio? convenio = null, DateTimeOffset? ahora = null)
    {
        var u = UniversidadAliada.Registrar(Datos(convenio), ahora ?? Ahora).Valor;
        u.LimpiarEventos();
        return u;
    }

    private static ComprobanteOtp Otp(string? proposito = null)
        => ComprobanteOtp.Crear(proposito ?? UniversidadAliada.PropositoCambioDeDatosBancarios, "huella", Ahora);

    // ── Registro ──────────────────────────────────────────────────────────────

    [Fact]
    public void CA301_RegistroValido_ConvenioVigenteConDosCarrerasYDosCostos()
    {
        var u = UniversidadAliada.Registrar(Datos(), Ahora).Valor;

        u.ConvenioVigente!.Estado.Should().Be(EstadoConvenio.Vigente);
        u.CarrerasActivas.Should().HaveCount(2);
        u.Costos.Should().HaveCount(2).And.OnlyContain(c => c.Monto.Valor == 1_200m && c.PeriodoAcademicoId == Periodo);
        u.Costos.Select(c => c.CarreraId).Should().BeEquivalentTo(u.Carreras.Select(c => c.Id));
        u.EstaDisponibleEn(FechaDeCaracas.De(Ahora)).Should().BeTrue();
        var e = u.EventosDominio.OfType<UniversidadAliadaRegistrada>().Single();
        e.UniversidadId.Should().Be(u.Id);
        e.Carreras.Select(c => c.Nombre).Should().BeEquivalentTo("Ingeniería Informática", "Derecho");
        e.Inicio.Should().Be(new DateOnly(2026, 1, 1));
    }

    [Fact]
    public void CA303_SinCarreras_SeRechaza()
    {
        var datos = Datos() with { Carreras = [] };

        UniversidadAliada.Registrar(datos, Ahora).Error.Should().Be(ConvenioErrors.SinCarreras);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void FA2_CostoNoPositivo_SeRechaza(decimal costo)
    {
        UniversidadAliada.Registrar(Datos(null, Carrera("Derecho", costo)), Ahora).Error.Should().Be(CostoErrors.MontoInvalido);
    }

    [Fact]
    public void CostoSinPeriodo_SeRechaza()
    {
        UniversidadAliada.Registrar(Datos(null, Carrera("Derecho", 100m, Guid.Empty)), Ahora).Error
            .Should().Be(CostoErrors.PeriodoRequerido);
    }

    [Fact]
    public void RI301_ConvenioYaVencido_SeRechaza()
    {
        UniversidadAliada.Registrar(Datos(Convenio(2020, 2025)), Ahora).Error.Should().Be(ConvenioErrors.YaVencido);
    }

    [Fact]
    public void RI302_InicioFuturo_VigentePeroNoDisponibleHastaSuInicio()
    {
        var u = Registrada(Convenio(2027, 2029));

        u.ConvenioVigente!.Estado.Should().Be(EstadoConvenio.Vigente);
        u.EstaDisponibleEn(FechaDeCaracas.De(Ahora)).Should().BeFalse();
        u.EstaDisponibleEn(new DateOnly(2027, 1, 1)).Should().BeTrue();
    }

    [Fact]
    public void RI304_CarrerasConElMismoNombre_SeRechazan()
    {
        UniversidadAliada.Registrar(Datos(null, Carrera("Derecho"), Carrera("derecho ")), Ahora).Error
            .Should().Be(CarreraErrors.Repetida);
    }

    // ── Renovación (FA-3) ─────────────────────────────────────────────────────

    [Fact]
    public void FA3_RenovarConvenioVencido_NuevoVigenteYElAnteriorEnElHistorial()
    {
        var u = Registrada(Convenio(2026, 2026));
        var diaSiguiente = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        u.VencerSiCorresponde([], diaSiguiente);
        var anterior = u.ConvenioVigente;
        anterior.Should().BeNull();

        var r = u.RenovarConvenio(Convenio(2027, 2029), diaSiguiente);

        r.EsExito.Should().BeTrue();
        u.Convenios.Should().HaveCount(2);
        u.Convenios.Count(c => c.Estado == EstadoConvenio.Vigente).Should().Be(1);
        u.EstaDisponibleEn(new DateOnly(2027, 1, 1)).Should().BeTrue();
        u.EventosDominio.OfType<ConvenioRenovado>().Single().ConvenioAnteriorId.Should().BeNull();
    }

    [Fact]
    public void RI303_RenovarConUnoVigente_ElAnteriorPasaAVencido()
    {
        var u = Registrada();
        var anteriorId = u.ConvenioVigente!.Id;

        u.RenovarConvenio(Convenio(2026, 2030), Ahora).EsExito.Should().BeTrue();

        u.Convenios.Single(c => c.Id == anteriorId).Estado.Should().Be(EstadoConvenio.Vencido);
        u.Convenios.Count(c => c.Estado == EstadoConvenio.Vigente).Should().Be(1);
        u.EventosDominio.OfType<ConvenioRenovado>().Single().ConvenioAnteriorId.Should().Be(anteriorId);
        u.EventosDominio.OfType<ConvenioVencido>().Should().BeEmpty();
    }

    [Fact]
    public void RI301_RenovarConConvenioYaVencido_SeRechaza()
    {
        Registrada().RenovarConvenio(Convenio(2020, 2025), Ahora).Error.Should().Be(ConvenioErrors.YaVencido);
    }

    // ── Carreras (FA-4) ───────────────────────────────────────────────────────

    [Fact]
    public void FA4_AgregarCarreraConSuCosto()
    {
        var u = Registrada();

        var r = u.AgregarCarrera(Carrera("Ingeniería Civil", 1_500m), Ahora);

        r.EsExito.Should().BeTrue();
        var carrera = u.CarrerasActivas.Single(c => c.Nombre.Valor == "Ingeniería Civil");
        u.Costos.Should().Contain(c => c.CarreraId == carrera.Id && c.Monto.Valor == 1_500m);
        u.EventosDominio.OfType<CarreraDelConvenioAgregada>().Single().CarreraId.Should().Be(carrera.Id);
    }

    [Fact]
    public void FA4_AgregarCarreraConCostoInvalido_SeRechaza()
    {
        Registrada().AgregarCarrera(Carrera("Ingeniería Civil", 0m), Ahora).Error.Should().Be(CostoErrors.MontoInvalido);
    }

    [Fact]
    public void RI304_AgregarCarreraActivaRepetida_SeRechaza()
    {
        Registrada().AgregarCarrera(Carrera("DERECHO"), Ahora).Error.Should().Be(CarreraErrors.Repetida);
    }

    [Fact]
    public void FA4_RetirarCarrera_DejaDeEstarActiva()
    {
        var u = Registrada();
        var derecho = u.CarrerasActivas.Single(c => c.Nombre.Valor == "Derecho");

        u.RetirarCarrera(derecho.Id, Ahora).EsExito.Should().BeTrue();

        u.CarrerasActivas.Should().NotContain(c => c.Id == derecho.Id);
        u.Carreras.Single(c => c.Id == derecho.Id).RetiradaEn.Should().Be(Ahora);
        u.EventosDominio.OfType<CarreraDelConvenioRetirada>().Single().CarreraId.Should().Be(derecho.Id);
    }

    [Fact]
    public void RI304_CarreraRetirada_PuedeVolverAAgregarseComoNueva()
    {
        var u = Registrada();
        var derecho = u.CarrerasActivas.Single(c => c.Nombre.Valor == "Derecho");
        u.RetirarCarrera(derecho.Id, Ahora);

        u.AgregarCarrera(Carrera("Derecho", 1_300m, Guid.NewGuid()), Ahora).EsExito.Should().BeTrue();

        u.CarrerasActivas.Single(c => c.Nombre.Valor == "Derecho").Id.Should().NotBe(derecho.Id);
    }

    [Fact]
    public void RI306_RetirarLaUltimaCarreraActiva_SeRechaza()
    {
        var u = UniversidadAliada.Registrar(Datos(null, Carrera("Derecho")), Ahora).Valor;

        u.RetirarCarrera(u.CarrerasActivas.Single().Id, Ahora).Error.Should().Be(ConvenioErrors.SinCarreras);
    }

    [Fact]
    public void RetirarCarreraInexistenteORetirada_NoEncontrada()
    {
        var u = Registrada();
        var derecho = u.CarrerasActivas.Single(c => c.Nombre.Valor == "Derecho");
        u.RetirarCarrera(derecho.Id, Ahora);

        u.RetirarCarrera(derecho.Id, Ahora).Error.Should().Be(CarreraErrors.NoEncontrada);
        u.RetirarCarrera(Guid.NewGuid(), Ahora).Error.Should().Be(CarreraErrors.NoEncontrada);
    }

    // ── Vencimiento (CA-30.4, FA-5) ───────────────────────────────────────────

    [Fact]
    public void CA304_AlDiaSiguienteDelFin_QuedaVencidoConLosProgramasQueLaUsan()
    {
        var u = Registrada(Convenio(2026, 2026));
        var programas = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var primeroDeEnero = new DateTimeOffset(2027, 1, 1, 4, 5, 0, TimeSpan.Zero); // 00:05 en Caracas

        u.VencerSiCorresponde(programas, primeroDeEnero).EsExito.Should().BeTrue();

        u.ConvenioVigente.Should().BeNull();
        u.Convenios.Single().Estado.Should().Be(EstadoConvenio.Vencido);
        u.EstaDisponibleEn(new DateOnly(2027, 1, 1)).Should().BeFalse();
        var e = u.EventosDominio.OfType<ConvenioVencido>().Single();
        e.ProgramaIds.Should().Equal(programas);
        e.Fin.Should().Be(new DateOnly(2026, 12, 31));
    }

    [Fact]
    public void CA304_ElUltimoDiaDeVigencia_NoVence()
    {
        var u = Registrada(Convenio(2026, 2026));
        var ultimoDia = new DateTimeOffset(2027, 1, 1, 3, 0, 0, TimeSpan.Zero); // 23:00 del 31-dic en Caracas

        u.VencerSiCorresponde([], ultimoDia);

        u.ConvenioVigente.Should().NotBeNull();
        u.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void Vencimiento_EsIdempotente()
    {
        var u = Registrada(Convenio(2026, 2026));
        var despues = new DateTimeOffset(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
        u.VencerSiCorresponde([], despues);
        u.LimpiarEventos();

        u.VencerSiCorresponde([], despues).EsExito.Should().BeTrue();

        u.EventosDominio.Should().BeEmpty();
    }

    // ── Datos bancarios con OTP ───────────────────────────────────────────────

    [Fact]
    public void CambiarDatosBancarios_ConComprobanteDelProposito_CambiaYRegistraEnmascarado()
    {
        var u = Registrada();
        var nuevos = DatosBancariosDeLaUniversidad.Crear("Banesco", TipoDeCuenta.Ahorro, "01340000000000009876", "UCAB").Valor;

        u.CambiarDatosBancarios(nuevos, Otp(), Ahora).EsExito.Should().BeTrue();

        u.DatosBancarios.Should().Be(nuevos);
        var e = u.EventosDominio.OfType<DatosBancariosDeLaUniversidadCambiados>().Single();
        e.CuentaEnmascarada.Should().Be("****9876");
        e.Banco.Should().Be("Banesco");
    }

    [Fact]
    public void CambiarDatosBancarios_SinComprobanteODeOtroProposito_SeRechaza()
    {
        var u = Registrada();
        var nuevos = DatosBancariosDeLaUniversidad.Crear("Banesco", TipoDeCuenta.Ahorro, "01340000000000009876", "UCAB").Valor;

        u.CambiarDatosBancarios(nuevos, null, Ahora).Error.Should().Be(UniversidadErrors.OtpRequerido);
        u.CambiarDatosBancarios(nuevos, Otp("OtraOperacion"), Ahora).Error.Should().Be(UniversidadErrors.OtpRequerido);
        u.DatosBancarios.CuentaEnmascarada.Should().Be("****1234");
    }

    // ── Concurrencia ──────────────────────────────────────────────────────────

    [Fact]
    public void Version_SubeConCadaCambio()
    {
        var u = Registrada();
        var inicial = u.Version;

        u.AgregarCarrera(Carrera("Ingeniería Civil"), Ahora);
        u.RenovarConvenio(Convenio(2026, 2030), Ahora);

        u.Version.Should().Be(inicial + 2);
    }

    [Fact]
    public void IdentificacionDuplicada_LlevaElIdExistente()
    {
        var id = Guid.NewGuid();

        UniversidadErrors.IdentificacionDuplicada(id).Detalles.Should()
            .ContainSingle(d => d.Codigo == "universidadExistenteId" && d.Elemento == id.ToString());
        UniversidadErrors.IdentificacionDuplicada(null).Detalles.Should().BeNull();
    }
}
