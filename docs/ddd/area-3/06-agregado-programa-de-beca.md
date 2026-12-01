# 06 · Agregado ProgramaDeBeca (core)

**HU:** HU-26, HU-27, HU-28, HU-29 (aportes y ajustes), HU-32, HU-33 · **RF:** RF-11, RF-12, RF-13

Ya implementado en parte por la HU-26 (`src/Programas/Ascenso.Programas.Domain/Programas/ProgramaDeBeca.cs`). Este documento describe el agregado **completo**; lo marcado *(HU-26)* ya existe, el resto lo agregan las HU que se indican.

## Estado

`ProgramaId`, `NombrePrograma`, `Descripcion`, `PeriodoInicioId`, `Cobertura`, `Cupo`, `DuracionEnPeriodos`, `PermiteAcumulacion`, `ExigeCompromiso`, `CoordinadorId`, `EstadoPrograma` *(HU-26)* · `Aportes[]` *(HU-26)*, `Ajustes[]`, `Configuracion` *(HU-27)*, `VersionDeRevision`, `EnviadoAAprobacionEn`, `UltimasObservaciones`, `HistorialDeRevisiones[]` *(HU-28)*, `Reservas[]`.

El estado se guarda como el enum `EstadoPrograma`, pero las transiciones las decide un objeto de estado interno (`EstadoDelPrograma`, patrón State, HU-28): cada estado define si permite enviar, aprobar, devolver, editar la configuración y publicar ciclos.

| Entidad hija | Atributos | Estados |
|---|---|---|
| `Aporte` | `AporteId`, `DonanteId`, `PeriodoAcademicoId`, `Monto` (> 0), `FechaDelAporte`, `ReferenciaDelAcuerdo`, `RegistradoEn`, `RegistradoPor` | — (inmutable, RD-10) |
| `AjusteDeAporte` | `AjusteId`, `AporteOriginalId`, `Monto` (≠ 0, puede ser negativo), `Justificacion`, `RegistradoEn`, `RegistradoPor` | — (inmutable) |
| `ConfiguracionDelPrograma` | `UniversidadesElegibles[]`, `CondicionesDePermanencia[]`, `ReglasDeRenovacion`, `PlazosDelPrograma`, `TextoDelCompromiso?` | — (el programa gobierna el estado) |
| `ReservaDePresupuesto` | `ReservaId`, `OrigenDeReserva` (`Oferta`, `Beca`, `Renovacion`), `OrigenId`, `PeriodoAcademicoId`, `MontoReservado`, `MontoDesembolsado`, `OcupaCupo`, `OperacionesAplicadas[]` | `Vigente`, `Liberada` |

## Cálculos (sin setter, nunca se persisten como dato editable)

| Propiedad | Fórmula | CA |
|---|---|---|
| `PresupuestoTotal` | Σ `Aporte.Monto` + Σ `AjusteDeAporte.Monto` | CA-26.1, CA-26.4, CA-29.2 |
| `Comprometido` | Σ (`MontoReservado` − `MontoDesembolsado`) de las reservas Vigentes | CA-32.1, CA-32.3 |
| `Desembolsado` | Σ `MontoDesembolsado` de todas las reservas (Vigentes y Liberadas) | CA-32.1 |
| `Disponible` | `PresupuestoTotal` − `Comprometido` − `Desembolsado` *(HU-33, implementado)*. El ajuste negativo de un aporte tampoco puede dejarlo bajo cero (CA-29.5). | CA-32.1 (50.000 − 20.000 − 12.000 = 18.000), CA-29.5 |
| `CupoOcupado` | cantidad de reservas Vigentes con `OcupaCupo` (ofertas Emitidas y becas que ocupan cupo) | CA-32.2 |
| `CupoDisponible` | `Cupo` − `CupoOcupado` | CA-32.2 (10 − 2 − 6 = 2) |
| `ComprometidoPor(origen)` *(HU-32)* | Σ pendiente de las reservas Vigentes de ese origen: ofertas emitidas, becas sin desembolsar, renovaciones pendientes | CA-32.1 (4.000 + 10.000 + 6.000 = 20.000) |

Una renovación reserva monto pero **no** cupo (la beca ya lo ocupa). Una oferta reserva el monto del **primer periodo** y un cupo; al aceptarse, la reserva cambia de origen a la beca y conserva el cupo.

## Transiciones del programa

```mermaid
stateDiagram-v2
    [*] --> EnConfiguracion : Registrar (HU-26)
    EnConfiguracion --> PendienteDeAprobacion : EnviarAAprobacion (HU-27, configuración completa)
    PendienteDeAprobacion --> Vigente : Aprobar (HU-28, Dirección)
    PendienteDeAprobacion --> EnConfiguracion : Devolver con observaciones (HU-28 FA-1)
```

| Desde \ Acción | Modificar datos | Guardar / enviar configuración | Aprobar / Devolver | Agregar aporte o ajuste | Aumentar cupo | Reservar |
|---|:-:|:-:|:-:|:-:|:-:|:-:|
| **En configuración** | ✔ | ✔ | ✘ | ✔ | ✔ | ✘ |
| **Pendiente de aprobación** | ✘ | ✘ | ✔ | ✔ | ✔ | ✘ |
| **Vigente** | ✘ (FA-5b) | ✘ (FA-6, ver D-A3-09) | ✘ | ✔ | ✔ | ✔ |

## Comportamiento

| Método | Parámetros clave | Evento(s) | HU |
|---|---|---|---|
| `Registrar` (fábrica) | nombre, periodo, cobertura, cupo, duración, acumulación, compromiso, coordinador, `NuevoAporte[]`, `ahora` | `ProgramaDeBecaRegistrado` | HU-26 *(HU-26)* |
| `Modificar` | datos del programa, `ahora` | `ProgramaDeBecaModificado` (valores anteriores y nuevos) | HU-26 FA-5 *(HU-26)* |
| `AsignarCoordinador` | `nuevoCoordinadorId`, `ahora` | `CoordinadorDeProgramaAsignado` (anterior y nuevo) | HU-26 FA-6 *(HU-26)* |
| Aumento de cupo vía `Modificar` | Datos vigentes, cupo mayor y fecha | `ProgramaDeBecaModificado` con cupo anterior y nuevo | HU-26 FA-5b. El agregado rechaza cambiar los demás datos o reducir el cupo. |
| `GuardarConfiguracion` | `ConfiguracionDelPrograma` (sin validar completitud), `actorId`, `ahora` | `ConfiguracionDeProgramaGuardada` | HU-27 FA-1 |
| `EnviarAAprobacion` | `actorId`, `ahora` (si falta algo, `Configuracion.Incompleta` y el estado no cambia) | `ConfiguracionDeProgramaEnviada` | HU-27 |
| `Aprobar` | `decisorId`, `versionRevisada`, `comentario?`, `ahora` | `ProgramaDeBecaAprobado` | HU-28 (CA-28.1) |
| `Devolver` | `decisorId`, `versionRevisada`, `Observaciones`, `ahora` | `ProgramaDeBecaDevuelto` | HU-28 FA-1 (CA-28.2) |
| `PuedePublicarCiclos` | — | — (verdadero solo en Vigente) | HU-28 (CA-28.4), consulta de la HU-03 |
| `RegistrarAporte` | `NuevoAporte(DonanteId, Dinero, PeriodoAcademicoId?, FechaDelAporte?, ReferenciaDelAcuerdo?)`, `registradoPor`, `ahora` | `AporteRegistrado` | HU-29. `AgregarAporte` (HU-26) delega aquí; los aportes iniciales de `Registrar` toman periodo = `PeriodoInicioId`, fecha = `ahora` y una referencia estándar |
| `RegistrarAjuste` | `AporteOriginalId`, `MontoDeAjuste` (±, ≠ 0), `Justificacion`, `registradoPor`, `ahora` | `AporteAjustado` | HU-29 FA-4, CA-29.5 |
| `Reservar` *(HU-33, implementado)* | `SolicitudDeReserva` (origen `Oferta` o `Renovacion`, id, periodo, monto, `OperacionId`), `ahora`. El agregado decide el cupo: la oferta lo ocupa, la renovación no. Devuelve `Result<ResultadoDeReserva>`: aceptada o rechazada (`PresupuestoInsuficiente`, `SinCupoDisponible`) con el monto pedido, el disponible y el cupo; los errores de entrada (`Programa.NoVigente`, `Reserva.MontoInvalido`, `Reserva.OrigenInvalido`, `Reserva.OrigenRequerido`, `Reserva.PeriodoRequerido`, `Reserva.OrigenYaReservado`) no dejan evento. Se llama con el programa cargado con `FOR UPDATE` (`IProgramaRepository.ObtenerParaReservarAsync`). | `PresupuestoReservado` o `ReservaDePresupuestoRechazada` | HU-33 |
| `TransferirReservaABeca` | `ofertaId`, `becaId`, `ahora` | — (sin cambio de cifras) | HU-35 |
| `ImputarDesembolso` | `becaId`, `Dinero`, `OperacionId` | `DesembolsoImputado` | Área 4 (`ConfirmarDesembolso`) |
| `RevertirDesembolso` | `becaId`, `Dinero`, `OperacionId` | `DesembolsoRevertido` | Área 4 (`RevertirDesembolso`) |
| `Liberar` *(HU-33, implementado)* | `origenId`, `OperacionId`, `ahora`. Devuelve el monto liberado (lo no desembolsado); si ya estaba liberada, 0 y sin evento; sin reserva del origen, `Reserva.NoEncontrada`. | `PresupuestoLiberado` (programa, monto, operación de origen) | HU-33 FA-4, HU-35 FA-2, HU-36, Área 5 |
| `VerificarCompletitud()` | — | — (devuelve `ResultadoDeCompletitud` con todos los faltantes) | HU-27 paso 8 |
| `EsResponsable(usuarioId)` | — | — | CA-26.5, CA-27.6 |

Los métodos que reciben `OperacionId` son **idempotentes**: si la operación ya se aplicó, devuelven éxito sin repetir el efecto ni el evento (CA-36.4, reintentos del Área 4).

## Modelo de lectura del presupuesto (HU-32, implementado)

`programas.vista_presupuesto_de_programas` (una fila por programa) se proyecta desde el agregado en la misma transacción que cada evento que cambia cifras o visibilidad (`ProyectorDelPresupuesto`), y publica `PresupuestoDelProgramaActualizado` por outbox para la actualización en vivo (SignalR en el servicio de notificaciones). Solo se usa para mostrar: reservar se decide sobre el agregado con bloqueo (HU-33).

## Reglas implícitas (HU-33, implementadas)

| Id | Regla | Error |
|---|---|---|
| RI-33.1 | Un mismo origen (oferta o renovación) tiene a lo sumo una reserva Vigente; tras liberarla puede reservar otra vez. | `Reserva.OrigenYaReservado` |
| RI-33.2 | El rechazo de una reserva se confirma en la transacción y queda en la bitácora aunque el presupuesto no cambie. | — (resultado `Rechazada`) |
| RI-33.3 | Liberar devuelve solo lo no desembolsado; lo desembolsado sigue contando en `Desembolsado`. | — |

## Invariantes

| ID | Invariante | Fuente | Error |
|---|---|---|---|
| INV-PRG-01 | `PresupuestoTotal` no tiene setter; se deriva de aportes y ajustes. | RD-09, CA-26.4 | — (no hay API para fijarlo) |
| INV-PRG-02 | Nace con al menos un aporte con monto > 0. | HU-26 FA-2, CA-26.2 | `Programa.SinAportes` |
| INV-PRG-03 | Aportes y ajustes no se modifican ni se eliminan. | RD-10, CA-29.4 | — (sin setters ni `Remove`) |
| INV-PRG-04 | `Disponible ≥ 0` después de cualquier reserva o ajuste. | RN-04, CA-29.5, CA-33.6 | `Programa.PresupuestoInsuficiente` / `ReservaDePresupuestoRechazada` |
| INV-PRG-05 | `CupoDisponible ≥ 0` después de cualquier reserva con cupo. | RN-04, CA-33.3 | rechazo "sin cupo disponible" |
| INV-PRG-06 | Solo se reserva en un programa Vigente. | HU-33 precondición | `Programa.NoVigente` |
| INV-PRG-07 | Vigente solo admite aportes, ajustes y aumento de cupo; el cupo nunca baja por debajo de lo ocupado. | HU-26 FA-5b | `Programa.ModificacionNoPermitida`, `Programa.CupoNoAumenta` |
| INV-PRG-08 | Solo se envía a aprobación con la configuración completa. | HU-27 paso 8, CA-27.1 | `Configuracion.Incompleta` (con la lista de faltantes) |
| INV-PRG-09 | Cada condición de permanencia tiene consecuencia; la numérica tiene límite. | CA-27.4, HU-27 FA-3 | Faltantes `Configuracion.CondicionSinConsecuencia` y `Configuracion.CondicionNumericaSinLimite` dentro de `Configuracion.Incompleta`; al guardar, `Configuracion.LimitesInconsistentes` |
| INV-PRG-10 | Si el programa no exige compromiso, la configuración no lleva días ni texto del compromiso. | CA-27.5 | (se ignoran) |
| INV-PRG-17 | Aprobar y devolver solo sobre la versión revisada: `VersionDeRevision` nace en 1 y sube con cada cambio del agregado; una versión distinta se rechaza antes que la transición. | HU-28, design decisión 3 | `Revision.VersionDesactualizada` |
| INV-PRG-18 | Cada decisión de la Dirección queda en `HistorialDeRevisiones` (tipo, decisor, fecha, versión y texto), sin edición. | HU-28 spec §7, RN-03 | — |
| INV-PRG-16 | La configuración solo se guarda o envía con el programa En configuración; Pendiente de aprobación la rechaza y Vigente la rechaza pidiendo una nueva configuración desde el siguiente ciclo. | HU-27 FA-6, D-A3-09 | `Configuracion.ProgramaNoEditable`, `Configuracion.ProgramaVigente` |
| INV-PRG-11 | Solo pasa a Vigente por `Aprobar` desde Pendiente de aprobación; devolver exige observaciones no vacías. | HU-28, CA-28.3 | `Revision.NoEstaPendiente` (con el estado actual), `Revision.ObservacionesRequeridas`, `Revision.ObservacionesDemasiadoLargas` |
| INV-PRG-12 | Un ajuste referencia un aporte existente del mismo programa y tiene justificación. | HU-29 FA-4 | `Aporte.Inexistente`, `Ajuste.JustificacionInvalida` |
| INV-PRG-13 | El neto de un aporte (su monto más sus ajustes) nunca queda negativo: no se retira de un aporte más de lo que aportó. Regla implícita, documentada en el design de la HU-29. | HU-29 FA-4 (implícita) | `Aporte.NetoNegativo` |
| INV-PRG-13 | Una reserva se libera una sola vez; liberar devuelve solo lo no desembolsado. | CA-33.5, CA-36.4 | — (idempotente) |
| INV-PRG-14 | La unicidad del nombre por periodo la garantiza el índice único `(periodo_inicio_id, nombre_normalizado)`; el agregado no ve a otros programas. | CA-26.3 | `Programa.NombreRepetido` |
| INV-PRG-15 | Un desembolso imputado no supera lo pendiente de las reservas Vigentes de esa beca: ningún desembolso supera lo aprobado. | RN-04 | `Programa.DesembolsoSinReserva` |

Lo que **no** protege este agregado: que el usuario sea el Coordinador responsable o tenga 2FA (behaviors de aplicación), que la universidad tenga convenio Vigente al configurar (se verifica con `IUniversidadesElegiblesReader` antes de llamar a `GuardarConfiguracion`, CA-27.2 y CA-27.3), y que no haya ciclos abiertos ni becas vigentes (se pasa como dato a la aplicación, D-A3-09).

## Ejemplo (C#)

```csharp
public sealed class ProgramaDeBeca : AggregateRoot
{
    private readonly List<Aporte> _aportes = new();
    private readonly List<AjusteDeAporte> _ajustes = new();
    private readonly List<ReservaDePresupuesto> _reservas = new();

    public Dinero PresupuestoTotal => Dinero.SumarConSigno(
        _aportes.Select(a => a.Monto).Concat(_ajustes.Select(a => a.Monto)));      // RD-09
    public Dinero Comprometido => Dinero.Sumar(_reservas.Where(r => r.EstaVigente).Select(r => r.Pendiente));
    public Dinero Desembolsado => Dinero.Sumar(_reservas.Select(r => r.MontoDesembolsado));
    public Dinero Disponible   => PresupuestoTotal.Restar(Comprometido).Restar(Desembolsado);
    public int CupoDisponible  => Cupo.Valor - _reservas.Count(r => r.EstaVigente && r.OcupaCupo);

    /// HU-33: validar y reservar en una sola operación. El repositorio cargó el programa con FOR UPDATE.
    public ResultadoDeReserva Reservar(SolicitudDeReserva solicitud, DateTimeOffset ahora)
    {
        if (Estado != EstadoPrograma.Vigente)
            return ResultadoDeReserva.Rechazada(MotivoDeRechazo.ProgramaNoVigente, solicitud.Monto, Disponible);

        var existente = _reservas.FirstOrDefault(r => r.OperacionId == solicitud.OperacionId);
        if (existente is not null) return ResultadoDeReserva.Aceptada(existente.Id);    // idempotente

        if (solicitud.Monto.EsMayorQue(Disponible))                                       // FA-1, CA-33.2
            return Rechazar(solicitud, MotivoDeRechazo.PresupuestoInsuficiente, ahora);
        if (solicitud.OcupaCupo && CupoDisponible == 0)                                   // FA-2, CA-33.3
            return Rechazar(solicitud, MotivoDeRechazo.SinCupoDisponible, ahora);

        var reserva = ReservaDePresupuesto.Crear(solicitud, ahora);
        _reservas.Add(reserva);
        Raise(new PresupuestoReservado(Id, reserva.Id, solicitud.Origen, solicitud.OrigenId, solicitud.Monto, Disponible, ahora));
        return ResultadoDeReserva.Aceptada(reserva.Id);
    }

    private ResultadoDeReserva Rechazar(SolicitudDeReserva s, MotivoDeRechazo motivo, DateTimeOffset ahora)
    {
        // El rechazo es un resultado válido del negocio, no un error: el evento queda en la bitácora (D-A3-08).
        Raise(new ReservaDePresupuestoRechazada(Id, s.Origen, s.OrigenId, s.Monto, Disponible, motivo, ahora));
        return ResultadoDeReserva.Rechazada(motivo, s.Monto, Disponible);
    }
}
```
