# Stack tecnológico y lineamientos técnicos — ASCENSO

Fuente: notas de clase del 21-09. Este documento es la referencia del equipo; [CLAUDE.md](../CLAUDE.md) y [openspec/config.yaml](../openspec/config.yaml) contienen un resumen para la IA.

## 1. Tecnologías

| Capa / necesidad | Tecnología | Obligatoriedad | Notas |
|---|---|---|---|
| Frontend web | React + Next.js | Obligatorio | |
| Backend transaccional | .NET Core (C#) | Obligatorio | |
| BD transaccional | PostgreSQL | Obligatorio | |
| Acceso a datos | ORM → Entity Framework Core | Obligatorio | |
| Arquitectura | Microservicios | Obligatorio | |
| Identidad | Keycloak | Recomendado | Usuarios, contraseñas, 2FA, roles. Evita implementar auth propia. |
| Autorización | JWT (emitido por Keycloak) | Obligatorio | Cada API valida el token para decidir qué información puede ver el usuario. |
| Datos / documentos | Firebase | Indicado en clase | Rol exacto por confirmar (almacenamiento de documentos y/o datos). |
| Jobs programados | Hangfire | Indicado en clase | RF-26: ejecución periódica automática. |
| Notificaciones tiempo real | WebSocket (SignalR) | Indicado en clase | Servicio de notificaciones separado. |
| Calendario y alertas | — | Requerimiento | Alertas antes del cierre de postulaciones y otros hitos. |
| Universidad aliada | API externa simulada (Mock en Postman) | Obligatorio | Se modela como integración externa, no como persona. |
| Carga inicial | Excel → transformación → BD | Requerimiento | El Excel se entregará más adelante. |
| Proceso | OpenSpec | Obligatorio | |

## 2. Arquitectura y diseño
- Fundamentos de POO, SOLID y patrones de diseño.
- DDD + Hexagonal; arquitectura en capas; lenguaje ubicuo preciso.
- Estados con los nombres exactos del documento del proyecto; máquinas de estado para restricciones de negocio.
- CQRS: BD transaccional para escritura y modelo/BD de consulta para lectura.
- Patrones para normalizar las respuestas de las APIs de cada universidad (Adapter + Strategy/Factory).
- TDD, AOP y refactoring.
- Bitácora/log de lo que ocurre en el sistema (requerimiento técnico), con trazabilidad y transversalidad.
- Segmentación de problemas.

## 3. Seguridad y configuración
- Cada usuario solo accede a la información que le corresponde, validado en la API vía JWT.
- Variables de entorno gestionadas profesionalmente: ninguna clave de BD, API key o secreto en el repositorio. Ver [.env.example](../.env.example).

## 4. Requerimientos
- 30 RF núcleo (obligatorios), 7 "poderosos de tener" (nota adicional), 3 opcionales. 8 actores.
- Entregables de análisis: historias de usuario, modelo de dominio y arquitectura.
- Cada RF → una o más historias de usuario (p. ej. RF-04 con condiciones subdivididas).
- RNF del documento: fijos y obligatorios; se pueden añadir otros.
- Analizar reglas de negocio implícitas. Criterios y pesos deben sumar 100%.
- Pueden añadirse requerimientos durante el semestre (p. ej. procesamiento de pagos).
- Se entregará un script de prueba para validar reglas; los datos de prueba los prepara el equipo para el día de la entrega.

## 5. Puntos por confirmar
- Rol exacto de Firebase dentro de la arquitectura.
- En las notas aparece "Chrome/Hangfire"; se asume Cron/Hangfire.
