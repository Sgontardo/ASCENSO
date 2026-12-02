# 15 · Capa de aplicación: casos de uso

**HU:** HU-26 a HU-39

*El caso de uso solo orquesta: cargar (repositorio, puertos) → servicio de dominio → agregado (reglas y evento) → devolver `Result`. **Ni un `if` de negocio en el manejador.** Guardar, escribir la bitácora y dejar los eventos en el outbox lo hace la unidad de trabajo dentro de `TransaccionBehavior`.*

**Cómo se implementa** (patrón de la HU-26, alineado con D-A2-01 del Área 2): cada comando o consulta es un `IRequest<Result<T>>` de MediatR. Los comandos (`ICommand`) pasan por `AutorizacionBehavior` (tipo de usuario + 2FA, declarado por comando) → `AlcanceDelProgramaBehavior` (Coordinador responsable, Postulante o Becario dueño) → `ValidacionBehavior` (FluentValidation) → `TransaccionBehavior`. Los errores esperados son `Error` dentro de un `Result`.

## Comandos y consultas por HU

| HU | Comando / Consulta (`Ascenso.Programas.Application`) | Autorización | Agregado · método |
|---|---|---|---|
| HU-26 | `RegistrarPrograma`, `ModificarPrograma`, `CambiarCoordinador`, `AumentarCupo` | Dirección + 2FA | `ProgramaDeBeca.Registrar / Modificar / AsignarCoordinador / AumentarCupo` |
| HU-27 | `GuardarConfiguracionDelPrograma`, `EnviarConfiguracionAAprobacion`; consultas `ObtenerUniversidadesElegibles`, `ObtenerConfiguracion` | Coordinador responsable + 2FA | `IUniversidadesElegiblesReader` → `ProgramaDeBeca.GuardarConfiguracion / EnviarAAprobacion` (con `VerificadorDeCompletitud`) |
| HU-28 | `AprobarPrograma`, `DevolverPrograma`; consultas `ObtenerProgramasPendientesDeAprobacion`, `ObtenerResumenDeRevision` y `ConsultarSiPuedePublicarCiclos` (esta última también para el Coordinador) | Dirección + 2FA | `ProgramaDeBeca.Aprobar / Devolver / PuedePublicarCiclos` |
| HU-29 | `RegistrarDonante`, `ActualizarContactoDelDonante`, `DesactivarDonante`, `RegistrarAporte`, `RegistrarAjusteDeAporte`; consultas `BuscarDonantes`, `AportesPorDonante`, `AportesPorPrograma` | Finanzas o Dirección + 2FA | `Donante.*` · `IDonanteReader` → `ProgramaDeBeca.RegistrarAporte / RegistrarAjuste` |
| HU-30 | `RegistrarUniversidadAliada`, `RenovarConvenio`, `AgregarCarreraAlConvenio`, `RetirarCarreraDelConvenio`, `CambiarDatosBancariosDeLaUniversidad` (+ OTP); proceso `VencerConveniosCumplidos` | Dirección + 2FA (Sistema en el proceso) | `IAlmacenDeDocumentos` → `UniversidadAliada.*` |
| HU-31 | `RegistrarCostosDeMatricula`, `CorregirCostoDeMatricula`; consulta `HistorialDeCostos` | Dirección + 2FA | `IUsoDeCostosDeMatricula` → `UniversidadAliada.RegistrarCostos / CorregirCosto` |
| HU-32 | consultas `PresupuestoDeProgramas`, `DetalleDelPresupuesto` + hub SignalR `PresupuestoHub` | Finanzas, Dirección o Coordinador responsable + 2FA | Modelo de lectura `presupuesto_de_programa` (actualizado por eventos). **Nunca** se decide con él. |
| HU-33 | `ReservarPresupuesto` (interno), `LiberarReserva` (interno); puerto `IPresupuestoProgramaPort` para Áreas 4 y 5 | Sistema / servicio a servicio | `IProgramaRepository.ObtenerParaReservarAsync` (FOR UPDATE) → `ProgramaDeBeca.Reservar / Liberar / ImputarDesembolso / RevertirDesembolso` |
| HU-34 | `EmitirOfertas` (lote; cada postulación en su propia transacción, FA-6); consulta `PostulacionesSeleccionadas` | Coordinador responsable + 2FA | `ServicioDeNoDobleBeneficio` → `CalculadoraDeMontoDeOferta` → carta + Firebase → `ProgramaDeBeca.Reservar` + `OfertaDeBeca.Emitir` |
| HU-35 | `AceptarOferta`, `RechazarOferta`; consulta `ObtenerMiOferta` | Postulante dueño | `ServicioDeNoDobleBeneficio` (regla B) → `OfertaDeBeca.Aceptar` + `Becario.Habilitar` + `CompromisoDelBecario.Requerir` · `OfertaDeBeca.Rechazar` |
| HU-36 | proceso `ExpirarOfertasVencidas` (Hangfire, cada 5 minutos) | Sistema | `OfertaDeBeca.Expirar` → manejador `LiberarReservaDeLaOferta` |
| HU-37 | `CargarCompromisoFirmado`; consulta `DescargarCompromisoDelPrograma`; proceso `AlertarCompromisosVencidos` (diario) | Becario dueño (Sistema en el proceso) | `IAlmacenDeDocumentos` → `CompromisoDelBecario.Cargar / AlertarVencimiento` |
| HU-38 | `AprobarCompromiso`, `RechazarCompromiso`; consulta `CompromisosPorRevisar` | Coordinador responsable + 2FA, sin conflicto con el becario | `IConsultaEstadoBeca` → `CompromisoDelBecario.Aprobar / Rechazar` |
| HU-39 | consultas `HistorialPorPersona`, `HistorialPorPrograma`, `HistorialPorPeriodo` | Coordinador, Dirección o Finanzas + 2FA (comité: denegado) | Modelo de lectura `historial_de_becas` + `PoliticaDeVisibilidadDelHistorial` |

Consultas de lectura (HU-32, HU-39, bandejas) devuelven DTOs, nunca entidades. El modelo de lectura del historial también sirve el puerto `IBecasVigentesPort` del Área 1.

## Procesos programados (Hangfire)

| Proceso | Frecuencia | HU | Idempotencia |
|---|---|---|---|
| `ExpirarOfertasVencidas` *(HU-36, implementado: `ExpiracionDeOfertas` + `TrabajoExpirarOfertas`)* | Cada 5 minutos | HU-36 | Solo toma ofertas que siguen Emitidas; la liberación usa `OperacionId = OfertaId` (CA-36.4). |
| `VencerConveniosCumplidos` | Diario 00:05 | HU-30 | Solo convenios que siguen Vigentes. |
| `AlertarCompromisosVencidos` *(HU-37, implementado)* | Diario 00:10 | HU-37 FA-3 | Bandera `AlertaDeVencimientoEmitida`. |
| `DespacharOutbox` | Cada minuto | Todas | Marca de entregado por mensaje; reintento con espera creciente. |

## Modelos de lectura (CQRS)

| Modelo | Se alimenta de | Sirve a |
|---|---|---|
| `presupuesto_de_programa` | `ProgramaDeBecaRegistrado`, `ProgramaDeBecaModificado`, `CoordinadorDeProgramaAsignado`, `ConfiguracionDeProgramaEnviada`, `ProgramaDeBecaAprobado`, `ProgramaDeBecaDevuelto`, `AporteRegistrado`, `AporteAjustado`, `PresupuestoReservado`, `PresupuestoLiberado`. Pendientes `DesembolsoImputado` y `DesembolsoRevertido`. | HU-32 (pantalla + SignalR), reportería del Área 6 |
| `historial_de_becas` *(HU-39, implementado: `historial_postulaciones`, `historial_becas`, `historial_desembolsos`, `historial_reportes`)* | Eventos de postulación (Área 1), oferta (este), beca (Área 5) y desembolso (Área 4) | HU-39, `IBecasVigentesPort` (Área 1), `IBecasVigentesReader` (HU-34, HU-35) |

La proyección de desembolsos conserva el importe devuelto aunque llegue antes del pago. Calcula el neto por desembolso con un mínimo de cero. El receptor confirma la actualización y la deduplicación de cada evento en la misma transacción.
| `postulaciones_seleccionadas` | `RankingEmitido`, `PostulanteDeListaDeEsperaPropuesto`, `OfertaEmitida` | Bandeja de HU-34 |

## Ejemplo — HU-34 (emitir una oferta)

```csharp
internal sealed class EmitirOfertaHandler : IRequestHandler<EmitirOferta, Result<OfertaEmitidaDto>>
{
    public async Task<Result<OfertaEmitidaDto>> Handle(EmitirOferta cmd, CancellationToken ct)
    {
        var seleccionada = await _seleccionadas.Obtener(cmd.PostulacionId, ct);           // CA-34.3, CA-34.4
        if (seleccionada is null) return OfertaErrors.PostulacionNoSeleccionada;

        var programa = await _programas.ObtenerParaReservarAsync(seleccionada.ProgramaId, ct); // FOR UPDATE (HU-33)
        var becas    = await _becasVigentes.DelPostulante(seleccionada.Identificacion, ct);
        var doble    = _noDobleBeneficio.Verificar(becas, programa, seleccionada.PeriodoId);   // FA-1, CA-34.5
        if (doble.ImpideEmitir) return await RechazarPorDobleBeneficio(seleccionada, doble, ct);

        var costo = await _universidades.CostoDe(seleccionada.UniversidadId, seleccionada.CarreraId, seleccionada.PeriodoId, ct);
        var monto = _calculadora.Calcular(programa.Cobertura, costo);                          // FA-3, CA-31.5
        if (monto.EsFallo) return await AlertarCostoFaltante(seleccionada, ct);

        var ofertaId = OfertaId.Nuevo();
        var reserva  = programa.Reservar(SolicitudDeReserva.ParaOferta(ofertaId, seleccionada.PeriodoId, monto.Valor.Monto), _reloj.Ahora);
        if (reserva.FueRechazada) return OfertaErrors.ReservaRechazada(reserva);               // FA-2, CA-34.6

        var carta = await _cartas.GenerarYGuardar(seleccionada, programa, monto.Valor, ct);    // Firebase (RN-13)
        var oferta = OfertaDeBeca.Emitir(ofertaId, seleccionada, monto.Valor, programa.Configuracion!, carta, reserva.ReservaId, _reloj.Ahora);
        await _ofertas.AgregarAsync(oferta, ct);
        _compensaciones.SiFallaLaTransaccion(() => _almacen.Borrar(carta.Archivo));            // FA-4, CA-34.7: todo o nada
        return OfertaEmitidaDto.Desde(oferta);
    }
}
```

`TransaccionBehavior` confirma programa (reserva) + oferta + bitácora + outbox juntos. Si algo falla, nada queda: ni oferta, ni reserva, ni archivo.
