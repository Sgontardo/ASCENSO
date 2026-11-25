# Tasks: HU-62 Notificaciones automáticas de hitos

Referencias:
- `design.md` (decisiones 1 a 7).
- `docs/ddd/area-6/06-agregado-notificacion.md`, `13-value-objects.md`, `14-servicios-fabricas-y-repositorios.md` y `15-eventos-de-dominio.md` §3.
- Reglas RD-20, RD-26 y RD-27 en `18-trazabilidad-reglas.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Esqueleto del microservicio `Ascenso.Comunicaciones`

- [ ] 1.1 Crear la solución con los proyectos Dominio, Aplicación, Infraestructura y Api, y sus proyectos de pruebas, siguiendo la forma de `src/Evaluacion`.
- [ ] 1.2 Agregar las pruebas de arquitectura: Dominio no referencia Infraestructura ni otros servicios.
- [ ] 1.3 Configurar el esquema PostgreSQL `comunicaciones`, la bitácora local de solo inserción y el outbox.

## 2. Dominio: value objects

- [ ] 2.1 Escribir las pruebas y verificar que fallan (rojo):
  - `Destinatario`: correo con formato inválido → sin correo; correo válido → guardado;
  - `AccionEsperada`: `Ninguna` explícita; con fecha límite y descripción "Ninguna" → error (RD-27);
  - `ContenidoDeNotificacion`: sin "qué ocurrió" o sin enlace → error (I-N1).
- [ ] 2.2 Implementar `Destinatario`, `AccionEsperada`, `ContenidoDeNotificacion`, `ReferenciaDeEvento` y `Canal`. Verificar que las pruebas de 2.1 pasan.

## 3. Dominio: agregado `Notificacion`

- [ ] 3.1 Escribir las pruebas de `Crear` y verificar que fallan:
  - nace Pendiente con una entrega de Correo Pendiente;
  - programa con SMS → también entrega de SMS (FA-3);
  - destinatario sin correo válido → sin entrega de Correo (FA-4, I-N4).
- [ ] 3.2 Escribir las pruebas de `RegistrarEnvio`, `RegistrarFalla` y `MarcarLeida` y verificar que fallan:
  - envío exitoso → Enviada;
  - falla con reintentos disponibles → sigue Pendiente y suma un intento;
  - CA-62.3 / FA-1: tercera falla → Fallida con el error registrado y `NotificacionFallida`;
  - máximo configurado en 5 → tras 3 fallas sigue Pendiente;
  - envío exitoso → `NotificacionEnviada`;
  - abrirla → Leída, también desde Fallida; dos veces → idempotente;
  - otro usuario no puede marcarla leída.
- [ ] 3.3 Implementar el agregado, la entidad `Entrega` y los eventos `NotificacionCreada`, `NotificacionEnviada` y `NotificacionFallida`. Verificar que pasan 3.1 y 3.2.

## 4. Aplicación: consumo de eventos y catálogo

- [ ] 4.1 Escribir las pruebas de `TraductorDeEventosANotificaciones` y verificar que fallan:
  - `DocumentoRechazado` → una solicitud para el postulante con acción "reemplazarlo" y su fecha límite (CA-62.1);
  - `BecaRevocada` → tres solicitudes: Becario, Administrador financiero y Dirección;
  - `DesembolsoPagado` → acción "Ninguna";
  - evento fuera del catálogo → ninguna solicitud;
  - ninguna solicitud lleva datos socioeconómicos.
- [ ] 4.2 Escribir las pruebas de `NotificarHito` y verificar que fallan:
  - CA-62.5: el mismo evento dos veces → una sola notificación por destinatario y tipo;
  - eventos distintos para el mismo destinatario → dos notificaciones;
  - FA-4: destinatario sin correo → aviso al Coordinador del programa.
- [ ] 4.3 Implementar el catálogo, el traductor, `ResolutorDeDestinatarios` (puertos hacia las Áreas 3 y 7), las plantillas sembradas y `NotificarHito`. Verificar que pasan 4.1 y 4.2.

## 5. Infraestructura: envío, tiempo real y persistencia

- [ ] 5.1 Repositorio EF Core con el índice único de idempotencia y la migración `Hu62NotificacionesDeHitos`; prueba de integración que confirma el rechazo del duplicado.
- [ ] 5.2 Trabajo de Hangfire `EnviarNotificacion` con reintentos y lotes en cola separada; adaptadores `ICanalDeCorreo` e `ICanalSms`.
- [ ] 5.3 Prueba de integración (CA-62.3, FA-1 y RD-20): el correo falla 3 veces → la notificación queda Fallida, el hecho de origen no cambia y la bitácora local tiene el registro técnico `NotificacionFallida`.
- [ ] 5.4 Adaptador SignalR de `IEmisorEnTiempoReal`, autenticado con el JWT (CA-62.4).
- [ ] 5.5 Prueba de carga (CA-62.2): 5.000 notificaciones de un cierre de ciclo sin degradar el tiempo de respuesta de la API.

## 6. API

- [ ] 6.1 `GET /notificaciones` (no leídas primero, paginado) y `POST /notificaciones/{id}/leida`, con el destinatario tomado del JWT.
- [ ] 6.2 Pruebas: una notificación ajena responde como no encontrada; sin token → 401.

## 7. Cierre

- [ ] 7.1 Verificar que cada escenario de `specs/notificaciones/spec.md` tiene al menos una prueba.
- [ ] 7.2 Ejecutar `openspec validate hu62-notificar-hitos-del-proceso --strict`.
- [ ] 7.3 Acordar con las Áreas 1 a 5 y 7 los contratos de los eventos del catálogo.
- [ ] 7.4 Archivar el change con `openspec archive hu62-notificar-hitos-del-proceso` cuando esté implementado.
