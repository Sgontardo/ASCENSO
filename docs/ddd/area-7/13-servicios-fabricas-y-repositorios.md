# 13 · Servicios, fábricas y repositorios

## Servicios de dominio

| Servicio | BC | Responsabilidad |
|---|---|---|
| `ServicioDeAutorizacion` | Identidad y Acceso | Punto único de decisión de acceso para todas las áreas ([09](09-servicio-de-autorizacion.md)) |
| `PoliticaDeCamposSensibles` | Identidad y Acceso | Decide qué campos ve cada usuario (datos socioeconómicos, evaluaciones de otros) (RD-25, RN-25) |
| `GuardianDeDireccion` | Identidad y Acceso | Impide desactivar o cambiar de tipo al último usuario Activo de Dirección (I-U4) |
| `DetectorDeAccesosDenegados` | Identidad y Acceso | 10 `AccesoDenegado` de un usuario en 10 minutos → `AccesosDenegadosRepetidos` |

## Fábricas

| Fábrica | Qué garantiza |
|---|---|
| `Usuario.RegistrarPostulante(...)` | Clase Externo, rol Postulante, `PendienteDeVerificacion`, aceptación del tratamiento de datos |
| `Usuario.CrearInterno(...)` / `CrearEvaluadorExterno(...)` | Correo no usado por un Postulante o Becario (I-U1); alcance válido para la clase (I-U5) |
| `TipoDeUsuario.Crear(...)` | Sin permisos incompatibles (I-T1); `RequiereSegundoFactor = true` |
| `ConflictoDeInteres.Declarar(...)` | Causa y explicación presentes; uno por `(declarante, postulante)` (I-CI2, I-CI4) |
| `CalendarioAcademico.CrearPeriodo(...)` | Código único, rango válido, sin solaparse (I-CA2) |

## Repositorios

| Interfaz | Esquema PostgreSQL |
|---|---|
| `IUsuarioRepository`, `ITipoDeUsuarioRepository`, `IConflictoRepository`, `IResponsableAlternoRepository`, `ICatalogoDeIncompatibilidadesRepository` | `acceso` |
| `ICalendarioRepository` | `calendario` |

## Puertos de salida

| Puerto | Tipo | Implementación prevista | Lo usan |
|---|---|---|---|
| `IProveedorDeIdentidad` | ACL | Keycloak: crear cuenta, enviar verificación, política de contraseña, bloqueo por fuerza bruta, TOTP obligatorio por grupo, cerrar sesiones, restablecer TOTP, invitar | Identidad y Acceso |
| `IConsultaDeProgramas` | Cliente/Proveedor | Área 3: programa de un recurso, responsable | Identidad y Acceso |
| `IConsultaDeUsoDePeriodo` | Cliente/Proveedor | Pregunta a las Áreas 1, 3 y 5 si hay programas, ciclos o becas ligados a un código | Calendario |
| `IPublicadorDeEventos` | Salida | Outbox | ambos |
| `INotificador` | Salida | Comunicaciones (Área 6) | ambos |
| `IBitacora` | Shared Kernel | Auditoría (Área 6) | ambos |
| `IReloj` | Salida | Hora del servidor (para pruebas: reloj fijo) | ambos |
