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

function corsHeaders(origin) {
  const allowed = origin && ALLOWED_ORIGINS.has(origin) ? origin : 'http://localhost:4200';
  return {
    'Access-Control-Allow-Origin': allowed,
    'Access-Control-Allow-Methods': 'GET,POST,OPTIONS',
    'Access-Control-Allow-Headers': 'Content-Type',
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

function startLocalServer(tracker) {
  const server = http.createServer(async (req, res) => {
    const origin = req.headers.origin;
    if (req.method === 'OPTIONS') {
      res.writeHead(204, corsHeaders(origin));
      res.end();
      return;
    }

    try {
      const url = new URL(req.url || '/', `http://127.0.0.1:${PORT}`);
      if (req.method === 'GET' && url.pathname === '/health') {
        send(res, 200, tracker.localStatus(), origin);
        return;
      }
      if (req.method === 'POST' && url.pathname === '/attest') {
        const body = await readBody(req);
        send(res, 200, await tracker.attest(body), origin);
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
