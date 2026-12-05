import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { join } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

const privateLocal = process.argv[2] === '--private-local';
const project = privateLocal ? 'eora' : process.env.EORA_H11_PROJECT;
if (!privateLocal) assert.match(project, /^eora-hem11-[a-f0-9]{32}$/, 'Use o projeto descartável criado pelo roteiro.');
const composeArgs = privateLocal ? ['compose', '-p', project, '-f', 'docker-compose.yml', '-f', 'docker-compose.private.yml'] :
  ['compose', '--env-file', join(process.env.EORA_H11_ENV_DIR, 'frontend', '.env'),
    '-p', project, '-f', 'scripts/hem11-local/compose.yml'];
const proxyService = privateLocal ? 'frontend' : 'proxy';
const apiService = privateLocal ? 'backend' : 'api';
const startedAt = new Date().toISOString();

function docker(args, input) {
  const result = spawnSync('docker', args, { encoding: 'utf8', input, timeout: 30_000 });
  assert.equal(result.status, 0, 'Falhou uma operação Docker do ambiente fictício.');
  return result.stdout.trim();
}

function compose(args, input) {
  return docker([...composeArgs, ...args], input);
}

function portBindings(service) {
  const container = compose(['ps', '-q', service]);
  assert.ok(container, 'Serviço local indisponível.');
  return JSON.parse(docker(['inspect', '--format', '{{json .HostConfig.PortBindings}}', container]));
}

const endpoint = compose(['port', proxyService, '8443']);
assert.match(endpoint, /^127\.0\.0\.1:\d+$/, 'O proxy deve publicar HTTPS em loopback.');
const base = 'https://localhost:' + endpoint.split(':')[1];
const proxyBindings = portBindings(proxyService);
assert.deepEqual(Object.keys(proxyBindings), ['8443/tcp']);
assert.deepEqual(proxyBindings['8443/tcp'].map(({ HostIp }) => HostIp), ['127.0.0.1']);
for (const service of [apiService, 'postgres']) {
  assert.deepEqual(portBindings(service) ?? {}, {}, 'Somente o proxy pode publicar uma porta.');
}

async function request(path, { method = 'GET', headers, body } = {}) {
  return fetch(base + path, {
    method,
    headers: body === undefined ? headers : { ...headers, 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
    redirect: 'error',
    signal: AbortSignal.timeout(10_000),
  });
}

async function expectStatus(response, status, label) {
  assert.equal(response.status, status, label);
  if (status === 204) return undefined;
  return response.json();
}

async function createSession(username, password) {
  const cookies = new Map();
  const scrub = [username, password];
  async function send(path, options = {}) {
    assert.ok(path.startsWith('/api/'));
    const cookie = Array.from(cookies, ([key, value]) => key + '=' + value).join('; ');
    const response = await request(path, { ...options, headers: { ...options.headers, Cookie: cookie } });
    for (const value of response.headers.getSetCookie()) {
      const [pair] = value.split(';');
      const equals = pair.indexOf('=');
      cookies.set(pair.slice(0, equals), pair.slice(equals + 1));
      if (pair.startsWith('eora.session=') && pair.length > 'eora.session='.length) {
        assert.ok(/;\s*Secure(?:;|$)/i.test(value) && /;\s*HttpOnly(?:;|$)/i.test(value), 'Cookie inseguro.');
      }
      if (pair.length > equals + 1) scrub.push(pair.slice(equals + 1));
    }
    return response;
  }
  async function mutate(path, method, body, extraHeaders = {}) {
    const token = await expectStatus(await send('/api/session/csrf'), 200, 'Token CSRF');
    assert.ok(token.token);
    scrub.push(token.token);
    return send(path, { method, body, headers: { ...extraHeaders, 'X-CSRF-Token': token.token } });
  }
  await expectStatus(await mutate('/api/session/login', 'POST', { username, password }), 200, 'Login fictício');
  return { send, mutate, cookies, scrub };
}

// O proxy já tem certificado quando o Compose libera o teste. A API ainda pode estar iniciando.
let health = await request('/health');
for (let retry = 0; health.status === 502 && retry < 30; retry++) {
  await health.body?.cancel();
  await delay(1_000);
  health = await request('/health');
}
assert.equal(health.status, 200, 'Saúde da API e do banco pelo proxy HTTPS.');
const home = await request('/history');
assert.equal(home.status, 200, 'A rota da interface deve servir o aplicativo.');
assert.ok((await home.text()).includes('id="root"'));
const unauthenticated = await request('/api/account');
await expectStatus(unauthenticated, 401, 'API sem sessão');
assert.ok(unauthenticated.headers.get('cache-control')?.includes('no-store'));
const swagger = await request('/swagger/v1/swagger.json');
assert.ok(swagger.headers.get('content-type')?.startsWith('text/html'), 'Swagger deve ficar fora do proxy.');

const fixture = randomUUID();
const probe = await request('/api/account?check=' + fixture, {
  headers: { 'X-Hem11-Fixture': fixture, Origin: 'https://outra-origem.example.test' },
});
assert.equal(probe.status, 401);
assert.equal(probe.headers.get('access-control-allow-origin'), null);

const month = '2026-10-01';
const amountA = '19.11';
const amountB = '42.07';
const users = [];
for (const [label, amount] of [['a', amountA], ['b', amountB]]) {
  const username = 'hem11-' + label + '-' + fixture;
  const password = randomUUID();
  compose(['exec', '-T', apiService, 'dotnet', 'Eora.Api.dll', '--create-user', username], password + '\n');
  const session = await createSession(username, password);
  const name = 'Conta fictícia ' + label + ' ' + fixture;
  const description = 'Lançamento fictício ' + label + ' ' + fixture;
  session.scrub.push(name, description);
  const account = await expectStatus(await session.mutate('/api/account', 'POST', { name }), 201, 'Criação de conta');
  const transaction = await expectStatus(await session.mutate('/api/transaction/manual-expense', 'POST', {
    accountId: account.id, amount, description, transactionDate: month,
  }), 201, 'Criação de despesa');
  users.push({ ...session, account, transaction, amount });
}

for (const user of users) {
  const other = users.find((candidate) => candidate !== user);
  const accounts = await expectStatus(await user.send('/api/account'), 200, 'Contas da sessão');
  assert.deepEqual(accounts.map(({ id }) => id), [user.account.id]);
  const history = await expectStatus(await user.send('/api/transaction/history/paged?month=' + month), 200, 'Livro-caixa');
  assert.equal(history.expenseDecimal, user.amount);
  assert.deepEqual(history.items.map(({ id }) => id), [user.transaction.id]);
  const insights = await expectStatus(await user.send('/api/transaction/history/insights?month=' + month), 200, 'Resumo');
  assert.equal(insights.expenseDecimal, user.amount);
  const edit = {
    accountId: user.account.id, amount: user.amount, description: 'Edição fictícia ' + fixture, transactionDate: month,
  };
  await expectStatus(await user.mutate('/api/transaction/manual-expense/' + other.transaction.id, 'PUT', edit,
    { 'X-Transaction-Version': String(other.transaction.version) }), 404, 'Lançamento do outro espaço');
  await expectStatus(await user.send('/api/account', { method: 'POST', body: { name: 'Sem CSRF ' + fixture } }),
    400, 'Gravação sem CSRF');

  const sessionCookie = user.cookies.get('eora.session');
  assert.ok(sessionCookie);
  await expectStatus(await user.mutate('/api/session/logout', 'POST'), 204, 'Logout');
  await expectStatus(await request('/api/session', { headers: { Cookie: 'eora.session=' + sessionCookie } }),
    401, 'Sessão anterior ao logout');
}

const logs = compose(['logs', '--since', startedAt, '--no-color', '--no-log-prefix', proxyService, apiService, 'postgres']);
assert.ok(![fixture, ...users.flatMap(({ scrub }) => scrub)].some((marker) => logs.includes(marker)),
  'Um marcador fictício apareceu nos logs.');
const accessLogs = logs.split(/\r?\n/).flatMap((line) => {
  try {
    const record = JSON.parse(line);
    return record.logger?.startsWith('http.log.access') ? [record] : [];
  } catch {
    return [];
  }
});
assert.ok(accessLogs.some((record) => record.status === 401));
assert.ok(accessLogs.every((record) => !('request' in record) && !('resp_headers' in record)
  && typeof record.duration === 'number'), 'O proxy deve registrar status e duração sem os dados da requisição.');

console.log('HTTPS e portas locais, dois espaços no Livro-caixa e Resumo, CSRF, revogação e logs aprovados.');
