using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Events;

namespace Ascenso.Programas.Domain.Tests.Programas;

/// <summary>
/// Pruebas unitarias del Aggregate Root <see cref="ProgramaDeBeca"/> (tareas 1.4.1–1.4.12).
/// Cubre CA-26.1, CA-26.2, CA-26.4, FA-2, FA-5, FA-5b, FA-6.
/// </summary>
public class ProgramaDeBecaTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static NombrePrograma Nombre(string v = "Beca Excelencia")
        => NombrePrograma.Crear(v).Valor;

    private static Cupo CrearCupo(int v = 10) => Ascenso.Programas.Domain.Programas.Cupo.Crear(v).Valor;

    private static DuracionEnPeriodos CrearDuracion(int v = 4)
        => DuracionEnPeriodos.Crear(v).Valor;

    private static Dinero Monto(decimal v) => Dinero.Crear(v).Valor;

    private static NuevoAporte Aporte(decimal monto = 30_000m)
        => new(Guid.NewGuid(), Monto(monto));

    private static readonly DateTimeOffset Ahora = DateTimeOffset.UtcNow;
    private static readonly Guid PeriodoId = Guid.NewGuid();
    private static readonly Guid CoordinadorId = Guid.NewGuid();

    private static Result<ProgramaDeBeca> RegistrarValido(
        IEnumerable<NuevoAporte>? aportes = null,
        Cobertura? cobertura = null)
    {
        return ProgramaDeBeca.Registrar(
            Nombre(), null, PeriodoId,
            cobertura ?? Cobertura.Total(),
            CrearCupo(), CrearDuracion(),
            false, false,
            CoordinadorId,
            aportes ?? [Aporte(30_000m), Aporte(20_000m)],
            Ahora);
    }

    // ── CA-26.1: Registro válido con dos aportes ──────────────────────────────

    [Fact]
    public void Registrar_CA2601_AportesSuman50000_EstadoEnConfiguracion()
    {
        // CA-26.1: 30.000 + 20.000 → presupuesto 50.000, estado EnConfiguracion
        var resultado = RegistrarValido();

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.PresupuestoTotal.Valor.Should().Be(50_000m);
        resultado.Valor.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
    }

    [Fact]
    public void Registrar_CA2601_LevantaEventoProgramaDeBecaRegistrado()
    {
        // Tarea 1.4.7: el registro levanta ProgramaDeBecaRegistrado
        var resultado = RegistrarValido();

        resultado.EsExito.Should().BeTrue();
        var programa = resultado.Valor;

        programa.EventosDominio.Should().ContainSingle(e => e is ProgramaDeBecaRegistrado);
        var evento = (ProgramaDeBecaRegistrado)programa.EventosDominio.First();
        evento.ProgramaId.Should().Be(programa.Id);
        evento.CoordinadorId.Should().Be(CoordinadorId);
    }

    // ── CA-26.2 / FA-2: Sin aportes o aporte en cero ─────────────────────────

    [Fact]
    public void Registrar_CA2602_SinAportes_EsFallo()
    {
        // CA-26.2: sin aportes se rechaza
        var resultado = RegistrarValido(aportes: []);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.SinAportes");
    }

    [Fact]
    public void Registrar_FA2_UnicoAporteEnCero_EsFallo()
    {
        // FA-2: único aporte en cero se rechaza
        var resultado = RegistrarValido(aportes: [Aporte(0m)]);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.SinAportes");
    }

    // ── CA-26.4: PresupuestoTotal derivado (sin setter) ───────────────────────

    [Fact]
    public void PresupuestoTotal_CA2604_NoTieneSetterPublico()
    {
        // CA-26.4: verificación por reflexión
        var prop = typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.PresupuestoTotal));

        prop.Should().NotBeNull();
        prop!.SetMethod.Should().BeNull(
            because: "PresupuestoTotal es derivado y no debe tener setter (RD-09).");
    }

    [Fact]
    public void PresupuestoTotal_CA2604_SeRecalculaAlAgregarAporte()
    {
        // CA-26.4: se recalcula al agregar un aporte (CA-29.2)
        var programa = RegistrarValido(aportes: [Aporte(30_000m)]).Valor;
        var presupuestoInicial = programa.PresupuestoTotal.Valor;

        programa.AgregarAporte(Aporte(20_000m), Ahora);

        programa.PresupuestoTotal.Valor.Should().Be(presupuestoInicial + 20_000m);
    }

    // ── FA-4: Cobertura inválida ───────────────────────────────────────────────

    [Fact]
    public void Registrar_FA4_CoberturaConPorcentaje0_EsFallo()
    {
        // FA-4: porcentaje 0 → inválido (bypass fábrica para forzar estado inválido)
        var coberturaInvalida = new CoberturaParcial(0);
        var resultado = RegistrarValido(cobertura: coberturaInvalida);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.PorcentajeInvalido");
    }

    [Fact]
    public void Registrar_FA4_CoberturaConPorcentaje100_EsFallo()
    {
        var coberturaInvalida = new CoberturaParcial(100);
        var resultado = RegistrarValido(cobertura: coberturaInvalida);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.PorcentajeInvalido");
    }

    // ── 1.4.8: AgregarAporte ──────────────────────────────────────────────────

    [Fact]
    public void AgregarAporte_CA2902_SumaAlPresupuesto()
    {
        var programa = RegistrarValido(aportes: [Aporte(10_000m)]).Valor;

        var r = programa.AgregarAporte(Aporte(5_000m), Ahora);

        r.EsExito.Should().BeTrue();
        programa.PresupuestoTotal.Valor.Should().Be(15_000m);
        programa.Aportes.Should().HaveCount(2);
    }

    [Fact]
    public void AgregarAporte_MontoEnCero_EsFallo()
    {
        var programa = RegistrarValido().Valor;
        var r = programa.AgregarAporte(Aporte(0m), Ahora);
        r.EsFallo.Should().BeTrue();
    }

    // ── 1.4.9: AumentarCupo ───────────────────────────────────────────────────

    [Fact]
    public void AumentarCupo_NuevoMayor_EsExito()
    {
        var programa = RegistrarValido().Valor;
        var nuevoCupo = CrearCupo(15);

        var r = programa.AumentarCupo(nuevoCupo);

        r.EsExito.Should().BeTrue();
        programa.Cupo.Valor.Should().Be(15);
    }

    [Theory]
    [InlineData(10)] // igual
    [InlineData(5)]  // menor
    public void AumentarCupo_IgualOMenor_EsFallo(int nuevoCupoValor)
    {
        var programa = RegistrarValido().Valor; // cupo = 10
        var r = programa.AumentarCupo(CrearCupo(nuevoCupoValor));
        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Programa.CupoNoAumenta");
    }

    // ── FA-5: Modificar en EnConfiguracion ────────────────────────────────────

    [Fact]
    public void Modificar_FA5_EnConfiguracion_EsExito()
    {
        var programa = RegistrarValido().Valor;
        var nuevoNombre = Nombre("Beca Modificada");

        var r = programa.Modificar(
            nuevoNombre, "Descripción nueva",
            Cobertura.Total(), CrearCupo(20), CrearDuracion(6),
            true, false, Ahora);

        r.EsExito.Should().BeTrue();
        programa.Nombre.Valor.Should().Be("Beca Modificada");
        programa.Cupo.Valor.Should().Be(20);
    }

    [Fact]
    public void Modificar_FA5_LevantaEventoProgramaDeBecaModificado()
    {
        var programa = RegistrarValido().Valor;
        programa.LimpiarEventos();

        programa.Modificar(
            Nombre("Beca Nueva"), null,
            Cobertura.Total(), CrearCupo(), CrearDuracion(),
            false, false, Ahora);

        programa.EventosDominio.Should().ContainSingle(e => e is ProgramaDeBecaModificado);
    }

    // ── FA-5b: Programa Vigente → solo aportes y cupo ─────────────────────────

    [Fact]
    public void Modificar_FA5b_EnVigente_EsFallo()
    {
        // Para simular estado Vigente usamos reflexión (el estado cambia en HU-28)
        var programa = RegistrarValido().Valor;
        SetEstado(programa, EstadoPrograma.Vigente);

        var r = programa.Modificar(
            Nombre("Otro Nombre"), null,
            Cobertura.Total(), CrearCupo(), CrearDuracion(),
            false, false, Ahora);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Programa.ModificacionNoPermitida");
    }

    [Fact]
    public void AgregarAporte_FA5b_EnVigente_EsExito()
    {
        // Un programa Vigente SÍ puede agregar aportes
        var programa = RegistrarValido().Valor;
        SetEstado(programa, EstadoPrograma.Vigente);

        var r = programa.AgregarAporte(Aporte(5_000m), Ahora);

        r.EsExito.Should().BeTrue();
    }

    [Fact]
    public void AumentarCupo_FA5b_EnVigente_EsExito()
    {
        var programa = RegistrarValido().Valor;
        SetEstado(programa, EstadoPrograma.Vigente);

        var r = programa.AumentarCupo(CrearCupo(50));

        r.EsExito.Should().BeTrue();
    }

    [Fact]
    public void AumentarCupo_FA5b_EnVigente_DisminuirCupo_EsFallo()
    {
        // FA-5b: en Vigente tampoco se puede reducir cupo
        var programa = RegistrarValido().Valor; // cupo 10
        SetEstado(programa, EstadoPrograma.Vigente);

        var r = programa.AumentarCupo(CrearCupo(8));

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Programa.CupoNoAumenta");
    }

    // ── FA-6: AsignarCoordinador ───────────────────────────────────────────────

    [Fact]
    public void AsignarCoordinador_FA6_NuevoCoordinador_CambiaResponsable()
    {
        var programa = RegistrarValido().Valor;
        programa.LimpiarEventos();
        var nuevoCoord = Guid.NewGuid();

        var r = programa.AsignarCoordinador(nuevoCoord, Ahora);

        r.EsExito.Should().BeTrue();
        programa.CoordinadorId.Should().Be(nuevoCoord);
        programa.EventosDominio.Should().ContainSingle(e => e is CoordinadorDeProgramaAsignado);
    }

    [Fact]
    public void AsignarCoordinador_FA6_MismoCoordinador_NoGeneraEvento()
    {
        // FA-6: mismo coordinador no genera evento
        var programa = RegistrarValido().Valor;
        programa.LimpiarEventos();

        var r = programa.AsignarCoordinador(CoordinadorId, Ahora);

        r.EsExito.Should().BeTrue();
        programa.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void AsignarCoordinador_FA6_EventoContieneDatosAnteriorYNuevo()
    {
        var programa = RegistrarValido().Valor;
        programa.LimpiarEventos();
        var nuevoCoord = Guid.NewGuid();

        programa.AsignarCoordinador(nuevoCoord, Ahora);

        var evento = programa.EventosDominio
            .OfType<CoordinadorDeProgramaAsignado>()
            .Single();

        evento.CoordinadorAnteriorId.Should().Be(CoordinadorId);
        evento.CoordinadorNuevoId.Should().Be(nuevoCoord);
    }

    // ── 1.4.1: EstadoPrograma ─────────────────────────────────────────────────

    [Fact]
    public void Registrar_EstadoInicial_EsEnConfiguracion()
    {
        var programa = RegistrarValido().Valor;
        programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
    }

    // ── Propiedades del agregado sin setters públicos ─────────────────────────

    [Fact]
    public void ProgramaDeBeca_PropiedadesClave_SinSetterPublico()
    {
        var tipo = typeof(ProgramaDeBeca);
        var propsClave = new[] { "Nombre", "Estado", "Cupo", "Duracion", "Cobertura", "CoordinadorId", "PresupuestoTotal" };

        foreach (var nombreProp in propsClave)
        {
            var prop = tipo.GetProperty(nombreProp);
            prop.Should().NotBeNull(because: $"'{nombreProp}' debe existir en ProgramaDeBeca");

            var setter = prop!.SetMethod;
            if (setter != null)
            {
                setter.IsPublic.Should().BeFalse(
                    because: $"La propiedad '{nombreProp}' no debe tener setter público.");
            }
        }
    }

    // ── Helper para forzar estados en tests (simula HU-28 sin infraestructura) ─

    private static void SetEstado(ProgramaDeBeca programa, EstadoPrograma estado)
    {
        var prop = typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!;
        // El setter es privado; usamos reflexión solo en tests
        prop.SetValue(programa, estado);
    }
}
