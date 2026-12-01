# Proposal: HU-34 Emitir la oferta y la carta de otorgamiento

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-15 · **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa · **Secundarios:** Sistema (HU-33, HU-02), Postulante (notificado)
- **Reglas:** RN-01, RN-04, RN-26, RD-11, RN-13, RN-03
- **Depende de:** HU-31 (costo del periodo), HU-33 (reserva), HU-27/28 (configuración aprobada); eventos `RankingEmitido` y `PostulanteDeListaDeEsperaPropuesto` del Área 2
- **Habilita:** HU-35 (responder), HU-36 (expirar), Área 1 (postulación Otorgada), Área 6 (notificación con la carta)
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

Es la única HU que produce la transición En evaluación → Otorgada. Sin ella no hay oferta formal, ni carta, ni compromiso de presupuesto para los seleccionados.

## What Changes

- **Bandeja de postulaciones seleccionadas** (paso 1): modelo de lectura `postulaciones_seleccionadas` que se llena con `RankingEmitido` (seleccionadas dentro del corte) y `PostulanteDeListaDeEsperaPropuesto` (propuestas desde la lista de espera). Una postulación fuera de esa bandeja no puede recibir oferta (CA-34.3, CA-34.4).
- **Emitir una oferta** (pasos 2–8, CA-34.1): con el programa bloqueado, se revalida el no doble beneficio (reglas A y B), se calcula el monto del primer periodo con la cobertura y el costo de matrícula vigente, se reserva presupuesto y cupo (HU-33), se genera la carta PDF, se guarda en Firebase y se crea la oferta **Emitida** con todo lo prometido copiado (monto por periodo, duración, condiciones de permanencia, compromiso, fecha límite = hoy + días del programa, al final del día en Caracas). Se registra `OfertaEmitida`; el Área 1 pasa la postulación a Otorgada y el Área 6 notifica al postulante con la carta.
- **No emitir** sin error de sistema, dejando constancia:
  - FA-1 / CA-34.5 doble beneficio → `PostulacionRechazadaPorDobleBeneficio` (el Área 1 la rechaza; el Área 2 propone al siguiente);
  - FA-2 / CA-34.6 reserva rechazada → se informa el disponible; la postulación sigue En evaluación;
  - FA-3 costo de matrícula faltante → `CostoDeMatriculaFaltante` (alerta a la Dirección, HU-31 FA-3).
- **Todo o nada** (FA-4, CA-34.7): si la carta no se genera o no se guarda, no hay oferta ni reserva; un archivo ya guardado se borra si la transacción se revierte.
- **Emisión múltiple** (FA-6): cada postulación en su propia transacción; el resultado dice cuántas se emitieron y cuáles no, con su motivo.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: emisión de ofertas de beca con su carta de otorgamiento.

## Impact

- Dominio: agregado `OfertaDeBeca` (`Emitir`), `ServicioDeNoDobleBeneficio`, `CalculadoraDeMontoDeOferta`, eventos `OfertaEmitida`, `PostulacionRechazadaPorDobleBeneficio`, `CostoDeMatriculaFaltante`.
- Aplicación: `EmitirOfertaCommand`, `PostulacionesSeleccionadasQuery`, puertos `IOfertaRepository`, `IPostulacionesSeleccionadasReader`, `IBecasVigentesReader`, `IGeneradorDeCartaDeOtorgamiento`.
- Infraestructura: tablas `ofertas_de_beca` y `postulaciones_seleccionadas`, manejadores de `RankingEmitido` y `PostulanteDeListaDeEsperaPropuesto`, generador PDF propio, migración `Hu34OfertasDeBeca`; al revertir una transacción se limpia el contexto.
- API: `GET /api/programas/{id}/postulaciones-seleccionadas`, `POST /api/programas/{id}/ofertas`.
