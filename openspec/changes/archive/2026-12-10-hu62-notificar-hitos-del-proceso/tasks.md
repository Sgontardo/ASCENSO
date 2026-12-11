# Tasks: HU-62 Notificaciones automáticas de hitos

Referencias:
- `design.md` (decisiones 1 a 7).
- `docs/ddd/area-6/06-agregado-notificacion.md`, `13-value-objects.md`, `14-servicios-fabricas-y-repositorios.md` y `15-eventos-de-dominio.md` §3.
- Reglas RD-20, RD-26 y RD-27 en `18-trazabilidad-reglas.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Esqueleto del microservicio `Ascenso.Comunicaciones`

- [x] 1.1 Crear la solución con los proyectos Dominio, Aplicación, Infraestructura y Api, y sus proyectos de pruebas, siguiendo la forma de `src/Evaluacion` (hecho en el esqueleto común de las Áreas 6 y 7).
- [x] 1.2 Agregar las pruebas de arquitectura: Dominio no referencia Infraestructura ni otros servicios.
- [x] 1.3 Configurar la base `ascenso_comunicaciones`, la bitácora local de solo inserción y el outbox.

## 2. Dominio: value objects

- [x] 2.1 Escribir las pruebas y verificar que fallan (rojo):
  - `Destinatario`: correo con formato inválido → sin correo; correo válido → guardado;
  - `AccionEsperada`: `Ninguna` explícita; con fecha límite y descripción "Ninguna" → error (RD-27);
  - `ContenidoDeNotificacion`: sin "qué ocurrió" o sin enlace → error (I-N1).
- [x] 2.2 Implementar `Destinatario`, `AccionEsperada`, `ContenidoDeNotificacion`, `ReferenciaDeEvento` y `Canal`. Verificar que las pruebas de 2.1 pasan.

## 3. Dominio: agregado `Notificacion`

- [x] 3.1 Escribir las pruebas de `Crear` y verificar que fallan:
  - nace Pendiente con una entrega de Correo Pendiente;
  - programa con SMS → también entrega de SMS (FA-3);
  - destinatario sin correo válido → sin entrega de Correo (FA-4, I-N4).
- [x] 3.2 Escribir las pruebas de `RegistrarEnvio`, `RegistrarFalla` y `MarcarLeida` y verificar que fallan:
  - envío exitoso → Enviada;
  - falla con reintentos disponibles → sigue Pendiente y suma un intento;
  - CA-62.3 / FA-1: tercera falla → Fallida con el error registrado y `NotificacionFallida`;
  - máximo configurado en 5 → tras 3 fallas sigue Pendiente;
  - envío exitoso → `NotificacionEnviada`;
  - abrirla → Leída, también desde Fallida; dos veces → idempotente;
  - otro usuario no puede marcarla leída.
- [x] 3.3 Implementar el agregado, la entidad `Entrega` y los eventos `NotificacionCreada`, `NotificacionEnviada` y `NotificacionFallida`. Verificar que pasan 3.1 y 3.2.

## 4. Aplicación: consumo de eventos y catálogo

- [x] 4.1 Escribir las pruebas de `TraductorDeEventosANotificaciones` y verificar que fallan:
  - `DocumentoRechazado` → una solicitud para el postulante con acción "reemplazarlo" y su fecha límite (CA-62.1);
  - `BecaRevocada` → tres solicitudes: Becario, Administrador financiero y Dirección;
  - `DesembolsoPagado` → acción "Ninguna";
  - evento fuera del catálogo → ninguna solicitud;
  - ninguna solicitud lleva datos socioeconómicos.
- [x] 4.2 Escribir las pruebas de `NotificarHito` y verificar que fallan:
  - CA-62.5: el mismo evento dos veces → una sola notificación por destinatario y tipo;
  - eventos distintos para el mismo destinatario → dos notificaciones;
  - FA-4: destinatario sin correo → aviso al Coordinador del programa.
- [x] 4.3 Implementar el catálogo, el traductor, `ResolutorDeDestinatarios` (puertos hacia las Áreas 3 y 7), las plantillas sembradas y `NotificarHito`. Verificar que pasan 4.1 y 4.2.

## 5. Infraestructura: envío, tiempo real y persistencia

- [x] 5.1 Repositorio EF Core con el índice único de idempotencia y la migración `Hu62NotificacionesDeHitos`; prueba de integración que confirma el rechazo del duplicado.
- [x] 5.2 Trabajo de Hangfire `EnviarNotificacion` con reintentos y cola separada; adaptador `ICanalDeCorreo` (SMTP).
- [x] 5.3 Prueba de integración (CA-62.3, FA-1 y RD-20): el correo falla 3 veces → la notificación queda Fallida, el hecho de origen no cambia y la bitácora local tiene el registro técnico `NotificacionFallida`.
- [x] 5.4 Adaptador SignalR de `IEmisorEnTiempoReal`, autenticado con el JWT (CA-62.4).

## 6. API

- [x] 6.1 `GET /notificaciones` (no leídas primero, paginado) y `POST /notificaciones/{id}/leida`, con el destinatario tomado del JWT.
- [x] 6.2 Pruebas: una notificación ajena responde como no encontrada; sin token → 401.

## 7. Cierre

- [x] 7.1 Verificar que cada escenario de `specs/notificaciones/spec.md` tiene al menos una prueba.
- [x] 7.2 Ejecutar `openspec validate hu62-notificar-hitos-del-proceso --strict`.
- [x] 7.3 Acordar los contratos de los eventos del catálogo con las Áreas 1, 2, 3, 4 y 7 (el catálogo usa sus nombres y campos reales).
- [x] 7.4 Archivar el change con `openspec archive hu62-notificar-hitos-del-proceso` cuando esté implementado.
