# 13 · Value Objects

Inmutables, con igualdad por atributos y validación en el constructor. En EF Core se mapean con `OwnsOne` / conversores de valor; no son entidades.

## Shared Kernel (compartidos con todas las áreas)

| VO | Atributos y reglas |
|---|---|
| `Actor` | `Tipo` (Usuario, Sistema), `UsuarioId?`, `Nombre` (o nombre del proceso programado), `Rol` en ese momento. Si es Sistema, el nombre del proceso es obligatorio (CA-70.2). |
| `EntidadAfectada` | `Tipo` (Postulación, Beca, Oferta, Desembolso, Usuario, TipoDeUsuario, Periodo, Consulta, Programa…), `Id`. |
| `EntradaDeBitacora` | Contrato de `IBitacora.Registrar` (ver [11](11-agregado-registro-de-bitacora.md) §3). |
| `CodigoDePeriodo` | Formato `AAAA-N`; lo define el Área 7 (lenguaje publicado). |
| Ids tipados | `ProgramaId`, `PersonaId`, `UsuarioId`, `BecaId`, `DonanteId` (envuelven `Guid`). |

## Comunicaciones

| VO | Atributos y reglas |
|---|---|
| `NotificacionId`, `PlazoId`, `ConsultaId`, `MensajeId` | Ids tipados. |
| `Destinatario` | `Id` (PersonaId o UsuarioId), `Tipo` (Postulante, Becario, Interno, Donante), `Nombre`, `Correo?`. El correo se valida al crearse; puede ser nulo (HU-62 FA-4). |
| `AccionEsperada` | `Descripcion`, `FechaLimite?`. `AccionEsperada.Ninguna` es un valor explícito; con fecha límite, la descripción no puede ser "Ninguna". |
| `ContenidoDeNotificacion` | `QueOcurrio` (texto), `AccionEsperada`, `Enlace` (ruta relativa). |
| `ReferenciaDeEvento` | `Id`, `Nombre`, `OcurridoEn`. Base de la idempotencia (I-N2). |
| `Canal` | `Plataforma` (siempre), `Correo` (obligatorio), `Sms` (si el programa lo activa). |
| `EstadoDeNotificacion` / `EstadoDeEntrega` | Pendiente, Enviada, Fallida, Leída / Pendiente, Enviada, Fallida. |
| `Antelacion` | Cantidad positiva de días (o de horas para el comité). En una política: sin repetidos, ordenadas de mayor a menor, máximo 5. |
| `TipoDePlazo` | `CierreDeCiclo`, `Subsanacion`, `RespuestaAOferta`, `Compromiso`, `ReporteAcademico`, `VentanaDeRenovacion`, `RevisionDelComite`. |
| `EstadoDePlazo` | Pendiente, Cumplido, Anulado. |
| `ReferenciaDeExpediente` | Tipo (Postulación, Beca, Oferta, Ciclo de evaluación), `Id`, `ProgramaId`. |
| `Participante` | `PersonaId`, `UsuarioId`, rol (Postulante, Becario o personal interno). |
| `Asunto` | 3 a 120 caracteres. |
| `EstadoDeConsulta` | Abierta, Respondida, Cerrada. |
| `ReferenciaDeArchivo` | Referencia a un archivo en Firebase (PDF/JPG/PNG para adjuntos, RD-01). |

## Reportería e Indicadores

| VO | Atributos y reglas |
|---|---|
| `DatoAutorizado` | `Nombre`, `Universidad`, `Carrera`, `Promedio`, `Testimonio`. **No existen** valores para ingreso familiar, composición familiar ni identificación (I-CO2). |
| `Testimonio` | Hasta 1.000 caracteres. |
| `CambioDeConsentimiento` | Estado, datos autorizados, fecha y hora. |
| `ResumenDeImpacto` | Sección agregada del reporte por programa (becarios, distribución con "Otras", aportes, promedio agregado, tasas). |
| `PerfilIndividual` | Datos autorizados de un becario con consentimiento que aplica. |
| `UmbralDeGrupoPequeno` | Entero positivo; 5 por defecto (RD-29). |
| `FechaDeCorte` | Momento al que corresponden los datos. |
| `EstadoDeReporte` | `Generado`, `Enviado`, `GeneradoSinEnvio`. |

## Auditoría y Cumplimiento

| VO | Atributos y reglas |
|---|---|
| `NombreDeAccion` | Nombre de evento del catálogo conocido. |
| `Sello` | 64 caracteres hexadecimales (`SHA-256`). |
| `FiltrosDeAuditoria` | Programa (uno o todos) + periodo **o** rango de fechas (exactamente uno de los dos). |
| `ManifiestoDeAuditoria` | Contenidos incluidos y documentos faltantes. |
| `EnlaceTemporal` | `Url`, `VenceEn` (7 días por defecto). |
| `EstadoDeExportacion` | `Solicitada`, `EnProceso`, `Generada`, `SinDatos`, `Fallida`. |
