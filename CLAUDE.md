# ASCENSO — Guía para la IA

Plataforma de Becas y Ayudas Estudiantiles (postulantes, comité evaluador, universidades aliadas, etc.). Proyecto de Desarrollo de Software, UCAB, septiembre-enero 2026.

Detalle completo del stack y de las reglas: [docs/stack-tecnologico.md](docs/stack-tecnologico.md).

## Idioma
- Documentación, specs e historias de usuario en **español**.
- Código: usar el **lenguaje ubicuo del negocio** (DDD) en nombres de clases, variables, métodos, eventos y estados. Los **estados deben llamarse exactamente como los define el documento oficial del proyecto**.

## Stack obligatorio (no proponer alternativas)
| Necesidad | Tecnología |
|---|---|
| Frontend web | React + Next.js |
| Backend transaccional | .NET Core (C#) |
| BD transaccional | PostgreSQL |
| ORM | Entity Framework Core |
| Arquitectura | **Microservicios** (obligatorio) |
| Identidad (usuarios, contraseñas, 2FA, roles) | Keycloak |
| Autorización en APIs | JWT emitido por Keycloak, validado en cada endpoint |
| Almacenamiento de datos / documentos | Firebase |
| Tareas programadas (RF-26) | Hangfire |
| Notificaciones en tiempo real | WebSocket (SignalR) en un servicio de notificaciones separado |
| Universidad aliada | API externa (Mock API en Postman), **no** es un actor persona |
| Proceso de desarrollo | OpenSpec (`/opsx:propose`, `/opsx:apply`, ...) |

## Reglas de arquitectura y diseño
- POO, SOLID y patrones de diseño explícitos.
- DDD + Arquitectura Hexagonal (dominio sin dependencias de infraestructura; puertos y adaptadores), arquitectura en capas.
- Máquinas de estado para las transiciones con restricciones de negocio (p. ej. estados de una postulación).
- CQRS: separar comandos (BD transaccional) de consultas (modelo/BD de lectura).
- Integración con APIs de universidades con respuestas heterogéneas: Adapter + Strategy/Factory (un adaptador por universidad hacia un modelo común).
- TDD (pruebas primero), AOP para preocupaciones transversales (bitácora, auditoría, autorización) y refactoring continuo.
- **Bitácora/log** de operaciones relevantes: requerimiento técnico, con trazabilidad.
- Seguridad: cada usuario solo ve lo que le corresponde; se valida en la API a partir del JWT, nunca solo en el frontend.
- Calendario con alertas (p. ej. aviso antes del cierre de una postulación).
- Carga de datos inicial desde Excel mediante un proceso de transformación (ETL) hacia la BD.

## Variables de entorno y secretos
- **Nunca** escribir en el código ni commitear credenciales, connection strings, API keys ni secretos de Keycloak/Firebase.
- Usar `.env` / user-secrets (ignorados por git) y mantener actualizado `.env.example` con las claves sin valores.

## Requerimientos
- 30 RF núcleo (obligatorios), 7 "poderosos de tener", 3 opcionales; 8 actores.
- Cada RF se traduce en una o más historias de usuario; mantener trazabilidad RF ↔ historia ↔ spec ↔ código/tests.
- Los RNF del documento oficial son obligatorios.
- Analizar y documentar reglas de negocio implícitas que no estén escritas en el documento.
- Pueden agregarse requerimientos durante el semestre (p. ej. procesamiento de pagos): diseñar extensible.
