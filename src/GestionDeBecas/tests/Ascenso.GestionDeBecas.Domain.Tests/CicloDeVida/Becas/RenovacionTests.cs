using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using static Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas.BecaDePrueba;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public class RenovacionTests
{
    [Fact]
    public void Renovaciones_sucesivas_conservan_el_nuevo_monto_y_exigen_cumplimiento()
    {
        var b = Otorgada();
        b.Activar(Decision());
        foreach (var anio in new[] { 2027, 2028 })
        {
            var ventana = new VentanaDeRenovacion(b.ProgramaId, Guid.NewGuid(), PeriodoAcademico.Crear($"{anio}-1").Valor, Ahora.AddDays(-1), Ahora.AddDays(1));
            var r = b.SolicitarRenovacion(Guid.NewGuid(),ventana,Dinero.Crear(675,"USD").Valor,Decision()).Valor;
            b.RegistrarResultadoDeReserva(r.Id,Guid.NewGuid(),Decision());
            var e = new EvaluacionAcademicaVigente(b.Id,b.PeriodoAcademicoId,true,16,false);
            var antes = b.PeriodosCubiertos;
            Assert.Equal(MotivoDeDictamen.PermanenciaIncumplida,PoliticaDeRenovacion.Dictaminar(b,r,e with { CumplePermanencia = false },15));
            Assert.Equal(MotivoDeDictamen.Aprobable,PoliticaDeRenovacion.Dictaminar(b,r,e with { Promedio = 15 },15));
            Assert.True(b.AprobarRenovacion(r,DictamenDeRenovacion.Evaluar(b,r,e,15),Decision()).EsExito);
            Assert.Equal(antes+1,b.PeriodosCubiertos);
            Assert.Equal(675,b.MontoAprobadoDelPeriodo.Monto);
            Assert.Equal(EstadoBeca.Renovada,b.Estado);
        }
    }

    [Theory]
    [InlineData(" ", false)]
    [InlineData("Promedio insuficiente", true)]
    public void Rechazo_conserva_beca(string motivo, bool valido)
    {
        var b = Otorgada();
        b.Activar(Decision());
        var v = new VentanaDeRenovacion(b.ProgramaId, Guid.NewGuid(), PeriodoAcademico.Crear("2028-1").Valor, Ahora.AddDays(-1), Ahora.AddDays(1));
        var r = b.SolicitarRenovacion(Guid.NewGuid(), v, b.MontoAprobadoDelPeriodo, Decision()).Valor;
        b.RegistrarResultadoDeReserva(r.Id, Guid.NewGuid(), Decision());
        var antes = (b.Estado,b.VersionDeEstado,b.PeriodoActual,b.PeriodosCubiertos,b.MontoAprobadoDelPeriodo);
        Assert.Equal(valido,b.RechazarRenovacion(r, motivo, Decision()).EsExito);
        Assert.Equal(antes, (b.Estado,b.VersionDeEstado,b.PeriodoActual,b.PeriodosCubiertos,b.MontoAprobadoDelPeriodo));
        Assert.Equal(valido ? EstadoDeRenovacion.Rechazada : EstadoDeRenovacion.PendienteDeEvaluacion, r.Estado);
        if (valido) Assert.True(b.RechazarRenovacion(r, motivo, Decision()).EsFallo);
    }

    [Fact]
    public void Aprobar_exige_reserva_y_actualiza_el_periodo_una_sola_vez()
    {
        var beca = Otorgada();
        beca.Activar(Decision());
        var periodoId = Guid.NewGuid();
        var periodo = PeriodoAcademico.Crear("2028-1").Valor;
        var monto = beca.MontoAprobadoDelPeriodo;
        var ventana = new VentanaDeRenovacion(beca.ProgramaId, periodoId, periodo, Ahora.AddDays(-1), Ahora.AddDays(1));
        var solicitud = beca.SolicitarRenovacion(Guid.NewGuid(), ventana, monto, Decision()).Valor;
        DictamenDeRenovacion Dictaminar(decimal promedio = 16, bool pendiente = false) =>
            DictamenDeRenovacion.Evaluar(beca, solicitud,
                new EvaluacionAcademicaVigente(beca.Id, beca.PeriodoAcademicoId, true, promedio, pendiente), 15);

        beca.SolicitarRenovacion(Guid.NewGuid(), ventana, monto, Decision()).EsFallo.Should().BeTrue();
        Dictaminar().Motivo.Should().Be(MotivoDeDictamen.ReservaPendiente);
        beca.AprobarRenovacion(solicitud, Dictaminar(), Decision()).EsFallo.Should().BeTrue();
        var reservaId = Guid.NewGuid();
        beca.RegistrarResultadoDeReserva(solicitud.Id, reservaId, Decision()).EsExito.Should().BeTrue();
        beca.RegistrarResultadoDeReserva(solicitud.Id, reservaId, Decision()).EsExito.Should().BeTrue();
        beca.RegistrarResultadoDeReserva(solicitud.Id, Guid.NewGuid(), Decision()).EsFallo.Should().BeTrue();
        Dictaminar(promedio: 14).Motivo.Should().Be(MotivoDeDictamen.PromedioInsuficiente);
        Dictaminar(pendiente: true).Motivo.Should().Be(MotivoDeDictamen.ConsecuenciaPendiente);
        DictamenDeRenovacion.Evaluar(beca, solicitud, null, 15).Motivo.Should().Be(MotivoDeDictamen.EvaluacionNoDisponible);
        var ajena = new EvaluacionAcademicaVigente(BecaId.Nuevo(), beca.PeriodoAcademicoId, true, 18, false);
        DictamenDeRenovacion.Evaluar(beca, solicitud, ajena, 15).Motivo.Should().Be(MotivoDeDictamen.EvaluacionNoDisponible);
        var anterior = ajena with { BecaId = beca.Id, PeriodoAcademicoId = Guid.NewGuid() };
        DictamenDeRenovacion.Evaluar(beca, solicitud, anterior, 15).Motivo.Should().Be(MotivoDeDictamen.EvaluacionNoDisponible);
        var dictamen = Dictaminar();
        beca.AprobarRenovacion(solicitud, dictamen, Decision()).EsExito.Should().BeTrue();
        beca.AprobarRenovacion(solicitud, dictamen, Decision()).EsFallo.Should().BeTrue();

        solicitud.Estado.Should().Be(EstadoDeRenovacion.Aprobada);
        beca.Estado.Should().Be(EstadoBeca.Renovada);
        beca.PeriodoAcademicoId.Should().Be(periodoId);
        beca.PeriodosCubiertos.Should().Be(2);
        beca.VersionDeEstado.Should().Be(3);
        beca.VersionFinanciera.Should().Be(3);
    }

    [Fact]
    public void Evaluacion_de_permanencia_conserva_los_resultados_y_la_consecuencia_mayor()
    {
        var beca = Otorgada();
        var condiciones = new[]
        {
            new ReglaDePermanencia("Promedio", TipoDeCondicion.Numero, true, true, 15, null,
                ConsecuenciaDePermanencia.LlamadoDeAtencion),
            new ReglaDePermanencia("Inscripción", TipoDeCondicion.SiNo, true, false, null, null,
                ConsecuenciaDePermanencia.Suspension),
        };
        var valores = new Dictionary<string, ValorAcademico> { ["Inscripción"] = new(SiNo: false) };
        var evaluacion = EvaluadorDePermanencia.Evaluar(beca, beca.PeriodoAcademicoId, 14, condiciones, valores, false)!;

        evaluacion.Evaluacion.CumplePermanencia.Should().BeFalse();
        evaluacion.Evaluacion.HayConsecuenciaPendiente.Should().BeTrue();
        evaluacion.Condiciones.Should().HaveCount(2).And.OnlyContain(r => !r.Cumple);
        evaluacion.Consecuencia.Should().Be(ConsecuenciaDePermanencia.Suspension);
        valores["Inscripción"] = new(SiNo: true);
        var cumple = EvaluadorDePermanencia.Evaluar(beca, beca.PeriodoAcademicoId, 15, condiciones, valores, false)!;
        cumple.Evaluacion.CumplePermanencia.Should().BeTrue();
        cumple.Consecuencia.Should().BeNull();
    }

    [Fact]
    public void Solicitar_fuera_de_la_ventana_falla()
    {
        var beca = Otorgada();
        beca.Activar(Decision());
        var ventana = new VentanaDeRenovacion(beca.ProgramaId, Guid.NewGuid(), PeriodoAcademico.Crear("2028-1").Valor,
            Ahora.AddDays(-2), Ahora.AddDays(-1));

        beca.SolicitarRenovacion(Guid.NewGuid(), ventana, beca.MontoAprobadoDelPeriodo, Decision())
            .Error.Mensaje.Should().Contain(ventana.Hasta.ToString("dd/MM/yyyy"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Resultado_repetido_no_admite_contradiccion(bool aceptada)
    {
        var b = Otorgada();
        b.Activar(Decision());
        var v = new VentanaDeRenovacion(b.ProgramaId, Guid.NewGuid(), PeriodoAcademico.Crear("2028-1").Valor, Ahora, Ahora.AddDays(1));
        var r = b.SolicitarRenovacion(Guid.NewGuid(), v, b.MontoAprobadoDelPeriodo, Decision()).Valor;
        r.Resultado.Should().Be(ResultadoDeReserva.ReservaSolicitada);
        Guid? id = aceptada ? Guid.NewGuid() : null;
        for (var i = 0; i < 2; i++)
            b.RegistrarResultadoDeReserva(r.Id, id, Decision()).EsExito.Should().BeTrue();
        r.Resultado.Should().Be(aceptada ? ResultadoDeReserva.Reservado : ResultadoDeReserva.SinReserva);
        b.RegistrarResultadoDeReserva(r.Id, Guid.NewGuid(), Decision()).EsFallo.Should().BeTrue();
    }

    [Fact]
    public void Sin_costo_se_registra_pero_no_admite_reserva()
    {
        var b = Otorgada();
        b.Activar(Decision());
        var v = new VentanaDeRenovacion(b.ProgramaId, Guid.NewGuid(), PeriodoAcademico.Crear("2028-1").Valor, Ahora.AddDays(-1), Ahora);
        var r = b.SolicitarRenovacion(Guid.NewGuid(), v, null, Decision()).Valor;
        r.Resultado.Should().Be(ResultadoDeReserva.MontoPendienteDeCalcular);
        b.RegistrarResultadoDeReserva(r.Id, Guid.NewGuid(), Decision()).EsFallo.Should().BeTrue();
    }
}
