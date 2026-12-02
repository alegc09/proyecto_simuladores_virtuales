# Genera los audios de Axo (voz sintetica de Windows) a partir del guion.
# Uso:  powershell -ExecutionPolicy Bypass -File Herramientas\GenerarVocesAxo.ps1 [-Todo]
# Lee:  Assets\VecindarioVR\Resources\Axo\guion.json
# Crea: Assets\VecindarioVR\Resources\Axo\Voces\<id>.wav  (solo las lineas nuevas o modificadas)
param([switch]$Todo)

$ErrorActionPreference = 'Stop'
$raiz   = Split-Path -Parent $PSScriptRoot
$guion  = Join-Path $raiz 'Assets\VecindarioVR\Resources\Axo\guion.json'
$salida = Join-Path $raiz 'Assets\VecindarioVR\Resources\Axo\Voces'
$hashes = Join-Path $salida 'hashes.txt'   # .txt: Unity lo importa como texto, inofensivo

Add-Type -AssemblyName System.Speech
$datos = Get-Content -Raw -Encoding UTF8 $guion | ConvertFrom-Json

# --- Reunir todas las lineas con su id (mismo esquema que GuionAxo.cs) ---
$lineas = [ordered]@{}
foreach ($e in $datos.estaciones) {
    $n = $e.numero
    foreach ($tipo in @('llamado', 'intro', 'pistas', 'exito')) {
        $lista = $e.$tipo
        if ($null -eq $lista) { continue }
        $prefijo = if ($tipo -eq 'pistas') { 'pista' } else { $tipo }
        for ($k = 0; $k -lt $lista.Count; $k++) { $lineas["e${n}_${prefijo}_$k"] = $lista[$k] }
    }
}
for ($k = 0; $k -lt $datos.consejos.Count; $k++) { $lineas["consejo_$k"] = $datos.consejos[$k] }
foreach ($g in $datos.generales) { $lineas[$g.id] = $g.texto }

New-Item -ItemType Directory -Force $salida | Out-Null

# --- Hashes previos para no regenerar lo que no cambio ---
$previos = @{}
if ((Test-Path $hashes) -and -not $Todo) {
    foreach ($l in Get-Content -Encoding UTF8 $hashes) {
        $p = $l -split '\|', 2
        if ($p.Count -eq 2) { $previos[$p[0]] = $p[1] }
    }
}

$sintetizador = New-Object System.Speech.Synthesis.SpeechSynthesizer
$voz = $datos.voz
$disponibles = $sintetizador.GetInstalledVoices() | ForEach-Object { $_.VoiceInfo.Name }
if ($disponibles -notcontains $voz) {
    $alterna = $disponibles | Where-Object { $_ -match 'Sabina|Helena|Spanish|Espa' } | Select-Object -First 1
    Write-Warning "La voz '$voz' no esta instalada. Se usara: $alterna"
    $voz = $alterna
}
$sintetizador.SelectVoice($voz)
$sintetizador.Rate = [int]$datos.velocidad
$formato = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(22050, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)

$md5 = [System.Security.Cryptography.MD5]::Create()
$nuevos = @{}
$generadas = 0
foreach ($id in $lineas.Keys) {
    $texto = [string]$lineas[$id]
    $bytes = [System.Text.Encoding]::UTF8.GetBytes("$voz|$($datos.velocidad)|$texto")
    $h = [BitConverter]::ToString($md5.ComputeHash($bytes)).Replace('-', '')
    $nuevos[$id] = $h
    $wav = Join-Path $salida "$id.wav"
    if ((Test-Path $wav) -and $previos[$id] -eq $h) { continue }

    $sintetizador.SetOutputToWaveFile($wav, $formato)
    $sintetizador.Speak($texto)
    $sintetizador.SetOutputToNull()
    $generadas++
    Write-Host "  + $id"
}
$sintetizador.Dispose()

# --- Borrar audios de lineas que ya no existen en el guion ---
$borradas = 0
foreach ($f in Get-ChildItem $salida -Filter *.wav) {
    $id = [IO.Path]::GetFileNameWithoutExtension($f.Name)
    if (-not $nuevos.ContainsKey($id)) {
        Remove-Item $f.FullName
        if (Test-Path "$($f.FullName).meta") { Remove-Item "$($f.FullName).meta" }
        $borradas++
    }
}

$nuevos.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name)|$($_.Value)" } |
    Set-Content -Encoding UTF8 $hashes

Write-Host "Voz: $voz  |  Lineas: $($lineas.Count)  |  Generadas: $generadas  |  Borradas: $borradas"
