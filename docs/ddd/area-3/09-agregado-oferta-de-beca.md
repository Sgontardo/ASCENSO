# 09 · Agregado OfertaDeBeca (core)

**HU:** HU-34, HU-35, HU-36 · **RF:** RF-15, RF-16

## Estado

`OfertaId`, `ProgramaId`, `CicloId`, `PostulacionId`, `PostulanteId`, `UniversidadId`, `CarreraId`, `PeriodoAcademicoId`, `OrigenDeOferta` (`Ranking`, `ListaDeEspera`), `Cobertura` (copia), `CostoDeReferenciaAplicado` (copia), `MontoPorPeriodo`, `DuracionEnPeriodos`, `CondicionesDePermanencia[]` (copia), `ExigeCompromiso`, `FechaLimiteDeRespuesta`, `CartaDeOtorgamiento`, `ReservaId`, `EstadoOferta`, `RespondidaEn?`, `MotivoDeRechazo?`, `Version`.

Todo lo que describe la beca prometida se **copia** al emitir: si mañana cambian la configuración del programa o el costo de matrícula, la oferta conserva lo que se le prometió al postulante.

## Transiciones

```mermaid
stateDiagram-v2
    [*] --> Emitida : Emitir (HU-34, con carta y reserva)
    Emitida --> Aceptada : Aceptar (HU-35, antes de la fecha límite)
    Emitida --> Rechazada : Rechazar (HU-35 FA-2, antes de la fecha límite)
    Emitida --> Expirada : Expirar (HU-36, después de la fecha límite, sin respuesta)
    Aceptada --> [*]
    Rechazada --> [*]
    Expirada --> [*]
```

| Desde \ Hacia | Aceptada | Rechazada | Expirada |
|---|:-:|:-:|:-:|
| **Emitida** | ✔ si `ahora ≤ límite` | ✔ si `ahora ≤ límite` | ✔ si `ahora > límite` |
| **Aceptada / Rechazada / Expirada** | ✘ (FA-5: sin efecto, se informa el estado) | ✘ | ✘ (no se expira dos veces, CA-36.4) |

## Comportamiento

| Método | Parámetros clave | Evento(s) | HU |
|---|---|---|---|
| `Emitir` (fábrica) *(HU-34, implementado)* | `ofertaId` (el mismo de la reserva), `DatosDeOferta` (postulación, ciclo, programa, postulante, universidad, carrera, periodo, origen), tipo de cobertura y costo aplicado (copias), monto por periodo (de `CalculadoraDeMontoDeOferta`), duración, condiciones de permanencia (copiadas como texto), `exigeCompromiso`, `diasParaResponder`, carta (`ReferenciaDeArchivo` del PDF en Firebase), `ReservaId`, `ahora`. Errores: `Oferta.CartaRequerida`, `Oferta.ReservaRequerida`, `Oferta.MontoInvalido`, `Oferta.DuracionInvalida`, `Oferta.PlazoDeRespuestaInvalido`. | `OfertaEmitida` | HU-34 pasos 5–8 |
| `Aceptar` *(HU-35, implementado)* | `postulanteId` (debe ser el dueño), `VerificacionDeDobleBeneficio` (regla B), `ahora` | `OfertaAceptada` | HU-35 pasos 3–6 |
| `Rechazar` *(HU-35, implementado)* | `postulanteId`, `motivo?`, `ahora` | `OfertaRechazada` | HU-35 FA-2 |
| `Expirar` *(HU-36, implementado)* | `ahora` | `OfertaExpirada` | HU-36 |
| `EstaVencida(ahora)` *(HU-36, implementado)* | — | — | HU-36 paso 1 |

## Invariantes

| ID | Invariante | Fuente | Error |
|---|---|---|---|
| INV-OFE-01 | Nace Emitida, con carta guardada y reserva aceptada; sin ellas no existe (todo o nada). | HU-34 FA-4, CA-34.7 | — (la fábrica exige ambos) |
| INV-OFE-02 | Solo una oferta Emitida o Aceptada por postulación. | HU-34 (única transición En evaluación → Otorgada) | `Oferta.YaExisteParaLaPostulacion` (índice único parcial) |
| INV-OFE-03 | Aceptar o rechazar solo si `ahora ≤ FechaLimiteDeRespuesta` (hora del servidor por `IReloj`). | RF-15, CA-35.4 | `Oferta.Vencida` |
| INV-OFE-04 | Expirar solo si sigue Emitida y `ahora > FechaLimiteDeRespuesta`. | CA-36.1, CA-36.3 | (el proceso la omite) |
| INV-OFE-05 | Una oferta respondida o expirada no cambia más. | HU-35 FA-5, CA-36.4 | `Oferta.YaRespondida` (sin evento) |
| INV-OFE-06 | Solo el postulante dueño responde. | HU-35 precondición | `Oferta.NoEsDelPostulante` |
| INV-OFE-07 | No se acepta si la regla B de no doble beneficio la impide; la oferta sigue Emitida. | RN-01, HU-35 FA-4, CA-35.6 | `Oferta.DobleBeneficio` |
| INV-OFE-08 | Expirada no es Rechazada. | CA-36.5 | — |
| INV-OFE-09 | La fecha límite = fecha de emisión + días configurados en el programa, al final del día (23:59:59 hora de Caracas). | HU-34 paso 5, CA-35.4 | — |

## Implementación de la HU-34

- Caso de uso `EmitirOfertaCommand` (una postulación, una transacción; la API procesa el lote en alcances separados, FA-6). Orden: bandeja → programa con `FOR UPDATE` → alcance → oferta previa → no doble beneficio → monto → reserva → carta → oferta.
- No emitir es un resultado (no un error) con su constancia: `PostulacionRechazadaPorDobleBeneficio`, `CostoDeMatriculaFaltante` o `ReservaDePresupuestoRechazada`.
- Bandeja `postulaciones_seleccionadas` alimentada por `RankingEmitido` y `PostulanteDeListaDeEsperaPropuesto` (Área 2).
- Becas vigentes (`IBecasVigentesReader`): por ahora las ofertas Emitidas y Aceptadas del servicio; la HU-39 sumará las becas del Área 5.
- Carta PDF con un generador propio (`GeneradorDeCartaPdf`), guardada en `cartas/{programaId}/{ofertaId}.pdf`.

## Implementación de la HU-35

- `Aceptar(postulanteId, verificación, becaId, becarioId, ahora)` y `Rechazar(postulanteId, motivo?, ahora)`; `Version` sube y es token de concurrencia (dos respuestas simultáneas: solo una).
- `OfertaAceptada` lleva el `BecaId` que genera el Área 3: el Área 5 crea la beca con ese id (D-A3-03). El mismo comando habilita al `Becario` y, si el programa lo exige, requiere el compromiso.
- Al rechazar, el mismo comando libera la reserva con el programa bloqueado (`OperacionId = OfertaId`).
- Al aceptar, `ProgramaDeBeca.VincularReservaABeca` conserva la reserva bajo el bloqueo del programa y cambia su origen a la beca. `OfertaAceptada` actualiza el desglose de presupuesto en la misma transacción.
- Reglas implícitas: RI-35.1 rechazar también exige estar en plazo; RI-35.2 al aceptar solo se revalida la regla B.
- Supuesto: el `PostulanteId` del Área 1 es el `sub` de Keycloak del postulante (rol `Postulante`, sin 2FA).

## Lo que pasa fuera del agregado (y por qué)

| Paso | Quién | Por qué no lo hace la oferta |
|---|---|---|
| Revalidar no doble beneficio (reglas A y B) antes de emitir | `ServicioDeNoDobleBeneficio` con `IBecasVigentesReader` | Necesita becas de otros programas (modelo de lectura del historial). |
| Calcular el monto del primer periodo | `CalculadoraDeMontoDeOferta` (`Cobertura.CalcularMonto(costo)`) | Combina el programa y el costo de la universidad. |
| Reservar presupuesto y cupo | `ProgramaDeBeca.Reservar` | Es el custodio del presupuesto (HU-33). |
| Generar la carta PDF y guardarla en Firebase | `IGeneradorDeCartaDeOtorgamiento`, `IAlmacenDeDocumentos` | Infraestructura; se hace **antes** de abrir la transacción, y si la transacción falla el archivo huérfano se borra (D-A3-02). |
| Pasar la postulación a Otorgada | Área 1, al recibir `OfertaEmitida` | La postulación es del Área 1. |
| Liberar la reserva al rechazar o expirar | Manejador `LiberarReservaDeLaOferta` → `ProgramaDeBeca.Liberar` | Otro agregado: consistencia eventual dentro del mismo servicio, idempotente por `OperacionId = OfertaId`. |
| Crear la Beca y habilitar al Becario | `Becario.Habilitar` + evento al Área 5 | Ver [11](11-entidad-becario.md) y D-A3-03. |

## Ejemplo (C#)

```csharp
public Result Aceptar(PostulanteId quien, VerificacionDeDobleBeneficio verificacion, DateTimeOffset ahora)
{
    if (quien != PostulanteId)               return Result.Failure(OfertaErrors.NoEsDelPostulante);
    if (Estado != EstadoOferta.Emitida)      return Result.Failure(OfertaErrors.YaRespondida(Estado));   // FA-5
    if (ahora > FechaLimiteDeRespuesta)      return Result.Failure(OfertaErrors.Vencida);                 // FA-3, CA-35.4
    if (verificacion.ImpideAceptar)          return Result.Failure(OfertaErrors.DobleBeneficio);          // FA-4, CA-35.6

    Estado = EstadoOferta.Aceptada;
    RespondidaEn = ahora;
    Raise(new OfertaAceptada(Id, ProgramaId, PostulacionId, PostulanteId, PeriodoAcademicoId,
        MontoPorPeriodo, Duracion, CondicionesDePermanencia, ExigeCompromiso, ahora));
    return Result.Success();
}
```
