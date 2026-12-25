[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$RutaDelEnv = "$PSScriptRoot/../../.env",
    [switch]$Aislado,
    [switch]$DemoLocal,
    [switch]$SoloCalendario,
    [switch]$Verificar
)
$ErrorActionPreference = 'Stop'
$proyecto = "$PSScriptRoot/herramientas/Ascenso.Demo.Areas67"
if (!$Aislado -and !$DemoLocal) { throw 'Indique -Aislado o confirme el entorno con -DemoLocal' }
if (!$PSCmdlet.ShouldProcess($proyecto, 'Ejecutar herramienta de demo de áreas 6 y 7')) { return }
if ($Aislado) {
    dotnet run --project $proyecto -- aislado
}
else {
    if ($Verificar) { $modo = 'verificar' }
    elseif ($SoloCalendario) { $modo = 'calendario' }
    else { $modo = 'sembrar' }
    dotnet run --project $proyecto -- $modo ([IO.Path]::GetFullPath($RutaDelEnv))
}
if ($LASTEXITCODE) { throw 'No se pudo completar la demo de áreas 6 y 7.' }
