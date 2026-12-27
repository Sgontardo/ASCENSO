using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using FluentAssertions;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public sealed class BecaSuspenderTests
{
    private const TipoDeSuspension Tipo = TipoDeSuspension.PorIncumplimientoORevision;
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(BecaDePrueba.Ahora.Date);

    [Theory]
    [InlineData(EstadoBeca.Revocada)]
    [InlineData(EstadoBeca.Concluida)]
    public void Suspender_DesdeEstadoFinal_NoReabreBeca(EstadoBeca estado)
    {
        var b = Beca.Reconstituir(BecaDePrueba.Datos(), estado, 7, 2, true, versionFinanciera: 7);
        var v = VerificacionDeMatricula.Crear(b.Id.Valor, b.PeriodoAcademicoId, b.PeriodoActual, true).Valor;
        b.Reactivar(v, BecaDePrueba.Decision("Verificada")).EsFallo.Should().BeTrue();
        b.EventosPendientes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(EstadoBeca.Renovada)]
    [InlineData(EstadoBeca.Activa)]
    public void Reactivar_DesdeBecaSuspendida_RespetaPredecesorFinanciero(EstadoBeca estado)
    {
        var b = Beca.Reconstituir(BecaDePrueba.Datos(), estado, 7, 2, true, versionFinanciera: 7);
        var decision = BecaDePrueba.Decision("Matrícula comprobada");
        var v = VerificacionDeMatricula.Crear(b.Id.Valor, b.PeriodoAcademicoId, b.PeriodoActual, true).Valor;
        b.Reactivar(v, decision).EsFallo.Should().BeTrue();
        b.Suspender(Tipo, "Motivo", "Acción", null, true, decision);
        b.PosponerRevisionDeSuspension(Hoy.AddDays(2), decision);
        b.Reactivar(v, decision).EsExito.Should().BeTrue();
        b.Estado.Should().Be(EstadoBeca.Activa);
        b.SuspensionVigente.Should().BeNull();
        b.VersionFinanciera.Should().Be(10);
        b.EventosPendientes.OfType<BecaReactivada>().Single().VersionFinancieraAnterior.Should().Be(8);
    }

    [Theory]
    [InlineData(TipoDeSuspension.PausaSolicitada, false)]
    [InlineData(TipoDeSuspension.PorIncumplimientoORevision, true)]
    public void PosponerRevision_ConNuevaFecha_CambiaRevisionYPreservaSuspension(TipoDeSuspension tipo, bool indefinida)
    {
        var beca = Beca.Reconstituir(BecaDePrueba.Datos(), EstadoBeca.Activa, 7, 2, true, versionFinanciera: 7);
        var decision = BecaDePrueba.Decision("Posponer revisión");
        DateOnly? inicial = indefinida ? null : Hoy.AddDays(2);
        beca.Suspender(tipo, "Motivo", "Acción", inicial, indefinida, decision).EsExito.Should().BeTrue();
        var id = beca.SuspensionVigente!.Id;

        beca.PosponerRevisionDeSuspension(Hoy, decision).EsFallo.Should().BeTrue();
        beca.PosponerRevisionDeSuspension(Hoy.AddDays(4), decision).EsExito.Should().BeTrue();

        beca.Estado.Should().Be(EstadoBeca.Suspendida);
        beca.VersionFinanciera.Should().Be(8);
        beca.SuspensionVigente.Id.Should().Be(id);
        beca.SuspensionVigente.FechaDeRevision.Should().Be(Hoy.AddDays(4));
        beca.SuspensionVigente.FinDePausa.Should().Be(inicial);
        var evento = beca.EventosPendientes.Last().Should().BeOfType<FechaDeRevisionModificada>().Subject;
        evento.VersionDeEstado.Should().Be(9);
        evento.SuspensionId.Should().Be(id);
    }

    [Theory]
    [InlineData(EstadoBeca.Activa, false)]
    [InlineData(EstadoBeca.Renovada, true)]
    public void Suspender_registra_la_decision_y_una_sola_suspension(EstadoBeca estado, bool indefinida)
    {
        var beca = Beca.Reconstituir(BecaDePrueba.Datos(), estado, 7, 2, true, versionFinanciera: 7);
        var decision = BecaDePrueba.Decision("Incumplimiento");
        DateOnly? fecha = indefinida ? null : Hoy.AddDays(1);

        beca.Suspender(Tipo, " Incumplimiento ", " Entregar informe ", fecha, indefinida, decision)
            .EsExito.Should().BeTrue();

        beca.Estado.Should().Be(EstadoBeca.Suspendida);
        beca.VersionDeEstado.Should().Be(8);
        beca.PeriodosCubiertos.Should().Be(2);
        var suspension = beca.SuspensionVigente!;
        suspension.Id.Should().NotBeEmpty();
        suspension.Decision.Should().Be(decision);
        var evento = beca.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<BecaSuspendida>().Subject;
        evento.Should().BeEquivalentTo(new
        {
            BecaId = beca.Id.Valor,
            SuspensionId = suspension.Id,
            BecarioId = beca.BecarioId.Valor,
            PersonaId = beca.PersonaId.Valor,
            ProgramaId = beca.ProgramaId.Valor,
            Tipo,
            Motivo = "Incumplimiento",
            AccionEsperada = "Entregar informe",
            FechaDeRevision = fecha,
            RevisionIndefinida = indefinida,
            VersionDeEstado = 8L,
            Instante = decision.Instante,
            Decision = decision
        });

        beca.Suspender(Tipo, "Otro motivo", "Otra acción", null, true, decision).EsFallo.Should().BeTrue();
        beca.SuspensionVigente.Should().BeSameAs(suspension);
        beca.VersionDeEstado.Should().Be(8);
        beca.EventosPendientes.Should().ContainSingle();
    }

    [Theory]
    [InlineData(EstadoBeca.Otorgada)]
    [InlineData(EstadoBeca.Suspendida)]
    [InlineData(EstadoBeca.Revocada)]
    [InlineData(EstadoBeca.Concluida)]
    public void Rechaza_estados_incompatibles(EstadoBeca estado)
    {
        var beca = Beca.Reconstituir(BecaDePrueba.Datos(), estado, 7, 2, true);

        beca.Suspender(Tipo, "Motivo", "Acción", null, true, BecaDePrueba.Decision()).EsFallo.Should().BeTrue();

        beca.Estado.Should().Be(estado);
        beca.VersionDeEstado.Should().Be(7);
        beca.EventosPendientes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, "Acción", null, true)]
    [InlineData("Motivo", " ", null, true)]
    [InlineData("Motivo", "Acción", null, false)]
    [InlineData("Motivo", "Acción", 1, true)]
    [InlineData("Motivo", "Acción", 0, false)]
    [InlineData("Motivo", "Acción", -1, false)]
    public void Rechaza_datos_invalidos_sin_mutar_la_beca(string? motivo, string? accion, int? dias, bool indefinida)
    {
        var beca = BecaDePrueba.Otorgada(compromisoExigido: false);
        DateOnly? fecha = dias is int diferencia ? Hoy.AddDays(diferencia) : null;

        beca.Suspender(Tipo, motivo, accion, fecha, indefinida, BecaDePrueba.Decision()).EsFallo.Should().BeTrue();

        beca.Estado.Should().Be(EstadoBeca.Activa);
        beca.VersionDeEstado.Should().Be(2);
        beca.SuspensionVigente.Should().BeNull();
        beca.EventosPendientes.Should().BeEmpty();
    }
}
