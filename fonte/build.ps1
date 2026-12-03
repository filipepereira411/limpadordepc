# Compila LimpadorPC.cs num executável nativo do Windows (sem dependências externas).
# Uso: powershell -ExecutionPolicy Bypass -File .\fonte\build.ps1
# O .exe é escrito na raiz do projeto, ao lado do HTML.

$ErrorActionPreference = 'Stop'

$fonte = Split-Path -Parent $MyInvocation.MyCommand.Path
$projeto = Split-Path -Parent $fonte

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) {
    throw 'csc.exe nao encontrado (precisa do .NET Framework 4.x, incluido no Windows).'
}

$saida = Join-Path $projeto 'LimpadorPC.exe'

& $csc /nologo /target:winexe /optimize+ /codepage:65001 `
    "/out:$saida" `
    "/win32manifest:$(Join-Path $fonte 'app.manifest')" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    (Join-Path $fonte 'LimpadorPC.cs')

if ($LASTEXITCODE -ne 0) { throw "Compilacao falhou (codigo $LASTEXITCODE)." }

$info = Get-Item $saida
"OK: $($info.FullName)  ($([math]::Round($info.Length / 1kb, 1)) KB)"
