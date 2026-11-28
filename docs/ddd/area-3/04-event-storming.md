# 04 · Event Storming del área

*Eventos en pasado, ordenados en el tiempo. De los grupos salen los agregados.*

```
tiempo ─────────────────────────────────────────────────────────────────────────────────────────────►

[Donante]                    [UniversidadAliada]                 [ProgramaDeBeca]
DonanteRegistrado            UniversidadAliadaRegistrada         ProgramaDeBecaRegistrado
DonanteActualizado           CarreraDelConvenioAgregada          ProgramaDeBecaModificado
DonanteDesactivado           CarreraDelConvenioRetirada          CoordinadorDeProgramaAsignado
                             CostoDeMatriculaRegistrado          ConfiguracionDeProgramaGuardada
                             CostoDeMatriculaCorregido           ConfiguracionDeProgramaEnviada
                             ConvenioRenovado                    ProgramaDeBecaDevuelto
                             ConvenioVencido   ◄─ proceso        ProgramaDeBecaAprobado
                                                                 AporteRegistrado
                                                                 AporteAjustado
                                                                 PresupuestoReservado      ◄─ oferta / renovación
                                                                 ReservaDePresupuestoRechazada
                                                                 DesembolsoImputado        ◄─ Área 4
                                                                 DesembolsoRevertido       ◄─ Área 4
                                                                 PresupuestoLiberado       ◄─ rechazo / expiración / revocación

[OfertaDeBeca]                         [Becario]               [CompromisoDelBecario]
OfertaEmitida  ◄─ RankingEmitido BecarioHabilitado       CompromisoRequerido
OfertaAceptada                                           CompromisoCargado
OfertaRechazada                                          CompromisoNoEntregadoATiempo ◄─ proceso
OfertaExpirada ◄─ proceso                                CompromisoAprobado
                                                               CompromisoRechazado

(en Área 1: PostulacionOtorgada, PostulacionRechazada · en Área 5: BecaOtorgada, BecaActivada)
```

## Comandos → agregado → eventos → políticas

| Comando (actor) | Agregado | Evento(s) | Política que dispara ("cuando… entonces…") |
|---|---|---|---|
| `RegistrarPrograma` (Dirección) | `ProgramaDeBeca` | `ProgramaDeBecaRegistrado` | Notificar al Coordinador responsable que complete la configuración (HU-27). |
| `ModificarPrograma` (Dirección) | `ProgramaDeBeca` | `ProgramaDeBecaModificado` | — |
| `CambiarCoordinador` (Dirección) | `ProgramaDeBeca` | `CoordinadorDeProgramaAsignado` | Notificar al nuevo; el anterior pierde alcance (el JWT del Área 7 se actualiza). |
| `GuardarConfiguracion` (Coordinador) | `ProgramaDeBeca` | `ConfiguracionDeProgramaGuardada` | — |
| `EnviarConfiguracionAAprobacion` (Coordinador) | `ProgramaDeBeca` | `ConfiguracionDeProgramaEnviada` | Notificar a la Dirección. |
| `AprobarPrograma` (Dirección) | `ProgramaDeBeca` | `ProgramaDeBecaAprobado` | Notificar al Coordinador que puede publicar ciclos (HU-03). |
| `DevolverPrograma` (Dirección) | `ProgramaDeBeca` | `ProgramaDeBecaDevuelto` | Notificar al Coordinador las observaciones. |
| `RegistrarDonante`, `ActualizarContactoDelDonante`, `DesactivarDonante` (Finanzas / Dirección) | `Donante` | `DonanteRegistrado`, `DonanteActualizado`, `DonanteDesactivado` | — |
| `RegistrarAporte`, `RegistrarAjusteDeAporte` (Finanzas / Dirección) | `ProgramaDeBeca` | `AporteRegistrado`, `AporteAjustado` | Actualizar el modelo de lectura del presupuesto (HU-32). |
| `RegistrarUniversidadAliada`, `RenovarConvenio`, `AgregarCarrera`, `RetirarCarrera` (Dirección) | `UniversidadAliada` | `UniversidadAliadaRegistrada`, `ConvenioRenovado`, `CarreraDelConvenioAgregada`, `CarreraDelConvenioRetirada` | — |
| `VencerConveniosCumplidos` (Sistema, Hangfire diario) | `UniversidadAliada` | `ConvenioVencido` | Notificar a la Dirección y a los Coordinadores de los programas que la usan. |
| `RegistrarCostosDeMatricula`, `CorregirCostoDeMatricula` (Dirección) | `UniversidadAliada` | `CostoDeMatriculaRegistrado`, `CostoDeMatriculaCorregido` | — |
| `ReservarPresupuesto` (Sistema, desde HU-34 o renovación del Área 5) | `ProgramaDeBeca` | `PresupuestoReservado` o `ReservaDePresupuestoRechazada` | — |
| `EmitirOferta` (Coordinador) | `ProgramaDeBeca` + `OfertaDeBeca` (nueva) | `PresupuestoReservado`, `OfertaEmitida` | Área 1 pasa la postulación a Otorgada; Área 2 la saca de la lista de espera; notificar al Postulante con la carta (RF-29). |
| `AceptarOferta` (Postulante) | `OfertaDeBeca` + `Becario` + `CompromisoDelBecario` (si exige) | `OfertaAceptada`, `BecarioHabilitado`, `CompromisoRequerido` | Área 5 crea la Beca Otorgada (y la activa si no exige compromiso); la reserva pasa de la oferta a la beca; notificar a Postulante, Coordinador y Finanzas. |
| `RechazarOferta` (Postulante) | `OfertaDeBeca` | `OfertaRechazada` | Liberar la reserva (HU-33 FA-4); Área 2 propone al siguiente; notificar al Coordinador. |
| `ExpirarOfertasVencidas` (Sistema, Hangfire) | `OfertaDeBeca` | `OfertaExpirada` | Liberar la reserva; Área 2 propone al siguiente; notificar a Postulante y Coordinador. |
| `CargarCompromiso` (Becario) | `CompromisoDelBecario` | `CompromisoCargado` | Notificar al Coordinador (por revisar). |
| `AlertarCompromisosVencidos` (Sistema, Hangfire) | `CompromisoDelBecario` | `CompromisoNoEntregadoATiempo` | Notificar al Coordinador; la beca sigue Otorgada y bloqueada. |
| `AprobarCompromiso` (Coordinador) | `CompromisoDelBecario` | `CompromisoAprobado` | Área 5 activa la beca; notificar al Becario y a Finanzas (pueden programarse desembolsos). |
| `RechazarCompromiso` (Coordinador) | `CompromisoDelBecario` | `CompromisoRechazado` | Notificar al Becario el motivo. |
| (consumido) `BecaRevocada` / `BecaConcluida` | `ProgramaDeBeca` | `PresupuestoLiberado` | — |
| (consumido) `DesembolsoPagado` / `DesembolsoDevuelto` del Área 4 | `ProgramaDeBeca` | `DesembolsoImputado` / `DesembolsoRevertido` | Actualizar el modelo de lectura. |
| (consumido) `DesembolsoCancelado` del Área 4 | `ProgramaDeBeca` | `PresupuestoLiberado` | Solo el Área 3 publica `PresupuestoLiberado`: el presupuesto es suyo. |

## Dudas que aparecieron y cómo se resolvieron (puntos calientes)

| Duda | Resolución |
|---|---|
| ¿El presupuesto total se guarda o se calcula? | Se **calcula** desde aportes y ajustes; no tiene setter ni columna editable (RD-09, CA-26.4). |
| ¿Dónde vive la regla "el disponible nunca es negativo"? | En un solo lugar: `ProgramaDeBeca`. Por eso los aportes, los ajustes y las reservas son hijos del programa y no agregados propios (CA-29.5, CA-33.6). |
| ¿Los aportes son del donante o del programa? | Del **programa**, porque cambian su presupuesto. El donante solo se referencia por Id; la consulta "aportes por donante" es un modelo de lectura (CA-29.3). |
| ¿Quién cambia la postulación a Otorgada? | El contexto de Postulación (Área 1), al recibir `OfertaEmitida`. La oferta es la única que lo provoca (HU-34). |
| ¿Quién crea la Beca? | La decisión es del Área 3 (al aceptar la oferta, RD-11), pero el agregado es del Área 5. El Área 3 publica `OfertaAceptada` y el Área 5 crea la Beca Otorgada (D-A3-03). |
| ¿La reserva de la oferta y la creación de la oferta pueden ir en transacciones distintas? | No: HU-34 FA-4 y CA-34.7 exigen todo o nada. Es la única transacción del área que toca dos agregados (el programa existente y la oferta nueva), con el programa bloqueado (D-A3-02). |
| ¿Qué pasa con la reserva cuando se acepta la oferta? | No se libera: cambia de origen (de la oferta a la beca) y sigue comprometida hasta que el Área 4 confirme el desembolso (CA-35, "monto sigue comprometido"). |
| ¿El compromiso es una firma electrónica? | No. Es un archivo de referencia en Firebase y una aprobación explícita del Coordinador; "habilita desembolsos" es el booleano que pidió el profesor (22-oct). |
| ¿Una oferta vencida es Rechazada? | No: es **Expirada** (CA-36.5). Rechazada es solo por decisión del postulante. |
| ¿Se puede cambiar la configuración de un programa Vigente? | No mientras tenga un ciclo Abierto o becas vigentes (HU-27 FA-6). El cambio exige una nueva configuración aprobada que aplique desde el siguiente ciclo (D-A3-09). |
| ¿Qué costo de matrícula usa una oferta? | El del periodo de la oferta, copiado en la oferta al emitirla. Así un costo nuevo nunca cambia montos ya calculados (CA-31.2). |
