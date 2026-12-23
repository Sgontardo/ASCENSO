## Why

La Auditoría al 100 % marca RF-33 (consentimiento de presentación, HU-67) y RF-34 (reporte de impacto, HU-68) sin interfaz: el servicio de Reportería ya expone los endpoints, pero el becario no tiene dónde ver y decidir su consentimiento y la Dirección no puede generar, revisar, enviar ni programar el reporte de un donante desde el portal. Este change cubre ese segundo bloque de pantallas del Área 6.

## What Changes

- **Trazabilidad:** RF-33 / HU-67 (consentimiento), RF-34 / HU-68 (reporte de impacto).
- **Módulo `features/reporteria`** con la estructura del resto del portal: puerto `FuenteDeReporteria`, adaptador HTTP hacia Reportería (CORS, `NEXT_PUBLIC_REPORTERIA_API_URL`, por defecto `http://localhost:5008`), adaptador simulado para la sesión simulada y hooks de carga.
- **Mi beca › Privacidad (HU-67):** `/reporteria/privacidad` (Becario) muestra por cada beca los donantes de su programa, los datos que se compartirían y los que nunca se comparten, el estado actual (sin decisión, otorgado o retirado) y su historial; permite otorgar eligiendo entre Nombre, Universidad, Carrera, Promedio y Testimonio (con su texto, hasta 1.000 caracteres) y retirar en cualquier momento.
- **Reportes de impacto (HU-68):** `/reporteria/impacto` (Dirección) elige donante, programas opcionales y periodo; genera y muestra la vista previa con la fecha de corte, la sección agregada por programa y los perfiles que consintieron; descarga el PDF; «Exportar y enviar» al contacto del donante con el aviso cuando no tiene correo; lista los reportes del donante y administra el envío programado al cierre de cada periodo.
- **Navegación:** «Mi privacidad» para el Becario y «Reportes de impacto» para la Dirección.

## Capabilities

### Modified Capabilities

- `web-frontend`

## Impact

- **Portal (`src/Web`):** `features/reporteria/*`, `app/(portal)/reporteria/*`, `shared/auth/navegacionPorRol.ts` (área `reporteria` y sus entradas).
- **Configuración:** `NEXT_PUBLIC_REPORTERIA_API_URL` ya se agrega con el change `area6-pantallas-notificaciones-y-consultas`; aquí solo se usa con su valor por defecto.
- **Backend:** sin cambios.
- **Otras áreas:** solo lectura. Los donantes se listan con la fuente pública de Programas (Área 3) y los periodos con `GET /api/calendario/periodos` del Área 7.
