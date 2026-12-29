const http = require('http');
const { URL } = require('url');

const PORT = 47821;
const ALLOWED_ORIGINS = new Set([
  'http://localhost:4200',
  'http://127.0.0.1:4200',
  'https://localhost:4200',
  'https://127.0.0.1:4200',
  'http://localhost:4201',
  'https://employeetracking2.netlify.app'
]);
const ALLOWED_HOSTS = new Set([
  `127.0.0.1:${PORT}`,
  `localhost:${PORT}`
]);

function corsHeaders(origin) {
  return {
    'Access-Control-Allow-Origin': origin,
    'Access-Control-Allow-Methods': 'GET,POST,OPTIONS',
    'Access-Control-Allow-Headers': 'Content-Type, X-EmpTrack-Local',
    'Access-Control-Allow-Private-Network': 'true',
    Vary: 'Origin'
  };
}

function readBody(req) {
  return new Promise((resolve, reject) => {
    const chunks = [];
    req.on('data', chunk => chunks.push(chunk));
    req.on('end', () => {
      const text = Buffer.concat(chunks).toString('utf8');
      if (!text) {
        resolve({});
        return;
      }
      try {
        resolve(JSON.parse(text));
      } catch (err) {
        reject(err);
      }
    });
    req.on('error', reject);
  });
}

function send(res, status, body, origin) {
  const payload = Buffer.from(JSON.stringify(body));
  res.writeHead(status, {
    'Content-Type': 'application/json',
    'Content-Length': payload.length,
    ...corsHeaders(origin)
  });
  res.end(payload);
}

function reject(res, status, message) {
  const payload = Buffer.from(JSON.stringify({ error: message }));
  res.writeHead(status, {
    'Content-Type': 'application/json',
    'Content-Length': payload.length
  });
  res.end(payload);
}

function startLocalServer(tracker) {
  const server = http.createServer(async (req, res) => {
    const origin = req.headers.origin;
    const host = String(req.headers.host || '').toLowerCase();
    if (!ALLOWED_HOSTS.has(host)) {
      reject(res, 403, 'This desktop agent only accepts local requests.');
      return;
    }
    if (!origin || !ALLOWED_ORIGINS.has(origin)) {
      reject(res, 403, 'This desktop agent only accepts the EmpTrack website.');
      return;
    }
    if (req.method === 'OPTIONS') {
      res.writeHead(204, corsHeaders(origin));
      res.end();
      return;
    }
    if (req.headers['x-emptrack-local'] !== '1') {
      reject(res, 403, 'This desktop agent requires the EmpTrack website.');
      return;
    }

    try {
      const url = new URL(req.url || '/', `http://127.0.0.1:${PORT}`);
      if (req.method === 'GET' && url.pathname === '/health') {
        send(res, 200, tracker.localStatus(url.searchParams.get('employeeId')), origin);
        return;
      }
      if (req.method === 'POST' && url.pathname === '/attest') {
        const body = await readBody(req);
        send(res, 200, await tracker.attest(body), origin);
        return;
      }
      if (req.method === 'POST' && url.pathname === '/clock-out') {
        const body = await readBody(req);
        send(res, 200, await tracker.clockOutProof(body), origin);
        return;
      }
      if (req.method === 'POST' && url.pathname === '/sync') {
        await tracker.syncClockStatus(false);
        send(res, 200, tracker.localStatus(), origin);
        return;
      }
      send(res, 404, { error: 'Not found' }, origin);
    } catch (err) {
      send(res, 400, { error: err.message || 'The desktop agent could not complete that request.' }, origin);
    }
  });

  server.listen(PORT, '127.0.0.1');
  return server;
}

module.exports = { startLocalServer, PORT };
