[CmdletBinding()]
param([string]$Destino = "$PSScriptRoot/../../out/documentos-prueba-area1")
$ErrorActionPreference = 'Stop'
$Destino = [IO.Path]::GetFullPath($Destino)
[IO.Directory]::CreateDirectory($Destino) | Out-Null
function Crear-Pdf([string]$Nombre, [string]$Mensaje) {
    $ascii = [Text.Encoding]::ASCII
    $stream = "BT /F1 18 Tf 50 740 Td ($Mensaje) Tj ET"
    $objetos = @(
        '<< /Type /Catalog /Pages 2 0 R >>',
        '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
        '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>',
        '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
        "<< /Length $($ascii.GetByteCount($stream)) >>`nstream`n$stream`nendstream"
    )
    $pdf = "%PDF-1.4`n"
    $offsets = @()
    for ($i = 0; $i -lt $objetos.Length; $i++) {
        $offsets += $ascii.GetByteCount($pdf)
        $pdf += "$($i + 1) 0 obj`n$($objetos[$i])`nendobj`n"
    }
    $xref = $ascii.GetByteCount($pdf)
    $pdf += "xref`n0 6`n0000000000 65535 f `n"
    foreach ($offset in $offsets) { $pdf += ("{0:D10} 00000 n `n" -f $offset) }
    $pdf += "trailer`n<< /Size 6 /Root 1 0 R >>`nstartxref`n$xref`n%%EOF`n"
    [IO.File]::WriteAllBytes((Join-Path $Destino $Nombre), $ascii.GetBytes($pdf))
}
Crear-Pdf 'constancia-v1.pdf' 'FICTICIO - CONSTANCIA V1'
Crear-Pdf 'constancia-v2.pdf' 'FICTICIO - CONSTANCIA CORREGIDA V2'
Crear-Pdf 'identificacion.pdf' 'FICTICIO - IDENTIFICACION'
Crear-Pdf 'referencia.pdf' 'FICTICIO - REFERENCIA'
Crear-Pdf 'compromiso-firmado.pdf' 'FICTICIO - COMPROMISO DE PRUEBA'
Crear-Pdf 'reporte-academico.pdf' 'FICTICIO - REPORTE ACADEMICO'
# Windows: generar imágenes de prueba válidas y pequeñas, sin datos personales.
Add-Type -AssemblyName System.Drawing
$bmp = [System.Drawing.Bitmap]::new(24,24)
try {
    $graficos = [System.Drawing.Graphics]::FromImage($bmp)
    try { $graficos.Clear([System.Drawing.Color]::SteelBlue) } finally { $graficos.Dispose() }
    $bmp.Save((Join-Path $Destino 'imagen.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Save((Join-Path $Destino 'imagen.jpg'), [System.Drawing.Imaging.ImageFormat]::Jpeg)
} finally { $bmp.Dispose() }
[IO.File]::WriteAllText((Join-Path $Destino 'formato-no-permitido.txt'), 'Documento ficticio de validación negativa.')
$grande = New-Object byte[] (6 * 1024 * 1024)
$original = [IO.File]::ReadAllBytes((Join-Path $Destino 'constancia-v1.pdf'))
[Array]::Copy($original, $grande, $original.Length)
[IO.File]::WriteAllBytes((Join-Path $Destino 'mayor-de-5MB.pdf'), $grande)
Write-Host "Archivos ficticios preparados en $Destino"
Get-ChildItem -LiteralPath $Destino | Select-Object Name,Length
