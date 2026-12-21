# Tasks: HU-61 Consultar la línea de tiempo de la beca

Referencias: `design.md` y `docs/ddd/area-5/10`, `11`, `13`, `15`, `19`. Pruebas antes que el código (TDD).

## 0. Preparación

- [x] 0.1 Confirmar rama, revisar contratos y actualizar diseño y decisiones DDD.
- [x] 0.2 Verificar OpenSpec inicial y comprobar que el modelo EF coincide con la última migración.
- [x] 0.3 Línea base en `2f996c5` con 573 pruebas superadas (121 de aplicación, 9 de arquitectura, 250 de dominio y 193 de integración), sin fallos ni omisiones.

## 1. Aplicación

- [x] 1.1 Escribir pruebas de proyección y definir el puerto `IFuenteDeLineaDeTiempo` y el proyector de eventos a hitos con `NivelDeDetalle`; verificar con `dotnet build`
- [x] 1.2 Escribir las pruebas e implementar `ConsultarLineaDeTiempo`: orden cronológico (CA-61.1), completa (CA-61.2), detalle por rol (CA-61.3), filtros por tipo y periodo, varias becas, beca recién otorgada con próximo paso, vista parcial
- [x] 1.3 Escribir las pruebas del control de acceso (CA-61.4: Becario ajeno, Coordinador de otro programa) y de que ningún rol recibe datos de cuenta
- [x] 1.4 Probar la deduplicación por identidad original, empates, periodo desconocido y próximo paso antes de filtros con D8 parcial.
- [x] 1.5 Probar ocultación de actor, rol administrativo y justificación al titular, incidencias técnicas, tipos desconocidos y datos bancarios en texto y JSON anidado.

## 2. Infraestructura

- [x] 2.1 Implementar el adaptador de la bitácora propia (índice `ix_bitacora_agregado_id_ocurrido_en_evento_id` sobre agregado, instante de ocurrencia y evento) y el adaptador de Reportería (Área 6B); verificar con pruebas de integración (Testcontainers) y un servidor HTTP simulado
- [x] 2.2 Verificar que la consulta no escribe en `bitacora` ni en `outbox_mensajes`
- [x] 2.3 Probar correlación con seguimiento, oferta y compromiso, incluida la primera etapa sin tablas opcionales. Verificar la reversión del índice.
- [x] 2.4 Simular D8 sin configurar, completo, redirigido, incompleto, inválido, de otra beca y con timeout. Verificar 200 parcial y aviso cuando corresponda.
- [x] 2.5 Verificar contexto de Área 7, actividad, alcance Todos con programas vacíos para los tres roles, alcance limitado, alternos, conflictos e indisponibilidad. Configurar AllowAutoRedirect = false en ambos clientes y probarlo.

## 3. API y autorización

- [x] 3.1 Implementar los endpoints de la decisión 4 con las políticas `Becario`, `Coordinador`, `AdministradorFinanciero` y `Direccion`; verificar 401, 403 y escenarios CA-61.1 a CA-61.4 de punta a punta
- [x] 3.2 Probar selección por PersonaId, listado vacío, 400 con varias becas, 404 sin becas y 403 indistinguible para ID ajeno o inexistente. Verificar OTP y tokens con varios roles.
- [x] 3.3 Probar las dos descargas, IDs opacos, versión histórica, acceso cruzado y matriz documental. Denegar justificantes médicos a Dirección y Finanzas. Verificar ResponseCache y no-store en todo el controlador.

## 4. Verificación de la HU

- [x] 4.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [x] 4.2 Ejecutar `openspec validate hu61-linea-de-tiempo-de-la-beca --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [x] Verificar la correlación por `becaId` con hitos de carta y compromiso (externos vía Reportería en primera etapa; locales tras la segunda etapa), deduplicación de hitos y vista parcial si la consulta externa no está disponible.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu61-linea-de-tiempo-de-la-beca`.
- `openspec archive hu61-linea-de-tiempo-de-la-beca`.
