# Gera o FotoPrint.exe (um arquivo so, nao precisa instalar .NET) na pasta "dist".
# Uso:  powershell -ExecutionPolicy Bypass -File publicar.ps1
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

Write-Host "1/2  Rodando os testes..." -ForegroundColor Cyan
dotnet test --nologo -v q
if ($LASTEXITCODE -ne 0) { Write-Host "Testes falharam. Nada foi publicado." -ForegroundColor Red; exit 1 }

Write-Host "2/2  Gerando o FotoPrint.exe..." -ForegroundColor Cyan
dotnet publish src/FotoPrint.App -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -o dist --nologo -v q
if ($LASTEXITCODE -ne 0) { Write-Host "Erro ao gerar o .exe." -ForegroundColor Red; exit 1 }

$exe = Get-Item "dist\FotoPrint.exe"
# O instalador e o mesmo programa com outro nome: aberto como "FotoPrint-Instalar.exe", mostra a tela de instalacao.
Copy-Item $exe.FullName "dist\FotoPrint-Instalar.exe" -Force
Write-Host ""
Write-Host ("Pronto: {0}  ({1:N0} MB)" -f $exe.FullName, ($exe.Length / 1MB)) -ForegroundColor Green
Write-Host "Instalador: dist\FotoPrint-Instalar.exe (instala no PC, com atalhos e desinstalador)."
Write-Host "Ou copie o FotoPrint.exe solto para os PCs da loja (ex.: C:\FotoPrint\FotoPrint.exe)."
