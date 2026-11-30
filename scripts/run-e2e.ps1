param([string]$Project = ('poc-rf-e2e-' + (Get-Date -Format 'yyyyMMddHHmmss')))
# Windows PowerShell 5.1 represents native stderr as NativeCommandError.
# Docker writes normal progress there. Check native exit codes explicitly.
$ErrorActionPreference = 'Continue'
$PSNativeCommandUseErrorActionPreference = $false
Set-Location (Split-Path -Parent $PSScriptRoot) -ErrorAction Stop
$evidence = 'docs/e2e/evidence'
New-Item -ItemType Directory -Force $evidence -ErrorAction Stop | Out-Null
Write-Host '[1/6] Comprobando Docker...'
docker info 2>&1 | ForEach-Object { "$_" } | Tee-Object "$evidence/docker-info.log"
if ($LASTEXITCODE -ne 0) { throw 'No se puede acceder al motor Docker.' }
Write-Host '[2/6] Validando Docker Compose...'
docker compose version
if ($LASTEXITCODE -ne 0) { throw 'Docker Compose no esta disponible.' }
docker compose -p $Project --profile test config --quiet
if ($LASTEXITCODE -ne 0) { throw 'Configuracion Compose invalida.' }
Write-Host '[3/6] Construyendo y ejecutando la suite original...'
docker compose --progress plain -p $Project --profile test run --build --rm tests 2>&1 | ForEach-Object { "$_" } | Tee-Object "$evidence/baseline-tests.log"
$baselineExit = $LASTEXITCODE
if ($baselineExit -ne 0) { throw "La suite original fallo o no pudo ejecutarse. Revisar baseline-tests.log. Codigo: $baselineExit" }
Write-Host '[4/6] Construyendo e iniciando la API...'
docker compose --progress plain -p $Project up --build -d api 2>&1 | ForEach-Object { "$_" } | Tee-Object "$evidence/api-build.log"
if ($LASTEXITCODE -ne 0) { throw 'No se pudo iniciar la API; revisar api-build.log y disponibilidad del puerto 8080.' }
Write-Host '[5/6] Ejecutando E2E y recogiendo SQLite...'
python -u scripts/e2e_evidence.py --project $Project 2>&1 | ForEach-Object { "$_" } | Tee-Object "$evidence/e2e-console.log"
$e2eExit = $LASTEXITCODE
docker compose -p $Project logs --no-color api 2>&1 | ForEach-Object { "$_" } | Tee-Object "$evidence/api-runtime.log" | Out-Null
docker compose -p $Project ps -a 2>&1 | ForEach-Object { "$_" } | Tee-Object "$evidence/containers.log"
Write-Host '[6/6] Generando informe...'
python scripts/e2e_report.py
if ($LASTEXITCODE -ne 0) { throw 'No se pudo generar el informe.' }
Write-Host "Proyecto conservado: $Project. Volumen conservado."
Write-Host 'Informe: docs/e2e/RESULTADOS.md. Un codigo 1 de E2E puede indicar fallos de negocio; revisar el informe.'
exit $e2eExit
