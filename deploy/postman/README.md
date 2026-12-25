# Mock de Universidad Aliada en Postman — HU-52 (Área 5 · Gestión de Becas)

Esta carpeta versiona el contrato y el entorno del **Mock de Universidad Aliada** exigido por `docs/stack-tecnologico.md` (la universidad aliada es una API externa simulada con Mock en Postman, no un actor persona). Está alineado con el código real de `src/GestionDeBecas` y con los datos semilla de la demo.

Archivos:

- `ASCENSO-Universidad-Aliada-Mock.postman_collection.json` — colección Postman v2.1 con 3 carpetas: Universidad A (Pull), Universidad B (Pull) y ASCENSO (token M2M, Push del reporte certificado y salud del Gateway).
- `ASCENSO-Universidad-Aliada-Mock.postman_environment.json` — entorno Postman con URLs, IDs semilla y placeholders vacíos para tokens/secretos.
- `README.md` — esta guía.

> **Sin secretos versionados:** los tokens, `client_secret` y `m2m_access_token` están vacíos en el entorno exportado. Complete valores solo en su Postman local y en su `.env` local (ignorado por git). Nunca copie secretos reales a la colección, al README ni a `.env.example`.

## 1. Propósito y relación con Adapter + Factory

`GestionDeBecas` integra universidades con respuestas heterogéneas mediante **Adapter + Factory**:

- **Factory:** `FabricaDeProveedoresAcademicos` (`src/GestionDeBecas/Ascenso.GestionDeBecas.Infrastructure/Universidades/Proveedores.cs`) recorre las claves `A` y `B` de `GESTION_BECAS_UNIVERSIDADES`. Para la universidad de la beca:
  - exige que `ID` sea un GUID válido e igual al `universidadId` de la beca;
  - valida que `URL` sea absoluta, sin credenciales embebidas (`UserInfo` vacío);
  - exige **HTTPS obligatorio fuera de `Development`** (solo en `Development` se acepta `http`);
  - exige `TOKEN` no vacío.
  - Si algo falla, la fábrica devuelve `null` y la consulta queda como `EstadoConsulta.Configuracion` (el mock no se invoca). Devuelve `ProveedorUniversidadA` o `ProveedorUniversidadB` según la clave.
- **Adapters:** ambos heredan de `ProveedorAcademico` y traducen su contrato al modelo común `EstatusAcademicoNormalizado` / `DatosAcademicos`:

| Aspecto | Universidad A (`ProveedorUniversidadA`) | Universidad B (`ProveedorUniversidadB`) |
|---|---|---|
| Request | `POST { "identificacion", "periodo" }` | `POST { "student": { "document" }, "periodo" }` |
| Autorización | `Authorization: Bearer <TOKEN>` | `Authorization: Bearer <TOKEN>` |
| Respuesta | Plana, en español | Anidada, en inglés |
| Matrícula | `estadoMatricula` (`Inscrito`, `NoInscrito`, `Retirado`) | `enrollment.status` (`active` → `Inscrito`, `inactive` → `NoInscrito`, `withdrawn` → `Retirado`) |
| Promedio | `promedio`, escala **0–10** | `academic.average`, escala **0–20** |
| Materias | `aprobadas`, `reprobadas` | `subjects.passed`, `subjects.failed` |
| Versionado y referencia | `version`, `referencia` | `version`, `referencia` |
| Campos extra | `valores` (`Dictionary<string,string>`, opcional) | `valores` (`Dictionary<string,string>`, opcional) |

Reglas compartidas por ambos adaptadores (`Proveedores.cs`):

- **Límite de respuesta: 64 KiB** (`LimiteBytes = 64 * 1024`). Si `Content-Length` lo supera o la lectura supera 64 KiB, devuelve `EstadoConsulta.Invalida` con el texto `"Respuesta omitida por superar 64 KiB."`. El `HttpClient` además tiene `MaxResponseContentBufferSize = 65536`, timeout configurable (`GESTION_BECAS_CONSULTAS__TIMEOUT`, 10 s por defecto) y `AllowAutoRedirect = false`.
- Valida que la identificación devuelta (`identificacion` o `student.document`) coincida con la solicitada, que `universidadId` coincida con la universidad de la beca y que `periodo` coincida con el solicitado.
- Valida `version > 0`, `referencia` no vacía y de máximo 1024 caracteres, contadores de materias no negativos, estado de matrícula válido y promedio dentro de `0..escalaMáxima` (`10` para A, `20` para B).
- Si el estado es `Retirado` y **no** viene `promedio` / `academic`, devuelve `EstadoConsulta.Retiro`.
- `ConsultarReportesDeUniversidades` omite la consulta (`EstadoConsulta.Omitida`) si el Programa/Universidad no tiene `IntercambioDeDatosHabilitado` o `ConvenioVigente`; reintenta `Fallo` hasta `GESTION_BECAS_CONSULTAS__INTENTOS` cada `GESTION_BECAS_CONSULTAS__INTERVALO_MINUTOS`.

Correspondencia HTTP/body → `EstadoConsulta`:

| Condición del proveedor | `EstadoConsulta` |
|---|---|
| `200` JSON válido y consistente | `Certificada` |
| `200` con `Retirado` / `withdrawn` sin `promedio` / `academic` | `Retiro` |
| `404` | `Desconocido` |
| `401` o `403` | `Configuracion` |
| Otros no-2xx, error de red o timeout | `Fallo` |
| `200` JSON inválido, campos faltantes/inconsistentes, estado desconocido, promedio fuera de escala o respuesta > 64 KiB | `Invalida` |
| Proveedor no configurado (ID/URL/TOKEN inválidos o URL insegura) o intercambio/convenio deshabilitado | `Configuracion` / `Omitida` |

> En los Pull, `valores` es un diccionario de **strings** (`Dictionary<string,string>`). En el Push M2M, `ReporteAcademicoCertificado.valores` es un diccionario de `ValorAcademico` (`src/GestionDeBecas/Ascenso.GestionDeBecas.Domain/CicloDeVida/Becas/EvaluadorDePermanencia.cs`), con propiedades `numero`, `siNo`, `texto` y `archivo` (por eso el ejemplo usa `{ "numero": 18 }`).

## 2. Importar la colección y el entorno en Postman

1. En Postman: **Import** → seleccione `ASCENSO-Universidad-Aliada-Mock.postman_collection.json` y `ASCENSO-Universidad-Aliada-Mock.postman_environment.json`.
2. Seleccione el entorno **ASCENSO — Universidad Aliada Mock** en la esquina superior derecha.
3. Complete solo en su entorno local:
   - `universidad_a_token` y `universidad_b_token`: cualquier valor de prueba no secreto, por ejemplo `token-prueba-a` / `token-prueba-b`. Debe ser no vacío porque la fábrica de `GestionDeBecas` rechaza `TOKEN` vacío.
   - `m2m_client_id`, `m2m_client_secret`: cliente confidencial de servicio de su Keycloak local (cuenta de servicio habilitada, rol de realm `Integracion` o `ServicioInterno`, audiencia `gestion-becas-api`). No use ni pegue secretos reales en archivos versionados.
   - `m2m_access_token`: lo llena automáticamente el request 3.1.
   - `universidad_a_url` y `universidad_b_url`: se actualizan al crear el Mock Server (sección 3).
4. Los IDs semilla ya vienen cargados: `universidad_a_id` (`123d0000-0000-4000-8000-000000000510`, Universidad Aliada Demo), `universidad_b_id` (`123d0000-0000-4000-8000-000000000511`, Universidad Aliada B Demo), `identificacion` (`V-30111222`), `periodo` (`2026-2`), `periodo_id` (`67de0000-0000-4000-8000-000000000001`, Periodo Actual sembrado) y `beca_id` (`45de0000-0000-4000-8000-000000000100`, Beca Activa de `becario.demo`).

## 3. Levantar el Postman Mock Server en 2 pasos

**Paso 1 — Crear el Mock Server desde la colección**

1. En Postman abra **Mock Servers** → **Create Mock Server** (o en la colección, menú `⋯` → **Mock collection**).
2. Seleccione la colección `ASCENSO — Universidad Aliada Mock` y el entorno `ASCENSO — Universidad Aliada Mock` (importante para que se resuelvan los placeholders `{{identificacion}}`, `{{universidad_a_id}}`, `{{periodo}}`, etc. de las Saved Examples).
3. Póngale un nombre (por ejemplo `ASCENSO-Universidad-Aliada-Mock`) y créelo. Postman le entrega una URL base con el formato `https://<tu-mock-id>.mock.pstmn.io`.

**Paso 2 — Apuntar el entorno a la URL del Mock**

En el entorno de Postman (y en su `.env` local si va a conectar `GestionDeBecas`), reemplace `<tu-mock-id>` conservando las rutas:

```text
universidad_a_url = https://<tu-mock-id>.mock.pstmn.io/universidad-a/reporte
universidad_b_url = https://<tu-mock-id>.mock.pstmn.io/universidad-b/report
```

Guarde el entorno. Las Saved Examples de cada request generan las rutas `/universidad-a/reporte` y `/universidad-b/report` del Mock Server.

### Simular cada respuesta con las Saved Examples

Para forzar una Saved Example, agregue temporalmente a la request (o a una copia que envíe a la URL del mock) uno de estos headers:

- `x-mock-response-name: <nombre exacto de la Saved Example>` — recomendado, porque hay varias respuestas `200` en la misma ruta.
- `x-mock-response-code: <código>` — útil para códigos únicos (`401`, `404`, `500`). Para `200` use el nombre, ya que hay 3 ejemplos `200` por universidad.

| Universidad | Saved Example (nombre exacto) | `x-mock-response-code` | Resultado en el adaptador |
|---|---|---|---|
| A | `200 OK — Certificada (Inscrito)` | `200` | `Certificada` (8.75/10 → 17.5/20) |
| A | `200 OK — Retiro sin promedio (EstadoConsulta.Retiro)` | `200` | `Retiro` (`Retirado` sin `promedio`) |
| A | `404 Not Found — Becario no reconocido (EstadoConsulta.Desconocido)` | `404` | `Desconocido` |
| A | `401 Unauthorized — Token inválido (EstadoConsulta.Configuracion)` | `401` | `Configuracion` |
| A | `500 Internal Server Error — Fallo del proveedor (EstadoConsulta.Fallo)` | `500` | `Fallo` |
| A | `200 OK — Payload inválido / inconsistente (EstadoConsulta.Invalida)` | `200` | `Invalida` (`universidadId` no coincide y `promedio: 15` fuera de 0–10) |
| B | `200 OK — Certificada (active → Inscrito)` | `200` | `Certificada` (17.5/20, `active` → `Inscrito`) |
| B | `200 OK — Retiro (withdrawn sin academic → EstadoConsulta.Retiro)` | `200` | `Retiro` (`withdrawn` sin `academic`) |
| B | `404 Not Found — Estudiante no reconocido (EstadoConsulta.Desconocido)` | `404` | `Desconocido` |
| B | `401 Unauthorized — Token inválido (EstadoConsulta.Configuracion)` | `401` | `Configuracion` |
| B | `500 Internal Server Error — Fallo del proveedor (EstadoConsulta.Fallo)` | `500` | `Fallo` |
| B | `200 OK — Payload inválido (EstadoConsulta.Invalida)` | `200` | `Invalida` (`enrollment.status: "unknown"` y `academic.average: 25` fuera de 0–20) |

Notas de uso:

- El script `test` de la request 1.1 / 2.1 valida la respuesta **`200 OK — Certificada`** (HTTP 200, campos obligatorios y promedio en rango). Con las demás Saved Examples esas aserciones fallan a propósito, porque simulan `Retiro`, `404`, `401`, `500` o `Invalida`.
- `GestionDeBecas` no envía los headers `x-mock-response-*`: para el Pull automático, el Mock Server responde con el ejemplo coincidente (por defecto, la primera Saved Example: la `Certificada`). Para simular en vivo otro estado desde Postman, envíe la request con el header correspondiente; para que el backend reciba otro estado, cambie temporalmente la Saved Example que coincide o apunte la URL a un ejemplo/estado deseado.

## 4. Variables de `.env` para conectar `GestionDeBecas` con el Mock

En el `.env` local (nunca versionado) configure las secciones `GESTION_BECAS_UNIVERSIDADES__A__*` y `__B__*`. `.NET` traduce `__` a `:` en la configuración. Los tokens/secretos van vacíos en `.env.example`; en su `.env` local use placeholders de prueba no secretos.

| Variable | Valor de ejemplo (sin secretos) |
|---|---|
| `GESTION_BECAS_UNIVERSIDADES__A__ID` | `123d0000-0000-4000-8000-000000000510` |
| `GESTION_BECAS_UNIVERSIDADES__A__URL` | `https://<tu-mock-id>.mock.pstmn.io/universidad-a/reporte` |
| `GESTION_BECAS_UNIVERSIDADES__A__TOKEN` | *(vacío en `.env.example`; en `.env` local use un valor de prueba no secreto, igual a `universidad_a_token`; no puede quedar vacío)* |
| `GESTION_BECAS_UNIVERSIDADES__B__ID` | `123d0000-0000-4000-8000-000000000511` |
| `GESTION_BECAS_UNIVERSIDADES__B__URL` | `https://<tu-mock-id>.mock.pstmn.io/universidad-b/report` |
| `GESTION_BECAS_UNIVERSIDADES__B__TOKEN` | *(vacío en `.env.example`; en `.env` local use un valor de prueba no secreto, igual a `universidad_b_token`; no puede quedar vacío)* |
| `GESTION_BECAS_CONSULTAS__HABILITADO` | `true` (activa el job recurrente de Hangfire que consulta universidades) |
| `GESTION_BECAS_REPORTES_CLIENTES__123d0000-0000-4000-8000-000000000510` | *(mismo valor que `m2m_client_id` para Universidad A; debe coincidir con el claim `azp` del JWT del Push)* |
| `GESTION_BECAS_REPORTES_CLIENTES__123d0000-0000-4000-8000-000000000511` | *(mismo valor que `m2m_client_id` para Universidad B; debe coincidir con el claim `azp`)* |

Consideraciones:

- `GESTION_BECAS_CONSULTAS__CRON` (por defecto cada minuto), `__INTENTOS` (3), `__INTERVALO_MINUTOS` (5) y `__TIMEOUT` (10 s) son opcionales; están definidos en `.env.example`.
- Para que el job de consultas se registre al correr con `dotnet run`, `Hangfire__Habilitado=true`; en Docker Compose ya viene habilitado. El Pull de punta a punta también requiere que la configuración académica de Programas/Universidad devuelva `IntercambioDeDatosHabilitado=true`, `ConvenioVigente=true`, `EscalaMinima=0` y `EscalaMaxima=10` (A) o `20` (B), con las credenciales `GESTION_BECAS_CONFIGURACION_ACADEMICA_*` y `AREA3_PROGRAMAS_URL`.
- El `universidadId` del `PUT` debe ser el de la universidad de la beca en la base (`becas.universidad_id`), y la clave `GESTION_BECAS_REPORTES_CLIENTES__<uuid>` debe ser el `client_id` del cliente M2M cuyo token presenta `azp` igual a ese valor. Si su semilla local usa otro UUID para la beca, ajuste estos valores en consecuencia.
- `GESTION_BECAS_UNIVERSIDADES__*__URL` debe ser HTTPS fuera de `Development` (el Mock de Postman ya lo es).

## 5. Push M2M (`PUT /internos/.../reporte-certificado`)

- Endpoint: `PUT {{gestion_becas_url}}/internos/becas/{{beca_id}}/periodos/{{periodo_id}}/reporte-certificado` (controlador `ReportesAcademicosCertificadosController`, política `Integracion`).
- Antes, el request 3.1 obtiene el token con `grant_type=client_credentials` en `{{keycloak_token_url}}` y guarda `access_token` en `m2m_access_token`.
- El controlador busca `GESTION_BECAS_REPORTES_CLIENTES:{reporte.UniversidadId:D}` y exige que el claim `azp` del token coincida; si no, responde **403**.
- El reporte usa los campos de `ReporteAcademicoCertificado` (`Persistencia/ReportesAcademicosCertificados.cs`): `version`, `universidadId`, `promedio`, `escalaMaxima`, `materiasAprobadas`, `materiasReprobadas`, `matriculaVigente`, `referenciaDeCertificacion`, `valores` y `estadoMatricula` (opcional). `estadoMatricula` debe ser válido y `matriculaVigente` debe ser `true` solo cuando sea `Inscrito`.
- `RegistrarAsync` responde **204** si inserta/actualiza el reporte (la beca existe, coincide `universidad_id` y `periodo_academico_id`, está en estado `Activa`, `Renovada` o `Suspendida`, y la versión es mayor o es igual con datos idénticos). Responde **409** si falla la validación de campos o la regla de versión (por ejemplo, `version <= 0`, promedio fuera de `0..escalaMaxima`, `escalaMaxima <= 0`, materias negativas, referencia vacía/mayor a 1024, `valores` nulo, estado/matrícula inconsistentes, o versión obsoleta/datos distintos en la misma versión).
- **Por qué entra directo a `:5005` y no por el Gateway `:5000`:** `BloqueoSuperficieInternaMiddleware` en el API Gateway responde **404** a `/internos`, `/integracion` y prefijos internos antes de YARP; el Gateway solo publica rutas públicas como `/api/seguimiento/{**catch-all}` hacia `gestion-de-becas`. La superficie M2M se consume directo en `http://localhost:5005` (o por la red interna de Compose).

## 6. Guion corto de defensa en vivo

1. **Contexto y patrón (20 s):** muestre `Proveedores.cs` y explique que `FabricaDeProveedoresAcademicos` selecciona `ProveedorUniversidadA` (español, escala 0–10) o `ProveedorUniversidadB` (inglés anidado, escala 0–20) según el `ID` de la universidad. Mencione el límite de 64 KiB, que fuera de `Development` exige HTTPS y que ambos adaptadores normalizan a `EstadoConsulta` / `EstatusAcademicoNormalizado`.
2. **Mock Server listo (10 s):** muestre la colección importada y el Mock Server creado desde las Saved Examples; confirme que `universidad_a_url` y `universidad_b_url` tienen la URL `https://<tu-mock-id>.mock.pstmn.io/...` y los paths `/universidad-a/reporte` y `/universidad-b/report`.
3. **Pull Universidad A (20 s):** envíe el request 1.1 con `x-mock-response-name: 200 OK — Certificada (Inscrito)`. Verifique HTTP 200 y los tests en verde; comente que `8.75/10` se normaliza a `17.5/20` y que el resultado es `Certificada`. Opcionalmente muestre `x-mock-response-name: 200 OK — Retiro sin promedio (EstadoConsulta.Retiro)` → `Retiro`, y `x-mock-response-code: 404` → `Desconocido`, `401` → `Configuracion`, `500` → `Fallo`, ejemplo inválido → `Invalida`.
4. **Pull Universidad B (20 s):** envíe el request 2.1 con `x-mock-response-name: 200 OK — Certificada (active → Inscrito)`. Verifique tests en verde; explique que `student.document` y `enrollment.status: "active"` se traducen a `Inscrito` y que `academic.average: 17.5` está en escala 0–20. Mencione que `withdrawn` sin `academic` → `Retiro`.
5. **Push M2M directo a Gestión de Becas (30 s):** ejecute 3.1 (obtiene y guarda `m2m_access_token`) y luego 3.2 con `PUT` directo a `http://localhost:5005/internos/becas/.../periodos/.../reporte-certificado`; muestre **204 No Content**. Explique que el controlador valida la política `Integracion` y que `azp` coincida con `GESTION_BECAS_REPORTES_CLIENTES:<universidadId>` (si no, 403), y que una versión obsoleta/inválida devuelve 409. Aclare que **no pasa por `:5000`** porque el Gateway bloquea `/internos/*` por diseño con 404 (puede mostrarlo si quiere) y solo publica `/api/seguimiento/**`.
6. **Salud del Gateway (10 s):** ejecute 3.3 `GET http://localhost:5000/salud`; verifique HTTP 200, `X-Correlation-Id` y el JSON con `estado: "Saludable"` y `servicio: "Ascenso.Gateway.Api"`, cerrando con la separación entre borde público (Gateway) y servicios internos (Gestión de Becas y Mock universitario).

## Referencias de código

- `src/GestionDeBecas/Ascenso.GestionDeBecas.Infrastructure/Universidades/Proveedores.cs`
- `src/GestionDeBecas/Ascenso.GestionDeBecas.Infrastructure/Universidades/ProcesoDeConsultasAcademicas.cs`
- `src/GestionDeBecas/Ascenso.GestionDeBecas.Infrastructure/Persistencia/ReportesAcademicosCertificados.cs`
- `src/GestionDeBecas/Ascenso.GestionDeBecas.Api/Controllers/ReportesAcademicosCertificadosController.cs`
- `src/GestionDeBecas/Ascenso.GestionDeBecas.Domain/CicloDeVida/Becas/EvaluadorDePermanencia.cs` (`ValorAcademico`)
- `src/Gateway/Ascenso.Gateway.Api/Program.cs`, `Middleware/BloqueoSuperficieInternaMiddleware.cs`, `Middleware/CorrelacionMiddleware.cs`
- `.env.example` y `docs/stack-tecnologico.md`
