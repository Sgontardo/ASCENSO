namespace Ascenso.Programas.Domain.Tests.Programas.Aportes;

/// <summary>
/// HU-29 tarea 2.5: aportes completos e inmutables y ajustes (CA-29.2, CA-29.4, CA-29.5, FA-3, FA-4).
/// </summary>
public class AportesYAjustesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid PeriodoInicio = Guid.NewGuid();
    private static readonly Guid Periodo2027 = Guid.NewGuid();
    private static readonly Guid Finanzas = Guid.NewGuid();
    private static readonly Guid DonanteA = Guid.NewGuid();

    private static Dinero D(decimal v) => Dinero.Crear(v).Valor;

    private static ProgramaDeBeca Programa(params decimal[] aportesIniciales)
    {
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Excelencia").Valor, null, PeriodoInicio, Cobertura.Total(),
            Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            (aportesIniciales.Length == 0 ? [50_000m] : aportesIniciales).Select(m => new NuevoAporte(DonanteA, D(m))),
            Ahora).Valor;
        programa.LimpiarEventos();
        return programa;
    }

    private static NuevoAporte Aporte(decimal monto = 10_000m, Guid? periodo = null, DateTimeOffset? fecha = null,
        string? referencia = "Acuerdo 2026-15")
        => new(DonanteA, D(monto), periodo ?? Periodo2027, fecha ?? Ahora.AddDays(-1), referencia);

    private static MontoDeAjuste M(decimal v) => MontoDeAjuste.Crear(v).Valor;
    private static Justificacion J(string texto = "Error de transcripción en el acuerdo") => Justificacion.Crear(texto).Valor;

    // ── Aportes iniciales (HU-26) ─────────────────────────────────────────────

    [Fact]
    public void Registrar_AportesInicialesConPeriodoDeInicioFechaYReferenciaEstandar()
    {
        var aporte = Programa().Aportes.Single();

        aporte.PeriodoAcademicoId.Should().Be(PeriodoInicio);
        aporte.FechaDelAporte.Should().Be(Ahora);
        aporte.ReferenciaDelAcuerdo.Should().Be(Ascenso.Programas.Domain.Programas.Aporte.ReferenciaDelRegistroInicial);
    }

    // ── CA-29.2: registrar aporte ─────────────────────────────────────────────

    [Fact]
    public void RegistrarAporte_CA292_SumaAlPresupuestoYRegistraAporteRegistrado()
    {
        var programa = Programa(50_000m);

        var r = programa.RegistrarAporte(Aporte(10_000m), Finanzas, Ahora);

        r.EsExito.Should().BeTrue();
        programa.PresupuestoTotal.Valor.Should().Be(60_000m);
        programa.Disponible.Valor.Should().Be(60_000m);
        var aporte = programa.Aportes.Last();
        aporte.PeriodoAcademicoId.Should().Be(Periodo2027);
        aporte.FechaDelAporte.Should().Be(Ahora.AddDays(-1));
        aporte.ReferenciaDelAcuerdo.Should().Be("Acuerdo 2026-15");
        aporte.RegistradoPor.Should().Be(Finanzas);
        var evento = programa.EventosDominio.Should().ContainSingle().Which.Should().BeOfType<AporteRegistrado>().Subject;
        evento.AporteId.Should().Be(aporte.Id);
        evento.DonanteId.Should().Be(DonanteA);
        evento.PeriodoAcademicoId.Should().Be(Periodo2027);
        evento.Monto.Should().Be(10_000m);
        evento.PresupuestoTotal.Should().Be(60_000m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void RegistrarAporte_FA3_MontoCeroONegativo_EsFallo(decimal monto)
    {
        var programa = Programa();

        programa.RegistrarAporte(Aporte(monto), Finanzas, Ahora).Error.Should().Be(AporteErrors.MontoInvalido);
        programa.Aportes.Should().HaveCount(1);
    }

    [Fact]
    public void RegistrarAporte_FechaFutura_EsFallo()
    {
        Programa().RegistrarAporte(Aporte(fecha: Ahora.AddDays(1)), Finanzas, Ahora).Error.Should().Be(AporteErrors.FechaFutura);
    }

    [Fact]
    public void RegistrarAporte_FechaDeHoy_EsValida()
    {
        Programa().RegistrarAporte(Aporte(fecha: Ahora), Finanzas, Ahora).EsExito.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void RegistrarAporte_SinReferencia_EsFallo(string? referencia)
    {
        Programa().RegistrarAporte(Aporte(referencia: referencia), Finanzas, Ahora).Error.Should().Be(AporteErrors.ReferenciaInvalida);
    }

    [Fact]
    public void RegistrarAporte_ReferenciaDeMasDe200Caracteres_EsFallo()
    {
        Programa().RegistrarAporte(Aporte(referencia: new string('r', 201)), Finanzas, Ahora).Error.Should().Be(AporteErrors.ReferenciaInvalida);
    }

    [Fact]
    public void RegistrarAporte_SinPeriodoNiFecha_EsFallo()
    {
        var programa = Programa();

        programa.RegistrarAporte(new NuevoAporte(DonanteA, D(100m), null, Ahora, "Ref"), Finanzas, Ahora).Error
            .Should().Be(AporteErrors.PeriodoRequerido);
        programa.RegistrarAporte(new NuevoAporte(DonanteA, D(100m), Periodo2027, null, "Ref"), Finanzas, Ahora).Error
            .Should().Be(AporteErrors.FechaRequerida);
    }

    [Fact]
    public void AgregarAporte_HU26_CompletaLosDatosYTambienRegistraElEvento()
    {
        var programa = Programa();

        programa.AgregarAporte(new NuevoAporte(DonanteA, D(1_000m)), Ahora).EsExito.Should().BeTrue();

        programa.Aportes.Last().PeriodoAcademicoId.Should().Be(PeriodoInicio);
        programa.EventosDominio.Should().ContainSingle().Which.Should().BeOfType<AporteRegistrado>();
    }

    [Fact]
    public void Registrar_AporteInicialEnCero_SigueSiendoSinAportes_HU26()
    {
        var r = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca").Valor, null, PeriodoInicio, Cobertura.Total(),
            Cupo.Crear(1).Valor, DuracionEnPeriodos.Crear(1).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(DonanteA, D(0m))], Ahora);

        r.Error.Should().Be(ProgramaErrors.SinAportes);
    }

    // ── FA-4: ajustes ─────────────────────────────────────────────────────────

    [Fact]
    public void RegistrarAjuste_FA4_NegativoBajaElTotalYElAporteNoCambia()
    {
        var programa = Programa(50_000m);
        programa.RegistrarAporte(Aporte(10_000m), Finanzas, Ahora);
        var aporte = programa.Aportes.Last();
        programa.LimpiarEventos();

        var r = programa.RegistrarAjuste(aporte.Id, M(-2_000m), J(), Finanzas, Ahora);

        r.EsExito.Should().BeTrue();
        aporte.Monto.Valor.Should().Be(10_000m);
        programa.PresupuestoTotal.Valor.Should().Be(58_000m);
        var ajuste = programa.Ajustes.Should().ContainSingle().Subject;
        ajuste.AporteOriginalId.Should().Be(aporte.Id);
        ajuste.Monto.Valor.Should().Be(-2_000m);
        ajuste.Justificacion.Valor.Should().Be("Error de transcripción en el acuerdo");
        ajuste.RegistradoPor.Should().Be(Finanzas);
        var evento = programa.EventosDominio.Should().ContainSingle().Which.Should().BeOfType<AporteAjustado>().Subject;
        evento.AjusteId.Should().Be(ajuste.Id);
        evento.AporteOriginalId.Should().Be(aporte.Id);
        evento.Monto.Should().Be(-2_000m);
        evento.Justificacion.Should().Be("Error de transcripción en el acuerdo");
        evento.PresupuestoTotal.Should().Be(58_000m);
    }

    [Fact]
    public void RegistrarAjuste_Positivo_SubeElTotal()
    {
        var programa = Programa(10_000m);

        programa.RegistrarAjuste(programa.Aportes.Single().Id, M(500m), J(), Finanzas, Ahora);

        programa.PresupuestoTotal.Valor.Should().Be(10_500m);
        programa.NetoDelAporte(programa.Aportes.Single().Id).Valor.Should().Be(10_500m);
    }

    [Fact]
    public void RegistrarAjuste_AporteAjeno_EsFallo()
    {
        Programa().RegistrarAjuste(Guid.NewGuid(), M(-10m), J(), Finanzas, Ahora).Error.Should().Be(AporteErrors.Inexistente);
    }

    [Fact]
    public void RegistrarAjuste_CA295_DisponibleInsuficiente_EsFalloSinCambios()
    {
        var programa = Programa(5_000m);

        var r = programa.RegistrarAjuste(programa.Aportes.Single().Id, M(-8_000m), J(), Finanzas, Ahora);

        r.Error.Should().Be(ProgramaErrors.DisponibleInsuficiente);
        programa.PresupuestoTotal.Valor.Should().Be(5_000m);
        programa.Ajustes.Should().BeEmpty();
        programa.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void RegistrarAjuste_DejaElDisponibleExactamenteEnCero_EsValido()
    {
        var programa = Programa(5_000m);

        programa.RegistrarAjuste(programa.Aportes.Single().Id, M(-5_000m), J(), Finanzas, Ahora).EsExito.Should().BeTrue();

        programa.Disponible.Valor.Should().Be(0m);
    }

    [Fact]
    public void RegistrarAjuste_NetoDelAporteNegativo_EsFallo()
    {
        // Regla implícita (design, decisión 3): no se corrige un aporte por más de lo aportado.
        var programa = Programa(10_000m, 2_000m);
        var aporteDe2000 = programa.Aportes.Single(a => a.Monto.Valor == 2_000m);

        programa.RegistrarAjuste(aporteDe2000.Id, M(-3_000m), J(), Finanzas, Ahora).Error.Should().Be(AporteErrors.NetoNegativo);
    }

    [Fact]
    public void RegistrarAjuste_ConsideraLosAjustesAnteriores()
    {
        var programa = Programa(10_000m, 2_000m);
        var aporte = programa.Aportes.Single(a => a.Monto.Valor == 2_000m);
        programa.RegistrarAjuste(aporte.Id, M(-1_500m), J(), Finanzas, Ahora);

        programa.RegistrarAjuste(aporte.Id, M(-600m), J(), Finanzas, Ahora).Error.Should().Be(AporteErrors.NetoNegativo);
        programa.RegistrarAjuste(aporte.Id, M(-500m), J(), Finanzas, Ahora).EsExito.Should().BeTrue();
        programa.NetoDelAporte(aporte.Id).Valor.Should().Be(0m);
    }

    [Fact]
    public void Version_SubeConAportesYAjustes()
    {
        var programa = Programa();
        var inicial = programa.VersionDeRevision;

        programa.RegistrarAporte(Aporte(), Finanzas, Ahora);
        programa.RegistrarAjuste(programa.Aportes.First().Id, M(-100m), J(), Finanzas, Ahora);

        programa.VersionDeRevision.Should().Be(inicial + 2);
    }

    [Fact]
    public void Version_NoSubeSiElAjusteSeRechaza()
    {
        var programa = Programa(1_000m);
        var inicial = programa.VersionDeRevision;

        programa.RegistrarAjuste(programa.Aportes.Single().Id, M(-5_000m), J(), Finanzas, Ahora);

        programa.VersionDeRevision.Should().Be(inicial);
    }

    // ── VO del ajuste ─────────────────────────────────────────────────────────

    [Fact]
    public void MontoDeAjuste_Cero_EsFallo()
    {
        MontoDeAjuste.Crear(0m).Error.Should().Be(AporteErrors.AjusteMontoInvalido);
    }

    [Fact]
    public void MontoDeAjuste_MasDeDosDecimales_EsFallo()
    {
        MontoDeAjuste.Crear(10.123m).Error.Should().Be(AporteErrors.AjusteMontoInvalido);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("    ")]
    public void Justificacion_VaciaOCorta_EsFallo(string? texto)
    {
        Justificacion.Crear(texto).Error.Should().Be(AporteErrors.JustificacionInvalida);
    }

    [Fact]
    public void Justificacion_DeMasDe1000Caracteres_EsFallo()
    {
        Justificacion.Crear(new string('j', 1_001)).Error.Should().Be(AporteErrors.JustificacionInvalida);
    }

    [Fact]
    public void Justificacion_SeRecorta()
    {
        Justificacion.Crear("  Corrección del acuerdo  ").Valor.Valor.Should().Be("Corrección del acuerdo");
    }

    // ── CA-29.4: inmutabilidad (nivel dominio) ────────────────────────────────

    [Theory]
    [InlineData(typeof(Ascenso.Programas.Domain.Programas.Aporte))]
    [InlineData(typeof(AjusteDeAporte))]
    public void CA294_AporteYAjuste_SinSettersPublicosNiMetodosDeCambio(Type tipo)
    {
        tipo.GetProperties().Where(p => p.SetMethod is { IsPublic: true }).Should().BeEmpty();
        tipo.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName)
            .Select(m => m.Name)
            .Should().NotContain(n => n.StartsWith("Cambiar") || n.StartsWith("Modificar") || n.StartsWith("Eliminar") || n.StartsWith("Borrar"));
    }

    [Fact]
    public void CA294_Colecciones_DeSoloLectura()
    {
        var programa = Programa();

        programa.Aportes.Should().NotBeAssignableTo<List<Ascenso.Programas.Domain.Programas.Aporte>>();
        programa.Ajustes.Should().NotBeAssignableTo<List<AjusteDeAporte>>();
    }
}
