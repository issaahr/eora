# Compatibilidade com o comando antigo; o fluxo compartilhado fica no Makefile.
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '../..')
try {
    & make tls-local
    if ($LASTEXITCODE -ne 0) {
        throw 'Falha ao preparar o TLS local. Confira a saída do make tls-local.'
    }
} finally {
    Pop-Location
}
