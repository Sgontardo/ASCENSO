# Proposal: HU-35 Responder la oferta de beca

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-16 · **Prioridad:** Debe tener
- **Actor principal:** Postulante · **Secundarios:** Sistema (libera la reserva), Coordinador (notificado)
- **Reglas:** RN-01, RN-17, RD-11, RN-26, RN-03
- **Depende de:** HU-34 (oferta Emitida con su reserva), HU-33 (liberar)
- **Habilita:** HU-37/HU-38 (compromiso), Área 5 (crea la beca), Área 4 (desembolsos), HU-36 (expirar solo lo no respondido)
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

La oferta emitida necesita una respuesta formal antes de su fecha límite: aceptar convierte al postulante en becario; rechazar libera el presupuesto y el cupo para el siguiente de la lista de espera.

## What Changes

- **Aceptar** (pasos 3–8, CA-35.1, CA-35.2): solo el postulante dueño, con la oferta Emitida y antes de su fecha límite (hora del servidor). Se revalida la regla B de no doble beneficio. La oferta pasa a **Aceptada** y se registra `OfertaAceptada` con el id de la beca que el **Área 5** crea en Otorgada (y activa en la misma operación si el programa no exige compromiso, D-A3-03). El Área 3 habilita al **Becario** (uno por postulante, `BecarioHabilitado`) y, si el programa exige compromiso, crea el **compromiso Pendiente** con su fecha límite de entrega (`CompromisoRequerido`, FA-1); mientras no se apruebe, no habilita desembolsos (RN-17).
- **Rechazar** (FA-2, CA-35.3): la oferta pasa a **Rechazada** con el motivo opcional, se libera la reserva (comprometido baja y el cupo sube) y se registra `OfertaRechazada` (el Área 2 propone al siguiente de la lista de espera; el Área 6 avisa al Coordinador).
- **Sin efecto** (FA-3, FA-4, FA-5): fuera de plazo (`Oferta.Vencida`), doble beneficio (`Oferta.DobleBeneficio`, la oferta sigue Emitida) o respuesta repetida (`Oferta.YaRespondida`, se informa el estado).
- **La postulación sigue Otorgada** en ambos casos (CA-35.5): el Área 3 no publica ningún cambio de la postulación.
- **Consulta "mi oferta"** (pasos 1–2): monto, duración, condiciones, compromiso, fecha límite y carta.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: respuesta del postulante a la oferta de beca.

## Impact

- Dominio: `OfertaDeBeca.Aceptar` y `Rechazar`; agregados `Becario` y `CompromisoDelBecario` (`Requerir`); eventos `OfertaAceptada`, `OfertaRechazada`, `BecarioHabilitado`, `CompromisoRequerido`.
- Aplicación: `AceptarOfertaCommand`, `RechazarOfertaCommand`, `MiOfertaQuery`; puertos `IBecarioRepository`, `ICompromisoRepository`; tipo de usuario `Postulante`.
- Infraestructura: tablas `becarios` y `compromisos_del_becario`, columnas de respuesta en `ofertas_de_beca`, migración `Hu35RespuestaDeOferta`.
- API: `GET /api/programas/ofertas/{id}`, `POST /api/programas/ofertas/{id}/aceptacion`, `POST /api/programas/ofertas/{id}/rechazo`.
