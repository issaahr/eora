# O Windows PowerShell encaminha a execução para o runtime com suporte a PEM.
if ($PSVersionTable.PSVersion -lt [Version]'7.4') {
    $pwsh = Get-Command pwsh.exe -ErrorAction SilentlyContinue
    if (-not $pwsh) {
        $installedPwsh = Join-Path $env:ProgramFiles 'PowerShell/7/pwsh.exe'
        if (Test-Path -LiteralPath $installedPwsh) {
            $pwsh = Get-Command -Name $installedPwsh
        }
    }
    if (-not $pwsh) {
        throw 'Instale PowerShell 7.4 ou posterior (winget install --id Microsoft.PowerShell --exact) e execute novamente este script.'
    }
    $runtimeVersion = & $pwsh.Source -NoProfile -Command '$PSVersionTable.PSVersion.ToString()'
    if ($LASTEXITCODE -ne 0 -or [Version]$runtimeVersion -lt [Version]'7.4') {
        throw 'Atualize o PowerShell para a versao 7.4 ou posterior e execute novamente este script.'
    }
    & $pwsh.Source -NoProfile -File $PSCommandPath
    if ($LASTEXITCODE -ne 0) {
        throw 'A configuracao do certificado falhou no PowerShell 7. Confira a mensagem anterior.'
    }
    return
}

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$volume = 'eora_private-tls:/certs'
$nodeArgs = @('run', '--rm', '--network', 'none', '-v', $volume, 'node:22-alpine', 'node', '-e')
$publicPem = docker @nodeArgs "const fs=require('fs'); if(fs.existsSync('/certs/localhost.crt')) process.stdout.write(fs.readFileSync('/certs/localhost.crt'))"
if (-not $publicPem) {
    $key = [Security.Cryptography.RSA]::Create(3072)
    try {
        $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new(
            'CN=localhost', $key, 'SHA256', [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $san = [Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
        $san.AddDnsName('localhost')
        $request.CertificateExtensions.Add($san.Build())
        $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false, $false, 0, $true))
        $usage = [Security.Cryptography.OidCollection]::new()
        $null = $usage.Add([Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.1'))
        $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($usage, $true))
        $now = [DateTimeOffset]::UtcNow
        $cert = $request.CreateSelfSigned($now.AddMinutes(-5), $now.AddDays(365))
        try {
            $publicPem = $cert.ExportCertificatePem()
            $payload = @{ cert = $publicPem; key = $key.ExportPkcs8PrivateKeyPem() } | ConvertTo-Json -Compress
            $write = @'
const fs = require('node:fs');
const {cert, key} = JSON.parse(fs.readFileSync(0, 'utf8'));
fs.writeFileSync('/certs/localhost.key', key, {mode: 0o600, flag: 'wx'});
fs.writeFileSync('/certs/localhost.crt', cert, {mode: 0o644, flag: 'wx'});
'@
            $payload | docker run --rm -i --network none -v $volume node:22-alpine node -e $write
        } finally {
            $cert.Dispose()
        }
    } finally {
        $key.Dispose()
    }
}

# Confia apenas no certificado público do servidor local, no perfil Windows do titular.
$leaf = [Security.Cryptography.X509Certificates.X509Certificate2]::CreateFromPem(($publicPem -join "`n"))
if ($leaf.GetNameInfo('DnsName', $false) -ne 'localhost' -or
    $leaf.Extensions['2.5.29.19'].CertificateAuthority -ne $false -or
    $leaf.NotAfter -le [DateTime]::Now) {
    throw 'Certificado de localhost inválido ou expirado.'
}
$store = [Security.Cryptography.X509Certificates.X509Store]::new('Root', 'CurrentUser')
try {
    $store.Open('ReadWrite')
    $store.Add($leaf)
} finally {
    $store.Close()
}
Write-Output "Certificado local válido até $($leaf.NotAfter.ToString('yyyy-MM-dd'))."
