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
| `Emitir` (fábrica) | `DatosDeOferta` (postulación, programa, universidad, carrera, periodo, origen), `MontoDeOferta` (de `CalculadoraDeMontoDeOferta`), `CondicionesDePermanencia`, `exigeCompromiso`, `diasParaResponder`, `CartaDeOtorgamiento`, `ReservaId`, `ahora` | `OfertaDeBecaEmitida` | HU-34 pasos 5–8 |
| `Aceptar` | `postulanteId` (debe ser el dueño), `VerificacionDeDobleBeneficio` (regla B), `ahora` | `OfertaDeBecaAceptada` | HU-35 pasos 3–6 |
| `Rechazar` | `postulanteId`, `motivo?`, `ahora` | `OfertaDeBecaRechazada` | HU-35 FA-2 |
| `Expirar` | `ahora` | `OfertaDeBecaExpirada` | HU-36 |
| `EstaVencida(ahora)` | — | — | HU-36 paso 1 |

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

## Lo que pasa fuera del agregado (y por qué)

| Paso | Quién | Por qué no lo hace la oferta |
|---|---|---|
| Revalidar no doble beneficio (reglas A y B) antes de emitir | `ServicioDeNoDobleBeneficio` con `IBecasVigentesReader` | Necesita becas de otros programas (modelo de lectura del historial). |
| Calcular el monto del primer periodo | `CalculadoraDeMontoDeOferta` (`Cobertura.CalcularMonto(costo)`) | Combina el programa y el costo de la universidad. |
| Reservar presupuesto y cupo | `ProgramaDeBeca.Reservar` | Es el custodio del presupuesto (HU-33). |
| Generar la carta PDF y guardarla en Firebase | `IGeneradorDeCartaDeOtorgamiento`, `IAlmacenDeDocumentos` | Infraestructura; se hace **antes** de abrir la transacción, y si la transacción falla el archivo huérfano se borra (D-A3-02). |
| Pasar la postulación a Otorgada | Área 1, al recibir `OfertaDeBecaEmitida` | La postulación es del Área 1. |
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
    Raise(new OfertaDeBecaAceptada(Id, ProgramaId, PostulacionId, PostulanteId, PeriodoAcademicoId,
        MontoPorPeriodo, Duracion, CondicionesDePermanencia, ExigeCompromiso, ahora));
    return Result.Success();
}
```
