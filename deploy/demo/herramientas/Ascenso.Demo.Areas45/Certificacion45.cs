using System.Text.Json;
using Ascenso.Demo.Certificacion;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Domain.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Microsoft.EntityFrameworkCore;
using G = Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal sealed record ContextoCertificacion45(Guid Persona, Guid Becario, Guid Programa, Guid Coordinador,
    Guid PeriodoId, string Periodo);

internal static class Certificacion45
{
    private sealed record Caso(int Numero, string Nombre, string[] Cuotas, int Limite = 15,
        bool Temporizado = false, bool Suspendida = false, bool Certificado = false,
        bool DuracionCumplida = false, bool Pausa = false);

    private static readonly Caso[] Casos =
    [
        new(1, "HU42 · programación inicial", []),
        new(2, "HU43 · confirmación con OTP y cuota futura", ["Programado", "Programado"]),
        new(3, "HU44 · resolución y reprogramación", ["Programado", "Fallido", "Devuelto"]),
        new(4, "HU45 · suspender con pago previo y cuota futura", ["Pagado", "Programado"]),
        new(5, "HU46 · revisión vencida", ["Detenido"], Temporizado: true, Suspendida: true),
        new(6, "HU47 · reactivación con constancia", ["Detenido"], Suspendida: true, Certificado: true),
        new(7, "HU48 · revocación con OTP", ["Pagado", "Programado"]),
        new(8, "HU51–55 · entrega y evaluación académica", []),
        new(9, "HU53 · reporte vencido sin entrega", [], -15, Temporizado: true),
        new(10, "HU56 · solicitud de renovación", []),
        new(11, "HU56/58 · duración cumplida", [], DuracionCumplida: true),
        new(12, "HU59 · solicitar pausa", ["Programado"]),
        new(13, "HU60 · aprobar pausa", ["Programado"], Pausa: true),
        new(14, "HU60 · rechazar pausa", ["Programado"], Pausa: true),
        new(15, "HU51/53 · entrega tardía", [], -1, Temporizado: true),
        new(IdentificadoresCertificacion.CasoConsentimiento, "HU67 · consentimiento de presentación", [])
    ];

    private static readonly Guid Universidad = Guid.Parse("123d0000-0000-4000-8000-000000000510");

    internal static Guid Id(int lote, int caso, int sufijo = 0) =>
        IdentificadoresCertificacion.Areas45(lote, caso, sufijo);

    internal static async Task EjecutarAsync(G.GestionDeBecasDbContext gestion, DesembolsosDbContext pagos,
        ContextoCertificacion45 contexto, int lote, bool temporizados, bool verificar)
    {
        var periodo = PeriodoAcademico.Crear(contexto.Periodo).Valor;
        var ahora = DateTimeOffset.UtcNow;
        var hoy = DateOnly.FromDateTime(ahora.ToOffset(TimeSpan.FromHours(-4)).DateTime);
        var cuenta = await pagos.DatosDePago.AsNoTracking().SingleOrDefaultAsync(x => x.BecarioId == contexto.Becario);
        if (cuenta == null) throw new InvalidOperationException("Faltan los datos de pago demo de Áreas 4 y 5.");

        await using var tg = await gestion.Database.BeginTransactionAsync();
        await using var tp = await pagos.Database.BeginTransactionAsync();
        foreach (var caso in Casos.Where(c => !c.Temporizado || temporizados))
        {
            Guid Reserva(int sufijo) => Id(lote, caso.Numero, sufijo);
            var id = Reserva(0);
            var estado = caso.Suspendida ? "Suspendida" : "Activa";
            var version = caso.Suspendida ? 3 : 2;
            var revision = hoy.AddDays(caso.Numero == 5 ? -1 : 30);
            var beca = await gestion.Becas.FindAsync(id);
            var replica = await pagos.BecasParaPagos.FindAsync(id);
            if (beca != null && (beca.PersonaId != contexto.Persona || beca.BecarioId != contexto.Becario ||
                beca.ProgramaId != contexto.Programa || beca.OfertaId != Reserva(1)) ||
                replica != null && (replica.BecarioId != contexto.Becario || replica.ProgramaId != contexto.Programa))
                throw new InvalidOperationException($"El identificador {id} pertenece a otro escenario.");

            if (!verificar && beca == null)
            {
                if (replica != null) throw new InvalidOperationException($"Falta la beca de origen de {id}.");
                beca = new G.BecaFila
                {
                    Id = id, OfertaId = Reserva(1), PersonaId = contexto.Persona, BecarioId = contexto.Becario,
                    ProgramaId = contexto.Programa, UniversidadId = Universidad, PeriodoActual = contexto.Periodo,
                    PeriodoAcademicoId = contexto.PeriodoId, Estado = estado, VersionDeEstado = version,
                    VersionFinanciera = version, MontoAprobadoDelPeriodo = 600, Moneda = "USD",
                    DuracionEnPeriodos = 4, PeriodosCubiertos = caso.DuracionCumplida ? 4 : 1,
                    CompromisoAprobado = true
                };
                if (caso.Suspendida)
                {
                    beca.SuspensionId = Reserva(7);
                    beca.TipoSuspension = "PorIncumplimientoORevision";
                    beca.MotivoSuspension = "Revisión académica de certificación";
                    beca.AccionEsperada = "Presentar constancia de matrícula";
                    beca.FechaDeRevision = revision;
                    beca.ActorSuspension = contexto.Coordinador;
                    beca.SuspendidaEn = ahora.AddDays(-2);
                }
                gestion.Becas.Add(beca);
                await gestion.SaveChangesAsync();
                await gestion.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO seguimientos_academicos
                        (id,beca_id,periodo_academico_id,periodo,limite,version,version_certificada,discrepancia,retiro_informado,sin_certificacion)
                    VALUES ({Reserva(8)},{id},{contexto.PeriodoId},{contexto.Periodo},{hoy.AddDays(caso.Limite)},0,0,false,false,false)
                    """);

                if (caso.Certificado && !await new G.ReportesAcademicosCertificados(gestion).RegistrarAsync(id,
                    contexto.PeriodoId, new(1, Universidad, 17, 20, 5, 0, true,
                        $"CERT-L{lote:D2}-HU47", new Dictionary<string, ValorAcademico>(), "Inscrito"), default))
                    throw new InvalidOperationException($"No se pudo sembrar la constancia de {id}.");

                if (caso.Pausa)
                {
                    var inicio = hoy.AddDays(3);
                    gestion.Add(new SolicitudDePausa(Reserva(9), id, contexto.PeriodoId,
                        "Motivo ficticio de certificación", inicio, inicio.AddDays(7),
                        $"becas/{id}/periodos/{contexto.PeriodoId}/pausas/{Reserva(9)}/justificante.pdf",
                        30, contexto.Coordinador, false, contexto.Persona, ahora));
                }
                await gestion.SaveChangesAsync();
            }

            if (!verificar && replica == null && beca != null)
            {
                if (beca.VersionDeEstado != version || beca.Estado != estado || beca.PeriodoActual != contexto.Periodo)
                    throw new InvalidOperationException($"La beca {id} avanzó antes de completar su réplica.");
                var suspension = beca.SuspensionId is { } sid ? JsonSerializer.Serialize(new
                {
                    SuspensionId = sid, Tipo = beca.TipoSuspension, Motivo = beca.MotivoSuspension,
                    AccionEsperada = beca.AccionEsperada, FechaDeRevision = beca.FechaDeRevision,
                    RevisionIndefinida = false
                }) : null;
                replica = new BecaParaPagosFila
                {
                    BecaId = id, BecarioId = contexto.Becario, ProgramaId = contexto.Programa, UniversidadId = Universidad,
                    Estado = estado, MontoAprobadoDelPeriodo = 600, Moneda = "USD", Periodo = contexto.Periodo,
                    PeriodoAnio = periodo.Anio, PeriodoNumero = periodo.Numero, CompromisoAprobado = true,
                    VersionDeEstado = version, VersionFinanciera = version, ActualizadaEn = ahora, Suspension = suspension
                };
                pagos.BecasParaPagos.Add(replica);
                if (beca.SuspensionId is { } suspensionId)
                    pagos.Add(RevisionDeSuspension.Registrar(suspensionId, id, contexto.Programa, beca.TipoSuspension!,
                        beca.MotivoSuspension!, beca.FechaDeRevision, beca.SuspendidaEn!.Value, version).Valor);

                if (caso.Cuotas.Length > 0)
                {
                    pagos.Calendarios.Add(new CalendarioFila
                    {
                        CalendarioId = Reserva(2), BecaId = id, BecarioId = contexto.Becario,
                        Periodo = contexto.Periodo, PeriodoAnio = periodo.Anio, PeriodoNumero = periodo.Numero,
                        Modalidad = "Mensual", MontoAprobado = 600, Moneda = "USD", CreadoEn = ahora, ActualizadoEn = ahora
                    });
                    for (var i = 0; i < caso.Cuotas.Length; i++)
                    {
                        var estadoCuota = caso.Cuotas[i];
                        var dias = estadoCuota is "Pagado" or "Fallido" or "Devuelto" ? -15 + i :
                            i == 0 && caso.Numero is 2 or 3 ? -1 : 10 + i;
                        var fecha = hoy.AddDays(dias);
                        var cuota = new DesembolsoFila
                        {
                            DesembolsoId = Reserva(3 + i), CalendarioId = Reserva(2), Monto = 200,
                            FechaProgramada = fecha, DestinatarioId = contexto.Becario,
                            DestinatarioTipo = "Becario", Estado = estadoCuota
                        };
                        if (estadoCuota is "Pagado" or "Devuelto")
                        {
                            cuota.PagoFecha = fecha;
                            cuota.PagoMonto = cuota.Monto;
                            cuota.PagoMoneda = "USD";
                            cuota.PagoMetodo = "Transferencia";
                            cuota.PagoReferencia = $"CERT-L{lote:D2}-{caso.Numero:D2}-{i}";
                            cuota.PagoDestinatarioId = contexto.Becario;
                            cuota.PagoDestinatarioTipo = "Becario";
                            cuota.PagoCuentaDestinoEnmascarada = DatosBancarios.Enmascarar(cuenta.UltimosCuatro);
                            cuota.ConfirmadoEn = ahora.AddDays(dias);
                        }
                        if (estadoCuota == "Fallido")
                        {
                            cuota.FallaFecha = fecha;
                            cuota.FallaMotivo = "Transferencia rechazada";
                            cuota.FallidoEn = ahora.AddDays(dias);
                        }
                        if (estadoCuota == "Devuelto")
                        {
                            cuota.DevolucionFecha = fecha.AddDays(1);
                            cuota.DevolucionMonto = cuota.Monto;
                            cuota.DevolucionMoneda = "USD";
                            cuota.DevolucionMotivo = "Devolución bancaria";
                            cuota.DevueltoEn = ahora.AddDays(dias + 1);
                        }
                        pagos.Desembolsos.Add(cuota);
                    }
                }
                await pagos.SaveChangesAsync();
            }

            if (beca == null || replica == null ||
                !await gestion.Database.SqlQuery<int>($"""
                    SELECT 1 AS "Value" FROM seguimientos_academicos WHERE id={Reserva(8)} AND beca_id={id}
                    """).AnyAsync())
                throw new InvalidOperationException($"Faltan la beca, el seguimiento o la réplica de {id}.");
            var pausaId = Reserva(9);
            if (caso.Pausa && !await gestion.Set<SolicitudDePausa>().AnyAsync(p => p.Id == pausaId && p.BecaId == id))
                throw new InvalidOperationException($"Falta la solicitud de pausa de {id}.");
            if (caso.Cuotas.Length > 0)
            {
                var calendarioId = Reserva(2);
                var calendario = await pagos.Calendarios.FindAsync(calendarioId);
                if (calendario?.BecaId != id || calendario.BecarioId != contexto.Becario)
                    throw new InvalidOperationException($"Falta el calendario de {id}.");
                for (var i = 0; i < caso.Cuotas.Length; i++)
                {
                    var cuotaId = Reserva(3 + i);
                    if (!await pagos.Desembolsos.AnyAsync(x => x.DesembolsoId == cuotaId && x.CalendarioId == calendarioId))
                        throw new InvalidOperationException($"Falta la cuota {i + 1} de {id}.");
                }
            }
            Console.WriteLine($"L{lote:D2} | {caso.Nombre} | beca {id} | {beca.Estado} / pagos {replica.Estado}");
        }
        await tg.CommitAsync();
        await tp.CommitAsync();
    }
}
