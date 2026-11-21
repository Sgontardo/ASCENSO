# 05 · Diseño táctico: resumen de agregados

**Reglas de diseño aplicadas (Clase 08, slide 34):** 1) agregados chicos · 2) otros agregados, por Id · 3) una transacción, un agregado · 4) lo demás, con eventos.

| Agregado (raíz) | Identidad | Contiene | Invariantes que protege | Por qué este límite |
|---|---|---|---|---|
| `ProgramaDeBeca` | `ProgramaId` | `Aporte` (entidad), `AjusteDeAporte` (entidad), `ConfiguracionDelPrograma` (entidad), `ReservaDePresupuesto` (entidad); VO `Cobertura`, `Cupo`, `DuracionEnPeriodos`, `NombrePrograma` | Presupuesto total derivado (RD-09); aportes y ajustes inmutables (RD-10); al menos un aporte > 0; **disponible ≥ 0** y **cupo disponible ≥ 0** (RN-04, CA-33.6); un programa Vigente solo admite aportes y aumento de cupo; máquina de estados En configuración → Pendiente de aprobación → Vigente; solo se envía con configuración completa; devolver exige observaciones; solo se reserva en un programa Vigente. | **El presupuesto, sus entradas (aportes, ajustes) y sus salidas (reservas, desembolsos imputados) deben ser consistentes a la vez.** Si las reservas estuvieran en otro agregado, dos ofertas simultáneas podrían ver el mismo disponible (CA-33.4). Es el custodio que pide la nota de diseño de la HU-33. |
| `Donante` | `DonanteId` | VO `IdentificacionFiscal`, `ContactoDelDonante` | Identificación fiscal válida; Activo/Inactivo; la identificación no cambia después del registro. (La unicidad entre donantes la garantiza el índice único + consulta previa.) | Lo modifica Finanzas, rara vez, y sin relación transaccional con el presupuesto. |
| `UniversidadAliada` | `UniversidadId` | `Convenio` (entidad), `CarreraDelConvenio` (entidad), `CostoDeMatriculaDeReferencia` (entidad); VO `ContactoDesignado`, `DatosBancariosDeLaUniversidad`, `IntegracionAcademica` | Fin del convenio posterior al inicio; al menos una carrera; costo > 0; un costo por carrera y periodo; costo usado en un cálculo no se corrige (RD-10); solo un convenio Vigente a la vez. | Convenios, carreras y costos cambian juntos y solo por la Dirección. |
| `OfertaDeBeca` | `OfertaId` | `CartaDeOtorgamiento` (VO); copia de `CondicionDePermanencia`; `CostoDeReferenciaAplicado` (VO) | Estados Emitida → Aceptada / Rechazada / Expirada; responder solo antes de la fecha límite (hora del servidor); expirar solo después; una segunda respuesta no tiene efecto; nace con carta. | **Una por postulación**: el postulante y el proceso de expiración compiten solo sobre su oferta, no sobre el programa (CA-36.3). |
| `CompromisoDelBecario` | `CompromisoId` (1 por beca) | `VersionDelCompromiso` (entidad) | Estados Pendiente → En revisión → Aprobado / Rechazado → En revisión; no se carga si está En revisión; no se aprueba lo no cargado (CA-38.5); rechazar exige motivo; Aprobado es definitivo; las versiones rechazadas se conservan. | El becario y el Coordinador lo modifican en momentos distintos; no comparte invariantes con la oferta ni con el programa. |
| `Becario` | `BecarioId` | `UsuarioId`, `PostulanteId`, identificación | Una persona es un solo becario (habilitar dos veces no duplica). | Identidad estable del beneficiario a la que apuntan la beca (Área 5), los desembolsos (Área 4) y el compromiso. |

## Referencias entre agregados (solo por Id)

```mermaid
classDiagram
    ProgramaDeBeca "1" o-- "*" Aporte
    ProgramaDeBeca "1" o-- "*" AjusteDeAporte
    ProgramaDeBeca "1" o-- "0..1" ConfiguracionDelPrograma
    ProgramaDeBeca "1" o-- "*" ReservaDePresupuesto
    UniversidadAliada "1" o-- "*" Convenio
    UniversidadAliada "1" o-- "*" CarreraDelConvenio
    UniversidadAliada "1" o-- "*" CostoDeMatriculaDeReferencia
    CompromisoDelBecario "1" o-- "*" VersionDelCompromiso
    Aporte ..> Donante : DonanteId
    ConfiguracionDelPrograma ..> UniversidadAliada : UniversidadId, CarreraId
    OfertaDeBeca ..> ProgramaDeBeca : ProgramaId
    OfertaDeBeca ..> UniversidadAliada : UniversidadId, CarreraId
    ReservaDePresupuesto ..> OfertaDeBeca : OrigenId
    CompromisoDelBecario ..> Becario : BecarioId
    CompromisoDelBecario ..> OfertaDeBeca : OfertaId
```

`PostulacionId`, `CicloId`, `PostulanteId` (Área 1), `BecaId` (Área 5), `PeriodoAcademicoId` y `UsuarioId` (Área 7) son Ids de otros contextos.

## Alternativas descartadas

| Alternativa | Por qué no |
|---|---|
| `Aporte` como agregado propio (o hijo de `Donante`) | El ajuste negativo debe validar "disponible ≥ 0" contra las reservas del programa en la misma transacción (CA-29.5). Separado, dos ajustes simultáneos podrían dejar el disponible en negativo. |
| `PresupuestoDelPrograma` como agregado separado del `ProgramaDeBeca` | El cupo, el estado Vigente y el presupuesto se validan juntos en cada reserva. Separarlos obliga a una transacción con dos agregados en cada oferta y en cada renovación. |
| `Becario` con herencia de `Persona` o `Usuario` | Directriz del 22-oct: el rol es un atributo del usuario, no una jerarquía. `Becario` solo enlaza `UsuarioId` y `PostulanteId`. |
| `Beca` dentro de esta área | Sus transiciones después de Activa (suspensión, renovación, revocación) son del Área 5, que ya la modeló como su agregado core. Dos dueños romperían RN-26. |
| `CompromisoDelBecario` dentro de `OfertaDeBeca` | La oferta queda cerrada (Aceptada) cuando empieza el compromiso; mezclarlos haría que cada carga del becario bloquee la oferta, y el compromiso pertenece a la beca, no a la oferta. |
| Ciclo de configuración (`ConfiguracionDelPrograma`) como agregado propio | El envío a aprobación y la aprobación cambian el estado del programa; deben ser consistentes con la configuración en la misma transacción (HU-27 paso 9, HU-28 paso 4). |
| Un solo agregado `UniversidadAliada` con los programas que la usan | La universidad no conoce a los programas; la relación vive en la configuración del programa. |
