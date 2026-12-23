<#
.SYNOPSIS
    Registra en Administración (Área 7) a los usuarios demo de Keycloak, con el mismo id.

.DESCRIPTION
    `aprovisionar-demo.ps1` crea los usuarios demo en Keycloak, pero la autorización la decide Administración con
    su propia tabla de usuarios: sin una fila con el mismo id, cualquier rol del personal recibe 403. Este script,
    para entornos locales, lee el id de cada usuario demo en Keycloak y escribe en `ascenso_identidad`:

      - personal (`administracion.usuario`): direccion.demo (Dirección, todos los programas), coordinador.demo
        (Coordinador, los programas de KEYCLOAK_DEMO_PROGRAMAS), finanzas.demo (Administrador financiero, todos),
        evaluador1.demo (comité interno, los mismos programas) y evaluador2.demo (evaluador externo, comités de
        esos programas);
      - cuentas (`administracion.cuenta`): postulante.demo y becario.demo, activas.

    Es idempotente: usa `ON CONFLICT (id) DO UPDATE`, así que una segunda ejecución actualiza tipo, alcance y
    programas sin duplicar. No toca otros usuarios. No imprime contraseñas ni secretos.

    Requisitos: Keycloak y Postgres del `docker compose` en marcha y `aprovisionar-demo.ps1` ya ejecutado.

.PARAMETER RutaDelEnv
    Ruta del archivo `.env`. Por defecto, el de la raíz del proyecto.

.PARAMETER Contenedor
    Contenedor de Postgres. Por defecto, `ascenso-postgres`.

.EXAMPLE
    ./deploy/keycloak/sembrar-area7-demo.ps1
#>
[CmdletBinding()]
param(
    [string]$RutaDelEnv = (Join-Path $PSScriptRoot '..\..\.env'),
    [string]$Contenedor = 'ascenso-postgres'
)

$ErrorActionPreference = 'Stop'

function Leer-Env([string]$Ruta) {
    $valores = @{}
    if (-not (Test-Path $Ruta)) { return $valores }
    foreach ($linea in Get-Content -Path $Ruta -Encoding UTF8) {
        if ($linea -match '^\s*([A-Za-z0-9_]+)\s*=\s*(.*)\s*$') {
            $valores[$Matches[1]] = $Matches[2].Trim().Trim('"')
        }
    }
    return $valores
}

$envVars = Leer-Env $RutaDelEnv
function Valor([string]$Clave, [string]$PorDefecto = '') {
    $deEntorno = [Environment]::GetEnvironmentVariable($Clave)
    if ($deEntorno) { return $deEntorno }
    if ($envVars.ContainsKey($Clave) -and $envVars[$Clave]) { return $envVars[$Clave] }
    return $PorDefecto
}

$urlKeycloak = (Valor 'KEYCLOAK_URL' 'http://localhost:8080').TrimEnd('/')
$adminUsuario = Valor 'KEYCLOAK_ADMIN_USER'
$adminContrasena = Valor 'KEYCLOAK_ADMIN_PASSWORD'
$programasTexto = Valor 'KEYCLOAK_DEMO_PROGRAMAS'
if (-not $adminUsuario -or -not $adminContrasena) {
    Write-Host 'ERROR: faltan KEYCLOAK_ADMIN_USER o KEYCLOAK_ADMIN_PASSWORD en el .env.'
    exit 1
}
$programas = @($programasTexto -split '[,;\s]+' | Where-Object { $_ -match '^[0-9a-fA-F-]{36}$' })
if ($programas.Count -eq 0) {
    Write-Host 'ERROR: defina KEYCLOAK_DEMO_PROGRAMAS con el UUID del programa a cargo de coordinador.demo.'
    exit 1
}

try {
    $token = (Invoke-RestMethod -Method Post -Uri "$urlKeycloak/realms/master/protocol/openid-connect/token" -Body @{
            grant_type = 'password'; client_id = 'admin-cli'; username = $adminUsuario; password = $adminContrasena
        }).access_token
} catch {
    Write-Host 'ERROR: no se pudo obtener el token de administración de Keycloak.'
    exit 1
}

function Id-En-Keycloak([string]$Correo) {
    $lista = Invoke-RestMethod -Uri "$urlKeycloak/admin/realms/ascenso/users?username=$([uri]::EscapeDataString($Correo))&exact=true" `
        -Headers @{ Authorization = "Bearer $token" }
    $usuario = @($lista) | Where-Object { $_.username -eq $Correo } | Select-Object -First 1
    if (-not $usuario) { throw "El usuario $Correo no existe en Keycloak: corra antes aprovisionar-demo.ps1." }
    return $usuario.id
}

$arreglo = "ARRAY[" + (($programas | ForEach-Object { "'$_'::uuid" }) -join ',') + "]"
$personal = @(
    @{ Correo = 'direccion.demo@ascenso.test'; Nombre = 'Dirección Demo'; Clase = 'Interno'; Tipo = 'Direccion'; Alcance = 'Todos'; Programas = "ARRAY[]::uuid[]"; Institucion = 'NULL' },
    @{ Correo = 'coordinador.demo@ascenso.test'; Nombre = 'Coordinador Demo'; Clase = 'Interno'; Tipo = 'Coordinador'; Alcance = 'Programas'; Programas = $arreglo; Institucion = 'NULL' },
    @{ Correo = 'finanzas.demo@ascenso.test'; Nombre = 'Finanzas Demo'; Clase = 'Interno'; Tipo = 'AdministradorFinanciero'; Alcance = 'Todos'; Programas = "ARRAY[]::uuid[]"; Institucion = 'NULL' },
    @{ Correo = 'evaluador1.demo@ascenso.test'; Nombre = 'Evaluador Interno Demo'; Clase = 'Interno'; Tipo = 'MiembroDelComite'; Alcance = 'Programas'; Programas = $arreglo; Institucion = 'NULL' },
    @{ Correo = 'evaluador2.demo@ascenso.test'; Nombre = 'Evaluador Externo Demo'; Clase = 'EvaluadorExterno'; Tipo = 'MiembroDelComite'; Alcance = 'ComitesDe'; Programas = $arreglo; Institucion = "'Universidad Demo'" }
)
$cuentas = @(
    @{ Correo = 'postulante.demo@ascenso.test'; Nombre = 'Postulante Demo'; EsBecario = 'false' },
    @{ Correo = 'becario.demo@ascenso.test'; Nombre = 'Becario Demo'; EsBecario = 'true' }
)

$sql = New-Object System.Text.StringBuilder
[void]$sql.AppendLine('BEGIN;')
foreach ($p in $personal) {
    $id = Id-En-Keycloak $p.Correo
    [void]$sql.AppendLine(@"
INSERT INTO administracion.usuario (id, correo, nombre, clase, tipo, alcance, institucion, estado, creado_en, programas)
VALUES ('$id', '$($p.Correo)', '$($p.Nombre)', '$($p.Clase)', '$($p.Tipo)', '$($p.Alcance)', $($p.Institucion), 'Activo', now(), $($p.Programas))
ON CONFLICT (id) DO UPDATE SET nombre = EXCLUDED.nombre, clase = EXCLUDED.clase, tipo = EXCLUDED.tipo, alcance = EXCLUDED.alcance,
    institucion = EXCLUDED.institucion, estado = 'Activo', desactivado_en = NULL, motivo_de_desactivacion = NULL,
    programas = EXCLUDED.programas;
"@)
}
foreach ($c in $cuentas) {
    $id = Id-En-Keycloak $c.Correo
    [void]$sql.AppendLine(@"
INSERT INTO administracion.cuenta (id, correo, nombre, estado, es_becario, creada_en, acepto_tratamiento_de_datos_en, verificada_en)
VALUES ('$id', '$($c.Correo)', '$($c.Nombre)', 'Activa', $($c.EsBecario), now(), now(), now())
ON CONFLICT (id) DO UPDATE SET nombre = EXCLUDED.nombre, estado = 'Activa', es_becario = EXCLUDED.es_becario, verificada_en = COALESCE(administracion.cuenta.verificada_en, now());
"@)
}
[void]$sql.AppendLine('COMMIT;')

$usuarioPg = Valor 'POSTGRES_USER' 'postgres'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$OutputEncoding = [Text.Encoding]::UTF8
$sql.ToString() | docker exec -i $Contenedor psql -v ON_ERROR_STOP=1 -q -U $usuarioPg -d ascenso_identidad
if ($LASTEXITCODE -ne 0) {
    Write-Host 'ERROR: Postgres rechazó la semilla; no se aplicó ningún cambio.'
    exit 1
}
Write-Host "Semilla del Área 7 aplicada: $($personal.Count) usuarios del personal y $($cuentas.Count) cuentas."
