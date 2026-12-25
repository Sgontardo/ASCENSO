[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$RutaDelEnv = "$PSScriptRoot/../../.env",
    [string]$RutaClaves,
    [switch]$OmitirKeycloak,
    [switch]$OmitirAreas45,
    [switch]$SoloVerificar
)
$ErrorActionPreference = 'Stop'
$rutaEnv = [IO.Path]::GetFullPath($RutaDelEnv)
$rutaClavesFinal = if ([string]::IsNullOrWhiteSpace($RutaClaves)) { $null } else { [IO.Path]::GetFullPath($RutaClaves) }

$keycloak = Join-Path $PSScriptRoot '..\keycloak'
$sembrarAreas67 = Join-Path $PSScriptRoot 'sembrar-areas6-7-demo.ps1'
$sembrarAreas123 = Join-Path $PSScriptRoot 'sembrar-areas1-2-3-demo.ps1'
$sembrarAreas45 = Join-Path $PSScriptRoot 'sembrar-areas4-5-demo.ps1'
$verificarAreas123 = Join-Path $PSScriptRoot 'verificaciones\verificar-areas1-2-3-demo.ps1'
$verificarAreas45 = Join-Path $PSScriptRoot 'verificaciones\verificar-areas4-5-demo.ps1'
$verificarAreas67 = Join-Path $PSScriptRoot 'verificaciones\verificar-areas6-7-demo.ps1'

$pasos = @()
if (!$SoloVerificar) {
    if (!$OmitirKeycloak) {
        $pasos += @{
            Descripcion = 'Aprovisionar Keycloak demo (realm, clientes y usuarios)'
            Script = (Join-Path $keycloak 'aprovisionar-demo.ps1')
            Parametros = @{ RutaDelEnv = $rutaEnv }
        }
    }
    $pasos += @{
        Descripcion = 'Sembrar usuarios demo del Área 7 en ascenso_identidad'
        Script = (Join-Path $keycloak 'sembrar-area7-demo.ps1')
        Parametros = @{ RutaDelEnv = $rutaEnv }
    }
    $pasos += @{
        Descripcion = 'Asegurar calendario académico del Área 7 (periodo Actual y Futuro)'
        Script = $sembrarAreas67
        Parametros = @{ DemoLocal = $true; SoloCalendario = $true; RutaDelEnv = $rutaEnv }
    }
    $pasos += @{
        Descripcion = 'Sembrar Áreas 1, 2 y 3'
        Script = $sembrarAreas123
        Parametros = @{ DemoLocal = $true; RutaDelEnv = $rutaEnv }
    }
    if (!$OmitirAreas45) {
        $parametros45 = @{ DemoLocal = $true; RutaDelEnv = $rutaEnv }
        if ($rutaClavesFinal) { $parametros45['RutaClaves'] = $rutaClavesFinal }
        $pasos += @{
            Descripcion = 'Sembrar Áreas 4 y 5'
            Script = $sembrarAreas45
            Parametros = $parametros45
        }
    }
    $pasos += @{
        Descripcion = 'Sembrar Áreas 6 y 7 (Comunicaciones y Reportería)'
        Script = $sembrarAreas67
        Parametros = @{ DemoLocal = $true; RutaDelEnv = $rutaEnv }
    }
}

$pasos += @{
    Descripcion = 'Verificar Áreas 1, 2 y 3'
    Script = $verificarAreas123
    Parametros = @{ RutaDelEnv = $rutaEnv }
}
if (!$OmitirAreas45) {
    $parametrosVerificar45 = @{ RutaDelEnv = $rutaEnv }
    if ($rutaClavesFinal) { $parametrosVerificar45['RutaClaves'] = $rutaClavesFinal }
    $pasos += @{
        Descripcion = 'Verificar Áreas 4 y 5'
        Script = $verificarAreas45
        Parametros = $parametrosVerificar45
    }
}
$pasos += @{
    Descripcion = 'Verificar Áreas 6 y 7'
    Script = $verificarAreas67
    Parametros = @{ RutaDelEnv = $rutaEnv }
}

$total = $pasos.Count
for ($i = 0; $i -lt $total; $i++) {
    $paso = $pasos[$i]
    $etiqueta = "[$($i + 1)/$total] $($paso.Descripcion)"
    if (-not $PSCmdlet.ShouldProcess($paso.Script, $etiqueta)) { continue }
    Write-Host "==> $etiqueta"
    $script = $paso.Script
    $parametros = $paso.Parametros
    $global:LASTEXITCODE = 0
    & $script @parametros
    if ($LASTEXITCODE -ne 0) {
        throw "Falló el paso $etiqueta con código de salida $LASTEXITCODE."
    }
}
