<#
.SYNOPSIS
    Verifica que el realm `ascenso` tenga todo lo que necesita la demo de ASCENSO.

.DESCRIPTION
    Comprueba, contra un Keycloak en ejecución:
      - los protocol mappers `programas` y `es_jefatura_del_comite` del cliente `ascenso-web`;
      - los usuarios demo (`coordinador.demo`, `evaluador1.demo`, `evaluador2.demo` y
        `postulante.demo`) con sus roles, atributos, correo verificado y `CONFIGURE_TOTP`;
      - los clientes de servicio con cuenta habilitada, su rol de realm y su mapper de audiencia.

    Los datos de administración se leen de `.env` (`KEYCLOAK_ADMIN_USER`,
    `KEYCLOAK_ADMIN_PASSWORD`, `KEYCLOAK_URL` o `KEYCLOAK_PORT` y `KEYCLOAK_REALM`).
    El script nunca imprime contraseñas, secretos de clientes ni estados OTP.

    Contrato de salida:
      0 = aprovisionamiento completo; no falta ningún elemento.
      1 = faltan elementos; se listan uno por uno con el prefijo `FALTA:`.
      2 = no se pudo verificar (falta configuración en `.env` o Keycloak no responde).

.PARAMETER RutaDelEnv
    Ruta del archivo `.env` del repositorio. Por defecto, el de la raíz del proyecto.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File deploy/keycloak/verificar-aprovisionamiento.ps1
#>
[CmdletBinding()]
param(
    [string]$RutaDelEnv
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($RutaDelEnv)) {
    $RutaDelEnv = Join-Path $PSScriptRoot '..\..\.env'
}

$script:UrlKeycloak = ''
$script:Realm = 'ascenso'
$script:Token = ''
$script:Faltantes = New-Object 'System.Collections.Generic.List[string]'

function Leer-Env {
    param([string]$Ruta)

    if (-not (Test-Path -LiteralPath $Ruta)) {
        throw "No existe el archivo .env en '$Ruta'. Copie .env.example y complete los valores."
    }

    $valores = @{}
    foreach ($linea in [System.IO.File]::ReadAllLines($Ruta, [System.Text.Encoding]::UTF8)) {
        $texto = $linea.Trim()
        if ($texto.Length -eq 0 -or $texto.StartsWith('#')) { continue }
        $separador = $texto.IndexOf('=')
        if ($separador -le 0) { continue }
        $nombre = $texto.Substring(0, $separador).Trim()
        $valor = $texto.Substring($separador + 1).Trim()
        if (($valor.StartsWith('"') -and $valor.EndsWith('"')) -or
            ($valor.StartsWith("'") -and $valor.EndsWith("'"))) {
            $valor = $valor.Substring(1, $valor.Length - 2)
        }
        $valores[$nombre] = $valor
    }
    return $valores
}

function Invoke-AdminApi {
    param(
        [Parameter(Mandatory = $true)][string]$Metodo,
        [Parameter(Mandatory = $true)][string]$Ruta,
        $Cuerpo = $null,
        [switch]$PermitirNoEncontrado
    )

    $parametros = @{
        Method      = $Metodo
        Uri         = "$script:UrlKeycloak/admin/realms/$script:Realm$Ruta"
        Headers     = @{ Authorization = "Bearer $script:Token" }
        ContentType = 'application/json'
    }
    if ($null -ne $Cuerpo) {
        $parametros.Body = ($Cuerpo | ConvertTo-Json -Depth 30 -Compress)
    }

    try {
        return Invoke-RestMethod @parametros
    }
    catch {
        $respuesta = $_.Exception.Response
        if ($PermitirNoEncontrado -and $null -ne $respuesta -and [int]$respuesta.StatusCode -eq 404) {
            return $null
        }
        throw
    }
}

function Obtener-TokenDeAdministrador {
    $cuerpo = @{
        grant_type = 'password'
        client_id  = 'admin-cli'
        username   = $script:AdminUser
        password   = $script:AdminPassword
    }
    try {
        $respuesta = Invoke-RestMethod -Method Post `
            -Uri "$script:UrlKeycloak/realms/master/protocol/openid-connect/token" `
            -Body $cuerpo -ContentType 'application/x-www-form-urlencoded'
    }
    catch {
        throw "No se pudo autenticar como administrador en Keycloak. Revise KEYCLOAK_ADMIN_USER y KEYCLOAK_ADMIN_PASSWORD en .env."
    }
    if ([string]::IsNullOrWhiteSpace($respuesta.access_token)) {
        throw 'Keycloak no devolvió un token de administrador.'
    }
    return $respuesta.access_token
}

function Obtener-Cliente {
    param([string]$ClientId)
    $lista = Invoke-AdminApi -Metodo 'Get' `
        -Ruta "/clients?clientId=$([uri]::EscapeDataString($ClientId))&first=0&max=100"
    return @($lista) | Where-Object { $_.clientId -eq $ClientId } | Select-Object -First 1
}

function Obtener-Usuario {
    param([string]$NombreDeUsuario)
    $lista = Invoke-AdminApi -Metodo 'Get' `
        -Ruta "/users?username=$([uri]::EscapeDataString($NombreDeUsuario))&exact=true&first=0&max=100"
    return @($lista) | Where-Object { $_.username -eq $NombreDeUsuario } | Select-Object -First 1
}

function Agregar-Faltante {
    param([string]$Mensaje)
    $script:Faltantes.Add($Mensaje)
    Write-Host "FALTA: $Mensaje"
}

function Valor-DeConfiguracion {
    param($Configuracion, [string]$Nombre)

    if ($null -eq $Configuracion) { return $null }
    $propiedad = $Configuracion.PSObject.Properties[$Nombre]
    if ($null -eq $propiedad) { return $null }
    return $propiedad.Value
}

function Comprobar-Mapper {
    param(
        [string]$Descripcion,
        $Mappers,
        [string]$Nombre,
        [string]$TipoDeJson,
        [string]$ValorMultivaluado
    )

    $mapper = @($Mappers) | Where-Object { $_.name -eq $Nombre } | Select-Object -First 1
    if ($null -eq $mapper) {
        Agregar-Faltante "mapper '$Nombre' en $Descripcion"
        return
    }

    $ok = $true
    if ($mapper.protocolMapper -ne 'oidc-usermodel-attribute-mapper') { $ok = $false }
    if ((Valor-DeConfiguracion $mapper.config 'user.attribute') -ne $Nombre) { $ok = $false }
    if ((Valor-DeConfiguracion $mapper.config 'claim.name') -ne $Nombre) { $ok = $false }
    if ((Valor-DeConfiguracion $mapper.config 'jsonType.label') -ne $TipoDeJson) { $ok = $false }
    if ((Valor-DeConfiguracion $mapper.config 'multivalued') -ne $ValorMultivaluado) { $ok = $false }
    if ((Valor-DeConfiguracion $mapper.config 'access.token.claim') -ne 'true') { $ok = $false }
    if ((Valor-DeConfiguracion $mapper.config 'id.token.claim') -ne 'true') { $ok = $false }
    if (-not $ok) {
        Agregar-Faltante "configuración del mapper '$Nombre' en $Descripcion"
    }
}

function Comprobar-RolesDeUsuario {
    param([string]$NombreDeUsuario, $Usuario, [string[]]$RolesEsperados)

    $roles = Invoke-AdminApi -Metodo 'Get' -Ruta "/users/$($Usuario.id)/role-mappings/realm"
    $nombres = @(@($roles) | ForEach-Object { $_.name })
    foreach ($rol in $RolesEsperados) {
        if ($nombres -notcontains $rol) {
            Agregar-Faltante "rol '$rol' de $NombreDeUsuario"
        }
    }
}

function Comprobar-Atributo {
    param([string]$NombreDeUsuario, $Usuario, [string]$Atributo)

    $valores = $Usuario.attributes.$Atributo
    if ($null -eq $valores -or @($valores).Count -eq 0) {
        Agregar-Faltante "atributo '$Atributo' de $NombreDeUsuario"
        return $false
    }
    return $true
}

# ── Configuración ────────────────────────────────────────────────────────────
$env = Leer-Env -Ruta $RutaDelEnv

$script:AdminUser = $env['KEYCLOAK_ADMIN_USER']
$script:AdminPassword = $env['KEYCLOAK_ADMIN_PASSWORD']
if ([string]::IsNullOrWhiteSpace($env['KEYCLOAK_URL'])) {
    $puerto = if ([string]::IsNullOrWhiteSpace($env['KEYCLOAK_PORT'])) { '8080' } else { $env['KEYCLOAK_PORT'] }
    $script:UrlKeycloak = "http://localhost:$puerto"
}
else {
    $script:UrlKeycloak = $env['KEYCLOAK_URL'].TrimEnd('/')
}
if (-not [string]::IsNullOrWhiteSpace($env['KEYCLOAK_REALM'])) {
    $script:Realm = $env['KEYCLOAK_REALM']
}

if ([string]::IsNullOrWhiteSpace($script:AdminUser) -or [string]::IsNullOrWhiteSpace($script:AdminPassword)) {
    Write-Host 'ERROR: defina KEYCLOAK_ADMIN_USER y KEYCLOAK_ADMIN_PASSWORD en .env para verificar el aprovisionamiento.'
    exit 2
}

try {
    Write-Host "Verificando el realm '$script:Realm' en $script:UrlKeycloak (sin imprimir secretos)."
    $script:Token = Obtener-TokenDeAdministrador

    # ── Mappers del portal ───────────────────────────────────────────────────
    $portal = Obtener-Cliente -ClientId 'ascenso-web'
    if ($null -eq $portal) {
        Agregar-Faltante 'cliente ascenso-web'
    }
    else {
        $mappersDelPortal = Invoke-AdminApi -Metodo 'Get' -Ruta "/clients/$($portal.id)/protocol-mappers/models"
        Comprobar-Mapper -Descripcion 'ascenso-web' -Mappers $mappersDelPortal -Nombre 'programas' `
            -TipoDeJson 'String' -ValorMultivaluado 'true'
        Comprobar-Mapper -Descripcion 'ascenso-web' -Mappers $mappersDelPortal -Nombre 'es_jefatura_del_comite' `
            -TipoDeJson 'boolean' -ValorMultivaluado 'false'
    }

    # ── Usuarios demo ────────────────────────────────────────────────────────
    # El realm usa registrationEmailAsUsername (HU-73): el usuario que se escribe en Keycloak es el
    # correo. La etiqueta `coordinador.demo` es el nombre corto con el que se documenta la cuenta.
    $usuariosDemo = @(
        @{ Etiqueta = 'coordinador.demo'; Usuario = 'coordinador.demo@ascenso.test'; Roles = @('Coordinador'); TieneOtp = $true },
        @{ Etiqueta = 'evaluador1.demo'; Usuario = 'evaluador1.demo@ascenso.test'; Roles = @('MiembroDelComite'); TieneOtp = $true },
        @{ Etiqueta = 'evaluador2.demo'; Usuario = 'evaluador2.demo@ascenso.test'; Roles = @('MiembroDelComite'); TieneOtp = $true },
        @{ Etiqueta = 'postulante.demo'; Usuario = 'postulante.demo@ascenso.test'; Roles = @('Postulante'); TieneOtp = $false }
    )

    foreach ($esperado in $usuariosDemo) {
        $usuario = Obtener-Usuario -NombreDeUsuario $esperado.Usuario
        if ($null -eq $usuario) {
            Agregar-Faltante "usuario $($esperado.Etiqueta) ($($esperado.Usuario))"
            continue
        }
        if (-not $usuario.enabled) { Agregar-Faltante "usuario $($esperado.Etiqueta) habilitado" }
        if (-not $usuario.emailVerified) { Agregar-Faltante "correo verificado de $($esperado.Etiqueta)" }
        Comprobar-RolesDeUsuario -NombreDeUsuario $esperado.Etiqueta -Usuario $usuario -RolesEsperados $esperado.Roles

        if ($esperado.TieneOtp -and (@($usuario.requiredActions) -notcontains 'CONFIGURE_TOTP')) {
            # Tras el primer inicio de sesión el enrolamiento consume CONFIGURE_TOTP; en ese caso la
            # cuenta ya tiene su segundo factor y el aprovisionamiento sigue siendo válido.
            $credenciales = Invoke-AdminApi -Metodo 'Get' -Ruta "/users/$($usuario.id)/credentials"
            if (@($credenciales | Where-Object { $_.type -eq 'otp' }).Count -eq 0) {
                Agregar-Faltante "segundo factor de $($esperado.Etiqueta) (CONFIGURE_TOTP o credencial OTP)"
            }
        }
    }

    $coordinador = Obtener-Usuario -NombreDeUsuario 'coordinador.demo@ascenso.test'
    if ($null -ne $coordinador) {
        if (Comprobar-Atributo -NombreDeUsuario 'coordinador.demo' -Usuario $coordinador -Atributo 'programas') {
            foreach ($programa in @($coordinador.attributes.programas)) {
                $guid = [guid]::Empty
                if (-not [guid]::TryParse([string]$programa, [ref]$guid)) {
                    Agregar-Faltante "atributo 'programas' de coordinador.demo con UUID válido"
                }
            }
        }
        if (Comprobar-Atributo -NombreDeUsuario 'coordinador.demo' -Usuario $coordinador -Atributo 'es_jefatura_del_comite') {
            $valores = @($coordinador.attributes.es_jefatura_del_comite) | ForEach-Object { ([string]$_).ToLowerInvariant() }
            if ($valores -notcontains 'true') {
                Agregar-Faltante "atributo 'es_jefatura_del_comite' de coordinador.demo en true"
            }
        }
    }

    foreach ($evaluador in @('evaluador1.demo@ascenso.test', 'evaluador2.demo@ascenso.test')) {
        $usuario = Obtener-Usuario -NombreDeUsuario $evaluador
        if ($null -ne $usuario) {
            Comprobar-Atributo -NombreDeUsuario $evaluador -Usuario $usuario -Atributo 'tipoDeMiembro' | Out-Null
        }
    }

    # ── Clientes de servicio ─────────────────────────────────────────────────
    $clientesDeServicio = @(
        @{ ClientId = 'postulaciones-convenios'; Rol = 'Integracion'; Audiencia = 'programas-api' },
        @{ ClientId = 'postulaciones-ranking'; Rol = 'ServicioInterno'; Audiencia = 'evaluacion-api' },
        @{ ClientId = 'evaluacion-programas'; Rol = 'Integracion'; Audiencia = 'programas-api' },
        @{ ClientId = 'evaluacion-postulaciones'; Rol = 'ServicioInterno'; Audiencia = 'postulaciones-api' },
        @{ ClientId = 'programas-evaluacion'; Rol = 'Integracion'; Audiencia = 'evaluacion-api' },
        @{ ClientId = 'gestion-becas-programas'; Rol = 'Integracion'; Audiencia = 'programas-api' }
    )

    foreach ($esperado in $clientesDeServicio) {
        $cliente = Obtener-Cliente -ClientId $esperado.ClientId
        if ($null -eq $cliente) {
            Agregar-Faltante "cliente de servicio $($esperado.ClientId)"
            continue
        }
        if (-not $cliente.enabled) { Agregar-Faltante "cliente $($esperado.ClientId) habilitado" }
        if ($cliente.publicClient) { Agregar-Faltante "cliente $($esperado.ClientId) confidencial" }
        if (-not $cliente.serviceAccountsEnabled) { Agregar-Faltante "cuenta de servicio de $($esperado.ClientId)" }
        if ($cliente.standardFlowEnabled) { Agregar-Faltante "cliente $($esperado.ClientId) sin flujo de navegador" }
        if ($cliente.directAccessGrantsEnabled) { Agregar-Faltante "cliente $($esperado.ClientId) sin concesión directa" }

        $mappers = Invoke-AdminApi -Metodo 'Get' -Ruta "/clients/$($cliente.id)/protocol-mappers/models"
        $audiencia = @($mappers) | Where-Object {
            $_.protocolMapper -eq 'oidc-audience-mapper' -and
            (Valor-DeConfiguracion $_.config 'included.custom.audience') -eq $esperado.Audiencia -and
            (Valor-DeConfiguracion $_.config 'access.token.claim') -eq 'true'
        } | Select-Object -First 1
        if ($null -eq $audiencia) {
            Agregar-Faltante "audiencia '$($esperado.Audiencia)' de $($esperado.ClientId)"
        }

        $cuenta = Invoke-AdminApi -Metodo 'Get' -Ruta "/clients/$($cliente.id)/service-account-user" -PermitirNoEncontrado
        if ($null -eq $cuenta) {
            Agregar-Faltante "cuenta de servicio habilitada de $($esperado.ClientId)"
        }
        else {
            $roles = Invoke-AdminApi -Metodo 'Get' -Ruta "/users/$($cuenta.id)/role-mappings/realm"
            if (@($roles | Where-Object { $_.name -eq $esperado.Rol }).Count -eq 0) {
                Agregar-Faltante "rol '$($esperado.Rol)' de $($esperado.ClientId)"
            }
        }
    }
}
catch {
    Write-Host "ERROR: no se pudo verificar el aprovisionamiento: $($_.Exception.Message)"
    exit 2
}

if ($script:Faltantes.Count -gt 0) {
    Write-Host "Aprovisionamiento incompleto: $($script:Faltantes.Count) elemento(s) faltante(s)."
    exit 1
}

Write-Host 'Aprovisionamiento completo: no falta ningún elemento.'
exit 0
