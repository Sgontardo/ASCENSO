# Tasks: HU-35 Responder la oferta de beca

Referencias: `design.md` (decisiones 1 a 7) y `docs/ddd/area-3/09`, `10`, `11`. Pruebas antes que el código (TDD). Todo sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo documentado
- [x] 1.1 Actualizar `docs/ddd/area-3/09`, `10`, `11`, `14` y `17` con `Aceptar`, `Rechazar`, `Becario.Habilitar`, `CompromisoDelBecario.Requerir` y los eventos.

## 2. Dominio
- [x] 2.1 Escribir las pruebas y verificar que fallan: aceptar (estado, evento, beca y becario), rechazar (motivo, evento), dueño, ya respondida, vencida (CA-35.4 con la hora límite), doble beneficio (sigue Emitida), versión; `Becario.Habilitar`; `CompromisoDelBecario.Requerir` (Pendiente, fecha límite, no habilita desembolsos).
- [x] 2.2 Implementar hasta verde.

## 3. Aplicación
- [x] 3.1 Escribir las pruebas de los handlers con dobles y verificar que fallan: aceptar sin y con compromiso, becario reutilizado, doble beneficio con becas vigentes (sin contar la propia oferta), rechazar con liberación, inexistente, consulta propia y ajena, autorización, bitácora.
- [x] 3.2 Implementar comandos, consulta, puertos y bitácora hasta verde.

## 4. Infraestructura
- [x] 4.1 Escribir las pruebas de integración y verificar que fallan: becario único por postulante, compromiso persistido, respuesta persistida.
- [x] 4.2 Mapear `Becario`, `CompromisoDelBecario` y las columnas nuevas de la oferta; migración `Hu35RespuestaDeOferta`.

## 5. API
- [x] 5.1 Escribir las pruebas de API y verificar que fallan: aceptar (CA-35.1, CA-35.2), rechazar (CA-35.3 con la reserva), repetida (409), ajena (403), consulta.
- [x] 5.2 Implementar las rutas y la política del postulante hasta verde.

## 6. Verificación
- [x] 6.1 Recorrer los escenarios del spec: cada uno con su prueba; todas las suites en verde y sin advertencias.
- [x] 6.2 Cobertura de Dominio y Aplicación de la HU ≥ 90 % de líneas y ramas.
- [x] 6.3 Revisión manual de la estructura del change.
