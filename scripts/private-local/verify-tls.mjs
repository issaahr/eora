import assert from 'node:assert/strict';
import { createPrivateKey, createPublicKey, X509Certificate } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

const directory = process.argv[2] ?? '/tls';
const caPath = process.argv[3] ?? '/ca.pem';

try {
  const certificate = new X509Certificate(readFileSync(join(directory, 'localhost.crt')));
  const key = createPrivateKey(readFileSync(join(directory, 'localhost.key')));
  const ca = new X509Certificate(readFileSync(caPath));
  const now = Date.now();
  for (const item of [certificate, ca]) {
    assert.ok(Date.parse(item.validFrom) <= now && now < Date.parse(item.validTo), 'Certificado fora da validade.');
  }
  assert.ok(!certificate.ca && ca.ca, 'Cadeia de certificados inválida.');
  assert.equal(certificate.checkHost('localhost', { subject: 'never' }), 'localhost', 'SAN de localhost ausente.');
  assert.ok(certificate.checkIssued(ca) && certificate.verify(ca.publicKey), 'Certificado emitido por outra CA.');
  const publicKey = (value) => value.export({ type: 'spki', format: 'der' });
  assert.deepEqual(publicKey(certificate.publicKey), publicKey(createPublicKey(key)), 'Chave e certificado não correspondem.');
  const remainingDays = Math.floor((Date.parse(certificate.validTo) - now) / 86_400_000);
  console.log(`TLS local válido por mais ${remainingDays} dias; certificado, chave e CA conferidos.`);
  if (remainingDays < 30) console.warn('Renove em breve com make tls-renew e aplique com make private.');
} catch (error) {
  // Nunca inclua o conteúdo dos arquivos PEM na saída de diagnóstico.
  console.error(`TLS local inválido: ${error.message.split('\n')[0]}`);
  console.error('Confira o mkcert do usuário atual; execute make tls-renew e depois make private.');
  process.exitCode = 1;
}
