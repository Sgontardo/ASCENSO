# Proposal — Base de Frontend, Design System y Estructura Modular (`src/Web`)

## Why

Los microservicios backend de ASCENSO avanzan en `.NET 8`, pero todavía no existe la aplicación web en **React + Next.js** exigida por el stack del proyecto (`docs/stack-tecnologico.md`). Construir primero la base común compartida en `src/Web/` —con el Design System oficial extraído del Figma (*ASCENSO — Plantilla de pantallas*), la arquitectura modular por áreas, el cliente HTTP y el módulo de sesión/roles— permite que las 7 áreas desarrollen sus pantallas en paralelo sin conflictos de merge y con total coherencia visual.

## What Changes

- **Aplicación Next.js (App Router + TypeScript + Tailwind CSS) en `src/Web/`:**
  - Estructura *feature-based* separando rutas delgadas (`src/app/`), módulos aislados para las 7 áreas (`src/features/{postulacion,evaluacion,programas,desembolsos,seguimiento,comunicaciones,identidad}`) y base compartida (`src/shared/{ui,api,auth,utils,styles}`).
- **Tokens oficiales y Design System en `src/shared/ui/` (extraídos de Figma `00 · Fundamentos y componentes`):**
  - Paleta institucional (`#007a37`, `#fbc332`, `#38b2e3`, `#16749c`, `#c93b3b`, `#0e2419`, `#f5f6f1`, `#ffffff`, `#e2e6df`, `#55665c`, `#8a978f` y fondos `-50`), tipografía `Plus Jakarta Sans` y componentes reutilizables (`LogoMarca`, `Boton`, `Insignia`, `Campo`, `TarjetaKpi`, `Avatar`, `Tabla`, `Modal`, `Alerta`, `EstadoVacio`, `PasoAPaso`).
- **Shell del portal y pantallas base (`ShellDelPortal`, `/login`, `/inicio`):**
  - Sidebar oscuro (`#0e2419`) con logo, badge de rol en acento amarillo, ítems filtrados por rol/Jefatura y bloque de perfil/cierre de sesión; topbar con buscador, pill de período académico, campana de notificaciones y avatar; página `/login` base alineada al frame `Acceso · Inicio de sesión`.
- **Cliente HTTP unificado (`src/shared/api/`):**
  - Lectura de `NEXT_PUBLIC_API_URL` (API Gateway `:5000` o servicio local en desarrollo), inyección automática de JWT `Bearer`, `X-Correlation-Id` y traducción uniforme de `ProblemDetails` (`400`, `401`, `403`, `404`, `409`, `422`, `503`).
- **Sesión Keycloak y autorización por rol (`src/shared/auth/`):**
  - Integración preparada para Keycloak PKCE (`NEXT_PUBLIC_KEYCLOAK_*`), soporte para los roles del negocio (`Postulante`, `Becario`, `Coordinador`, `MiembroDelComite`, `Direccion`, `AdministradorFinanciero`, `Auditor`) + contexto de `JefaturaDelComite`, guardia de rutas y modo simulado exclusivamente en desarrollo/pruebas (`NEXT_PUBLIC_AUTH_MODO=simulado`).
- **Testing TDD y documentación de equipo:**
  - Configuración de `Vitest` + `React Testing Library`, guía `src/Web/README.md` y variables `NEXT_PUBLIC_*` sin secretos en `.env.example`.

## Capabilities

### New Capabilities
- `web-frontend`: aplicación base React + Next.js de ASCENSO con Design System oficial de Figma, arquitectura modular por áreas, shell del portal, cliente HTTP estándar y control de acceso por sesión y roles.

### Modified Capabilities
- *(Ninguna: no modifica microservicios `.NET` ni specs existentes).*

## Impact

- **Trazabilidad PRD / Stack:** cumple el stack obligatorio *React + Next.js* (`docs/stack-tecnologico.md`), RNF de usabilidad, consistencia visual, seguridad basada en JWT/roles (`Keycloak`), mantenimiento modular y trazabilidad de correlación (`X-Correlation-Id`).
- **Microservicios / Áreas impactadas:** base compartida para las **7 áreas** (`postulacion`, `evaluacion`, `programas`, `desembolsos`, `seguimiento`, `comunicaciones`, `identidad`) consumiendo a través del API Gateway (`NEXT_PUBLIC_API_URL`). No modifica código en `src/Evaluacion/`, `src/Programas/` ni otros backends.
- **Archivos nuevos / actualizados:** carpeta `src/Web/`, `.env.example` (claves `NEXT_PUBLIC_*` vacías salvo defaults no sensibles).
