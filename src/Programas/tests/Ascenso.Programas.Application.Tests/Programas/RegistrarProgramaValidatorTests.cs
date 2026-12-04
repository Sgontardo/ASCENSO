namespace Ascenso.Programas.Application.Tests.Programas;

/// <summary>
/// Pruebas del validador de entrada RegistrarProgramaValidator (2.2.4 y 2.2.5).
/// Valida cada campo de la tabla de restricciones (proposal.md §4.2) y acumulación de errores.
/// </summary>
public class RegistrarProgramaValidatorTests
{
    private readonly RegistrarProgramaValidator _validator = new();

    private static RegistrarProgramaCommand ComandoValido() => new(
        Nombre: "Beca Excelencia Académica",
        Descripcion: "Descripción detallada del programa",
        PeriodoInicioId: Guid.NewGuid(),
        Cobertura: new CoberturaDto(TipoCobertura.Parcial, Porcentaje: 50),
        Cupo: 10,
        DuracionPeriodos: 4,
        PermiteAcumulacion: false,
        ExigeCompromiso: true,
        CoordinadorId: Guid.NewGuid(),
        Aportes: new List<AporteDto> { new(Guid.NewGuid(), 30000m), new(Guid.NewGuid(), 20000m) });

    [Fact]
    public void Validador_ComandoValido_PasaValidacion()
    {
        var cmd = ComandoValido();
        var resultado = _validator.Validate(cmd);
        resultado.IsValid.Should().BeTrue();
    }

    // ── Restricciones de Nombre (proposal.md §4.2) ───────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validador_NombreVacio_Falla(string? nombre)
    {
        var cmd = ComandoValido() with { Nombre = nombre! };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.Nombre));
    }

    [Theory]
    [InlineData("AB")]      // Menor a 3
    [InlineData("A")]
    public void Validador_NombreDemasiadoCorto_Falla(string nombre)
    {
        var cmd = ComandoValido() with { Nombre = nombre };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.Nombre));
    }

    [Fact]
    public void Validador_NombreDemasiadoLargo_Falla()
    {
        var cmd = ComandoValido() with { Nombre = new string('A', 121) };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.Nombre));
    }

    [Theory]
    [InlineData(" Beca")]
    [InlineData("Beca ")]
    public void Validador_NombreConEspaciosAlInicioOFin_Falla(string nombre)
    {
        var cmd = ComandoValido() with { Nombre = nombre };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.Nombre));
    }

    // ── Restricciones de Descripcion ──────────────────────────────────────────

    [Fact]
    public void Validador_DescripcionMayorA1000Chars_Falla()
    {
        var cmd = ComandoValido() with { Descripcion = new string('D', 1001) };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.Descripcion));
    }

    [Fact]
    public void Validador_DescripcionNula_EsValida()
    {
        var cmd = ComandoValido() with { Descripcion = null };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeTrue();
    }

    // ── Restricciones de PeriodoInicioId ──────────────────────────────────────

    [Fact]
    public void Validador_PeriodoInicioIdVacio_Falla()
    {
        var cmd = ComandoValido() with { PeriodoInicioId = Guid.Empty };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.PeriodoInicioId));
    }

    // ── Restricciones de Cupo y Duracion ──────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validador_CupoMenorOIgualACero_Falla(int cupo)
    {
        var cmd = ComandoValido() with { Cupo = cupo };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.Cupo));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Validador_DuracionMenorOIgualACero_Falla(int duracion)
    {
        var cmd = ComandoValido() with { DuracionPeriodos = duracion };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.DuracionPeriodos));
    }

    // ── Restricciones de CoordinadorId ────────────────────────────────────────

    [Fact]
    public void Validador_CoordinadorIdVacio_Falla()
    {
        var cmd = ComandoValido() with { CoordinadorId = Guid.Empty };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.CoordinadorId));
    }

    // ── Restricciones de Aportes ──────────────────────────────────────────────

    [Fact]
    public void Validador_AportesVacio_Falla()
    {
        var cmd = ComandoValido() with { Aportes = new List<AporteDto>() };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.PropertyName == nameof(RegistrarProgramaCommand.Aportes));
    }

    [Fact]
    public void Validador_AporteConDonanteIdVacio_Falla()
    {
        var cmd = ComandoValido() with
        {
            Aportes = new List<AporteDto> { new(Guid.Empty, 1000m) }
        };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    public void Validador_AporteConMontoMenorOIgualACero_Falla(decimal monto)
    {
        var cmd = ComandoValido() with
        {
            Aportes = new List<AporteDto> { new(Guid.NewGuid(), monto) }
        };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
    }

    // ── Restricciones de Cobertura ────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(-10)]
    public void Validador_CoberturaParcial_PorcentajeInvalido_Falla(int? porcentaje)
    {
        var cmd = ComandoValido() with
        {
            Cobertura = new CoberturaDto(TipoCobertura.Parcial, Porcentaje: porcentaje)
        };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-100.0)]
    public void Validador_CoberturaMontoFijo_MontoInvalido_Falla(double valor)
    {
        var cmd = ComandoValido() with
        {
            Cobertura = new CoberturaDto(TipoCobertura.MontoFijo, MontoFijo: (decimal)valor)
        };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validador_CoberturaMontoFijo_MontoNulo_Falla()
    {
        var cmd = ComandoValido() with
        {
            Cobertura = new CoberturaDto(TipoCobertura.MontoFijo, MontoFijo: null)
        };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validador_CoberturaTotal_SinParametros_EsValida()
    {
        var cmd = ComandoValido() with
        {
            Cobertura = new CoberturaDto(TipoCobertura.Total)
        };
        var res = _validator.Validate(cmd);
        res.IsValid.Should().BeTrue();
    }

    // ── 2.2.5 Test: Validador acumula todos los errores ───────────────────────

    [Fact]
    public void Validador_MultiplesCamposInvalidos_AcumulaTodosLosErroresEnUnaRespuesta()
    {
        var cmd = new RegistrarProgramaCommand(
            Nombre: "",                         // Invalido
            Descripcion: new string('X', 1005), // Invalido
            PeriodoInicioId: Guid.Empty,        // Invalido
            Cobertura: new CoberturaDto(TipoCobertura.Parcial, Porcentaje: 0), // Invalido
            Cupo: 0,                            // Invalido
            DuracionPeriodos: 0,                // Invalido
            PermiteAcumulacion: false,
            ExigeCompromiso: false,
            CoordinadorId: Guid.Empty,          // Invalido
            Aportes: new List<AporteDto>());    // Invalido

        var resultado = _validator.Validate(cmd);

        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Count.Should().BeGreaterThanOrEqualTo(7);
        resultado.Errors.Select(e => e.PropertyName).Should().Contain(new[]
        {
            nameof(RegistrarProgramaCommand.Nombre),
            nameof(RegistrarProgramaCommand.Descripcion),
            nameof(RegistrarProgramaCommand.PeriodoInicioId),
            nameof(RegistrarProgramaCommand.Cupo),
            nameof(RegistrarProgramaCommand.DuracionPeriodos),
            nameof(RegistrarProgramaCommand.CoordinadorId),
            nameof(RegistrarProgramaCommand.Aportes)
        });
    }
}
