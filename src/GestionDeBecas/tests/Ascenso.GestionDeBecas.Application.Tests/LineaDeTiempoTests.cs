using Ascenso.GestionDeBecas.Application.LineaDeTiempo;
using System.Text.Json;
namespace Ascenso.GestionDeBecas.Application.Tests;

public class LineaDeTiempoTests
{
    static readonly Guid Id = Guid.NewGuid();
    static readonly DateTimeOffset Hoy = DateTimeOffset.UtcNow;
    static readonly FichaBeca Beca = new(Id, Id, Id, Id, "Activa", "2026-2", false, false);
    static Hecho H(string tipo, int dia = 0) => new(Guid.NewGuid(), Id, tipo, Hoy.AddDays(dia), "2026-1");

    [Fact]
    public void Combina_por_identidad_y_ordena_antes_de_filtrar()
    {
        var pago = H("DesembolsoPagado", 1);
        var alta = H("BecaOtorgada");
        var local = new[] { H("BecaRenovada", 3) with { Periodo = "2026-2" }, alta, H("ReporteAcademicoRecibido", 2) };
        var externa = new FuenteExterna([pago, pago with { EventoId = Guid.NewGuid() }, alta with { Tipo = "BecaActivada" }], false);
        var r = ProyectorDeHitos.Proyectar(Beca, local, externa, NivelDeDetalle.Becario, null, null);
        Assert.Equal(new[] {"BecaOtorgada","DesembolsoPagado","DesembolsoPagado","ReporteAcademicoRecibido","BecaRenovada"}, r.Hitos.Select(h => h.Tipo));
        Assert.Single(ProyectorDeHitos.Proyectar(Beca, local, externa, NivelDeDetalle.Becario, "BecaRenovada", "2026-2").Hitos);
        Assert.Null(ProyectorDeHitos.Proyectar(Beca, local, externa, NivelDeDetalle.Becario, "BecaOtorgada", null).ProximoPaso);
    }

    [Fact]
    public void Solo_personal_ve_actor_justificacion_e_incidencias()
    {
        var e = H("BecaSuspendida") with { ActorId = Id, ActorRol = "Coordinador", Justificacion = "Interna",
            Motivo = "Revisión", AccionEsperada = "Entregar constancia" };
        foreach (var nivel in Enum.GetValues<NivelDeDetalle>())
        {
            var r = ProyectorDeHitos.Proyectar(Beca, [e, H("ConsultaAUniversidadFallida")], new([],true), nivel, null, null);
            var s = r.Hitos.Single(h => h.Tipo == e.Tipo);
            Assert.Equal(e.Motivo, s.Motivo);
            Assert.Equal(e.AccionEsperada, s.AccionEsperada);
            Assert.Equal(nivel == NivelDeDetalle.Becario ? 1 : 2, r.Hitos.Length);
            Assert.Equal(nivel != NivelDeDetalle.Becario, JsonSerializer.Serialize(s).Contains("Interna"));
            Assert.Equal(nivel != NivelDeDetalle.Becario, s.Actor != null);
        }
    }

    [Theory]
    [InlineData("Otorgada",true,"Entregar el compromiso")]
    [InlineData("Activa",false,"Verificar los datos de pago")]
    public void Proximo_paso_con_fuente_parcial(string estado, bool exige, string paso)
    {
        var r = ProyectorDeHitos.Proyectar(Beca with { Estado = estado, CompromisoExigido = exige },
            [H("BecaOtorgada")], new([],true), NivelDeDetalle.Becario, null, null);
        Assert.True(r.VistaParcial);
        Assert.Equal(paso, r.ProximoPaso);
    }

    [Fact]
    public void Desempate_causal_periodo_desconocido_tipo_desconocido_y_sanitizacion_bancaria()
    {
        var aprobacion = new Hecho(Guid.NewGuid(), Id, "PausaAprobada", Hoy, null, Id, "Coordinador", "cuenta 01020304050607080900");
        var suspension = new Hecho(Guid.NewGuid(), Id, "BecaSuspendida", Hoy, null, Id, "Sistema", "diagnostico medico", "IBAN ES9121000418450200051332", "Entregar constancia");
        var desconocido = new Hecho(Guid.NewGuid(), Id, "EventoInternoNoCatalogado", Hoy.AddMinutes(1), null, Id, "Sistema", "secreto");
        foreach (var nivel in Enum.GetValues<NivelDeDetalle>())
        {
            var r = ProyectorDeHitos.Proyectar(Beca, [suspension, aprobacion, desconocido], new([], false), nivel, null, null);
            var tipos = r.Hitos.Select(h => h.Tipo).ToArray();
            Assert.Equal("PausaAprobada", tipos[0]);
            Assert.Equal("BecaSuspendida", tipos[1]);
            if (nivel != NivelDeDetalle.Becario) Assert.Equal("EventoRegistrado", tipos[2]);
            var json = JsonSerializer.Serialize(r);
            Assert.DoesNotContain("01020304050607080900", json);
            Assert.DoesNotContain("ES9121000418450200051332", json);
            Assert.DoesNotContain("diagnostico", json, StringComparison.OrdinalIgnoreCase);
            Assert.All(r.Hitos, h => Assert.Null(h.Periodo));
            Assert.Empty(ProyectorDeHitos.Proyectar(Beca, [suspension, aprobacion], new([], false), nivel, null, "2026-2").Hitos);
        }
    }

    [Fact]
    public void Conserva_textos_operativos_con_numeros_pero_filtra_secuencias_bancarias()
    {
        var valida = new Hecho(Guid.NewGuid(), Id, "BecaSuspendida", Hoy, "2026-1", Id, "Coordinador",
            "Aprobado en acta 12 del comité", "Incumplimiento en periodo 2026-1", "Presentar constancia en 15 días");
        var bancaria = new Hecho(Guid.NewGuid(), Id, "BecaSuspendida", Hoy.AddMinutes(1), "2026-1", Id, "Coordinador",
            "Transferencia 0102-0304-0506-0708", "Pago a 010203040506", "Regularizar en 10 días");
        var r = ProyectorDeHitos.Proyectar(Beca, [valida, bancaria], new([], false), NivelDeDetalle.Coordinador, null, null);
        Assert.Equal("Incumplimiento en periodo 2026-1", r.Hitos[0].Motivo);
        Assert.Equal("Presentar constancia en 15 días", r.Hitos[0].AccionEsperada);
        Assert.Equal("Aprobado en acta 12 del comité", r.Hitos[0].Justificacion);
        Assert.Null(r.Hitos[1].Motivo);
        Assert.Null(r.Hitos[1].Justificacion);
        Assert.Equal("Regularizar en 10 días", r.Hitos[1].AccionEsperada);
    }
}
