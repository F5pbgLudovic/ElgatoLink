# Installe la configuration d'exemple (ou restaure la sauvegarde) dans %APPDATA%\ElgatoLink.
# Fermez ElgatoLink avant (clic droit sur l'icône > Quitter). Votre ancienne config.json est gardée en config.json.avant-exemple.
$dst = Join-Path $env:APPDATA 'ElgatoLink'
if (Get-Process ElgatoLink -ErrorAction SilentlyContinue) { Write-Host 'Fermez ElgatoLink d''abord.'; exit 1 }
New-Item -ItemType Directory -Force $dst, "$dst\images" | Out-Null
if (Test-Path "$dst\config.json") { Copy-Item "$dst\config.json" "$dst\config.json.avant-exemple" -Force }
Copy-Item "$PSScriptRoot\config.json" "$dst\config.json" -Force
Copy-Item "$PSScriptRoot\images\*" "$dst\images" -Force
Write-Host 'Configuration d''exemple installée. Relancez ElgatoLink (puis Réglages OBS... pour le mot de passe, et la touche Météo pour votre position).'
