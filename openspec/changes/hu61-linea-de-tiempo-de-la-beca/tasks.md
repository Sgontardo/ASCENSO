# Tasks: HU-61 Consultar la línea de tiempo de la beca

Referencias: `design.md` y `docs/ddd/area-5/10`, `11`, `13`, `15`. Pruebas antes que el código (TDD).

## 1. Aplicación

- [ ] 1.1 Definir el puerto `IFuenteDeLineaDeTiempo` y el proyector de eventos a hitos con `NivelDeDetalle`; verificar con `dotnet build`
- [ ] 1.2 Escribir las pruebas e implementar `ConsultarLineaDeTiempo`: orden cronológico (CA-61.1), completa (CA-61.2), detalle por rol (CA-61.3), filtros por tipo y periodo, varias becas, beca recién otorgada con próximo paso, vista parcial
- [ ] 1.3 Escribir las pruebas del control de acceso (CA-61.4: Becario ajeno, Coordinador de otro programa) y de que ningún rol recibe datos de cuenta

## 2. Infraestructura

- [ ] 2.1 Implementar el adaptador de la bitácora propia (índice por `beca_id` e instante en una migración) y el adaptador de Reportería (Área 6B); verificar con pruebas de integración (Testcontainers) y un servidor HTTP simulado
- [ ] 2.2 Verificar que la consulta no escribe en `bitacora` ni en `outbox_mensajes`

## 3. API y autorización

- [ ] 3.1 Implementar los endpoints de la decisión 4 con las políticas `Becario`, `Coordinador`, `Financiero` y `Direccion`; verificar 401, 403 y escenarios CA-61.1 a CA-61.4 de punta a punta

## 4. Verificación de la HU

- [ ] 4.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [ ] 4.2 Ejecutar `openspec validate hu61-linea-de-tiempo-de-la-beca --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [ ] Verificar la correlación por `becaId` con hitos de carta y compromiso (externos vía Reportería en primera etapa; locales tras la segunda etapa), deduplicación de hitos y vista parcial si la consulta externa no está disponible.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu61-linea-de-tiempo-de-la-beca`.
- `openspec archive hu61-linea-de-tiempo-de-la-beca`.
