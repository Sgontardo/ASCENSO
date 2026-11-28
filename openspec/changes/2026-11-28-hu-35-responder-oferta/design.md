# Design: HU-35 Responder la oferta de beca

Modelo: `docs/ddd/area-3/09` (oferta), `10` (compromiso), `11` (becario) y D-A3-03 (la beca es del Área 5).

## Decisiones

### 1. `OfertaDeBeca.Aceptar` y `Rechazar`
- Orden de validación (doc 09): dueño (`Oferta.NoEsDelPostulante`) → sigue Emitida (`Oferta.YaRespondida`, con el estado actual; FA-5, sin evento) → `ahora ≤ FechaLimiteDeRespuesta` (`Oferta.Vencida`, FA-3, CA-35.4) → regla B (`Oferta.DobleBeneficio`, FA-4, solo al aceptar; la oferta sigue Emitida).
- `Aceptar(postulanteId, verificación, becaId, becarioId, ahora)`: estado Aceptada, `RespondidaEn`, `BecaId`; evento `OfertaAceptada` con lo que el Área 5 necesita para crear la beca (programa, postulación, postulante, becario, periodo, monto por periodo, duración, condiciones, si exige compromiso).
- `Rechazar(postulanteId, motivo?, ahora)`: estado Rechazada, motivo (hasta 500 caracteres, `Oferta.MotivoDemasiadoLargo`); evento `OfertaRechazada`.
- `Version` sube con cada respuesta y es token de concurrencia: dos respuestas simultáneas → solo una se aplica (la otra, 409).

### 2. La beca la crea el Área 5 (D-A3-03)
- El Área 3 genera el `BecaId` al aceptar y lo publica en `OfertaAceptada`; el Área 5 crea la `Beca` con ese id en Otorgada y, si `ExigeCompromiso = false`, la activa en la misma operación (`BecaOtorgada` y `BecaActivada`, CA-35.1). Así el compromiso y los desembolsos referencian la misma beca sin esperar respuesta.

### 3. `Becario` (doc 11)
- `Becario.Habilitar(postulanteId, usuarioId, identificacion, ofertaOrigen, ahora)` → `BecarioHabilitado`. Uno por postulante (índice único; si ya existe se reutiliza).
- La identificación se toma de la bandeja (`postulaciones_seleccionadas`, la fila queda aunque esté atendida). El `usuarioId` es el `sub` del token del postulante.
- **Supuesto (coordinación con el Área 1):** el `PostulanteId` del Área 1 es el `sub` de Keycloak del postulante; con eso se verifica que la oferta es suya.

### 4. `CompromisoDelBecario.Requerir` (doc 10, FA-1)
- Solo si el programa exige compromiso: estado Pendiente, texto de obligaciones copiado de la configuración, coordinador responsable, fecha límite de entrega = final del día (Caracas) de hoy + `DiasParaEntregarCompromiso`. `HabilitaDesembolsos` es verdadero solo en Aprobado (RN-17, CA-35.2). Evento `CompromisoRequerido`. HU-37 y HU-38 agregan cargar, aprobar y rechazar.

### 5. Rechazar libera la reserva en la misma transacción
- El handler carga el programa con `FOR UPDATE` y llama a `ProgramaDeBeca.Liberar(ofertaId, operacionId = ofertaId)` (idempotente). CA-35.3: comprometido baja y cupo sube.

### 6. Autorización
- Tipo de usuario nuevo `Postulante` (rol del realm). La HU solo exige sesión iniciada: `Requiere2FA = false`. Política de API `RequierePostulante`.
- La consulta "mi oferta" devuelve 404 si la oferta no es del postulante (no revela ofertas ajenas).

### 7. API
| Ruta | Respuestas |
|---|---|
| `GET /api/programas/ofertas/{id}` | 200 · 404 (inexistente o ajena) |
| `POST /api/programas/ofertas/{id}/aceptacion` | 200 (beca, becario, compromiso pendiente) · 403 ajena · 404 · 409 ya respondida o concurrencia · 422 vencida o doble beneficio |
| `POST /api/programas/ofertas/{id}/rechazo` (`motivo?`) | 200 (monto liberado) · 403 · 404 · 409 · 422 vencida |

## Reglas implícitas
- **RI-35.1** Rechazar también exige estar dentro del plazo (doc 09, INV-OFE-03); pasado el plazo la oferta la expira la HU-36.
- **RI-35.2** La regla A no se revalida al aceptar (la HU solo pide la B): la acumulación ya se validó al emitir.
