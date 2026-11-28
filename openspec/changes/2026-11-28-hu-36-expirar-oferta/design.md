# Design: HU-36 Expirar la oferta no respondida

Modelo: `docs/ddd/area-3/09` (INV-OFE-04, INV-OFE-08) y `15` (procesos programados).

## Decisiones

### 1. `OfertaDeBeca.Expirar(ahora)`
- Solo si sigue Emitida (`Oferta.YaRespondida` con su estado si no) y `ahora > FechaLimiteDeRespuesta` (`Oferta.NoVencida` si no): INV-OFE-04. Estado **Expirada**, distinto de Rechazada (INV-OFE-08, CA-36.5). `Version` sube. Evento `OfertaExpirada`.
- `EstaVencida(ahora)`: Emitida y con la fecha límite pasada.

### 2. Servicio de aplicación `ExpiracionDeOfertas` (actor Sistema)
- Mismo patrón que el vencimiento de convenios (HU-30): obtiene los ids de ofertas Emitidas vencidas y procesa cada una en **su propia transacción**: oferta → programa con `FOR UPDATE` → `Expirar` → `ProgramaDeBeca.Liberar(ofertaId, operacionId = ofertaId)` → publicar (bitácora y outbox) → confirmar.
- Si `Expirar` falla (ya respondida) se omite (FA-1). Si la transacción choca con una respuesta simultánea (`ConflictoDeConcurrenciaException` por el token de la oferta), se revierte y se omite: la respuesta confirmada primero gana. Un error con una oferta no detiene a las demás.
- Devuelve cuántas expiró.

### 3. Trabajo programado
- `TrabajoExpirarOfertas` en Hangfire cada 5 minutos (doc 15). La ventana entre el límite y la expiración es como mucho de 5 minutos; durante ella la oferta ya no admite respuesta (`Oferta.Vencida`, HU-35).

### 4. Idempotencia (CA-36.4)
- La consulta solo devuelve ofertas Emitidas; una oferta expirada no vuelve a entrar. `Liberar` no repite el efecto ni el evento.

## Riesgos
- Si el proceso se detiene, al reanudarse retoma las que siguen Emitidas (FA-3).
