const http = require('http');
const https = require('https');
const { URL } = require('url');
const store = require('./store');
const { loadEnvironment } = require('./environment');
const signer = require('./sign');

function isLocalHost(hostname) {
  return hostname === 'localhost' || hostname === '127.0.0.1';
}

function request(url, { method = 'GET', headers = {}, body = null } = {}) {
  return new Promise((resolve, reject) => {
    const parsed = new URL(url);
    const lib = parsed.protocol === 'https:' ? https : http;
    const req = lib.request({
      protocol: parsed.protocol,
      hostname: parsed.hostname,
      port: parsed.port || (parsed.protocol === 'https:' ? 443 : 80),
      path: `${parsed.pathname}${parsed.search}`,
      method,
      headers,
      rejectUnauthorized: !(parsed.protocol === 'https:' && isLocalHost(parsed.hostname))
    }, res => {
      const chunks = [];
      res.on('data', chunk => chunks.push(chunk));
      res.on('end', () => {
        resolve({
          status: res.statusCode || 0,
          headers: res.headers,
          body: Buffer.concat(chunks)
        });
      });
    });
    req.on('error', reject);
    req.setTimeout(20000, () => {
      req.destroy(new Error('The API request timed out.'));
    });
    if (body) req.write(body);
    req.end();
  });
}

function parseBody(buffer) {
  const text = buffer.toString('utf8');
  if (!text) return null;
  try {
    return JSON.parse(text);
  } catch {
    return text;
  }
}

function errorMessage(status, body, fallback) {
  if (!body) {
    if (status === 0) return 'API unavailable. The service is not responding.';
    return fallback;
  }
  if (typeof body === 'string') {
    if (/<!doctype|<html/i.test(body)) return 'API error. The server returned an error page instead of a normal response.';
    return body.slice(0, 220);
  }
  return body.detail || body.Detail || body.title || body.Title || fallback;
}

class ApiError extends Error {
  constructor(message, status, body) {
    super(message);
    this.status = status;
    this.body = body;
  }
}

function apiUrl() {
  return loadEnvironment().apiUrl.replace(/\/$/, '');
}

async function raw(pathname, options = {}) {
  const url = `${apiUrl()}${pathname}`;
  try {
    return await request(url, options);
  } catch (err) {
    throw new ApiError(err.message || 'API unavailable. The service is not responding.', 0, null);
  }
}

async function refreshTokens() {
  const state = store.read();
  if (!state.refreshToken) {
    throw new ApiError('Sign in again.', 401, null);
  }

  const payload = Buffer.from(JSON.stringify({
    accessToken: state.accessToken || '',
    refreshToken: state.refreshToken
  }));

  const res = await raw('/auth/refresh', {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      'Content-Length': payload.length
    },
    body: payload
  });
  const body = parseBody(res.body);
  if (res.status < 200 || res.status >= 300) {
    if (res.status === 401 || res.status === 403) {
      store.update({
        accessToken: null,
        refreshToken: null,
        accessTokenExpiresAt: null,
        user: null
      });
    }
    throw new ApiError(errorMessage(res.status, body, 'Sign in again.'), res.status, body);
  }

  store.update({
    accessToken: body.accessToken,
    refreshToken: body.refreshToken,
    accessTokenExpiresAt: body.accessTokenExpiresAt,
    user: {
      email: body.email,
      fullName: body.fullName,
      roles: body.roles || [],
      accountStatus: body.accountStatus
    }
  });
  return body.accessToken;
}

async function ensureToken() {
  const state = store.read();
  if (!state.accessToken && !state.refreshToken) throw new ApiError('Sign in first.', 401, null);
  const expires = state.accessTokenExpiresAt ? Date.parse(state.accessTokenExpiresAt) : 0;
  if (!state.accessToken || !expires || expires - Date.now() < 60_000) {
    return refreshTokens();
  }
  return state.accessToken;
}

async function json(pathname, { method = 'GET', body, auth = true, retry = true, headers: extraHeaders = {} } = {}) {
  const headers = { Accept: 'application/json', ...extraHeaders };
  let payload = null;
  if (body !== undefined) {
    payload = Buffer.from(JSON.stringify(body));
    headers['Content-Type'] = 'application/json';
    headers['Content-Length'] = payload.length;
  }
  if (auth) headers.Authorization = `Bearer ${await ensureToken()}`;

  const res = await raw(pathname, { method, headers, body: payload });
  if (res.status === 401 && auth && retry) {
    await refreshTokens();
    return json(pathname, { method, body, auth, retry: false, headers: extraHeaders });
  }

  const parsed = parseBody(res.body);
  if (res.status < 200 || res.status >= 300) {
    throw new ApiError(errorMessage(res.status, parsed, 'The request failed.'), res.status, parsed);
  }
  return parsed;
}

function employeeId() {
  const id = store.read().user?.employeeId;
  if (!id) throw new ApiError('Sign in again.', 401, null);
  return String(id).toLowerCase();
}

function requireKeys() {
  const saved = store.read();
  if (!saved.devicePrivateKey || !saved.devicePublicKey || !saved.registered) {
    throw new ApiError('This computer is not registered with EmpTrack.', 422, null);
  }
  return saved;
}

function screenHeaders() {
  const saved = requireKeys();
  const signedAt = signer.stamp();
  const payload = signer.screenPayload(employeeId(), saved.deviceId, signedAt);
  return {
    'X-EmpTrack-Device-Id': saved.deviceId,
    'X-EmpTrack-Signed-At': signedAt,
    'X-EmpTrack-Signature': signer.sign(saved.devicePrivateKey, payload)
  };
}

async function uploadBatch(archive) {
  const boundary = `----EmpTrack${Date.now()}`;
  const preamble = Buffer.from(
    `--${boundary}\r\n` +
    'Content-Disposition: form-data; name="archive"; filename="screens.zip"\r\n' +
    'Content-Type: application/zip\r\n\r\n'
  );
  const ending = Buffer.from(`\r\n--${boundary}--\r\n`);
  const payload = Buffer.concat([preamble, archive, ending]);

  const send = async (token) => raw('/screen-capture/frames/batch', {
    method: 'POST',
    headers: {
      Authorization: `Bearer ${token}`,
      'Content-Type': `multipart/form-data; boundary=${boundary}`,
      'Content-Length': payload.length,
      ...screenHeaders()
    },
    body: payload
  });

  let res = await send(await ensureToken());
  if (res.status === 401) {
    res = await send(await refreshTokens());
  }
  const parsed = parseBody(res.body);
  if (res.status < 200 || res.status >= 300) {
    throw new ApiError(errorMessage(res.status, parsed, 'Could not upload the screen archive.'), res.status, parsed);
  }
  return parsed;
}

async function uploadFrame(image, capturedAt) {
  const boundary = `----EmpTrack${Date.now()}`;
  const preamble = Buffer.from(
    `--${boundary}\r\n` +
    'Content-Disposition: form-data; name="image"; filename="screen.jpg"\r\n' +
    'Content-Type: image/jpeg\r\n\r\n'
  );
  const mid = Buffer.from(
    `\r\n--${boundary}\r\n` +
    'Content-Disposition: form-data; name="capturedAt"\r\n\r\n' +
    `${capturedAt}\r\n--${boundary}--\r\n`
  );
  const payload = Buffer.concat([preamble, image, mid]);

  const send = async (token) => raw('/screen-capture/frames', {
    method: 'POST',
    headers: {
      Authorization: `Bearer ${token}`,
      'Content-Type': `multipart/form-data; boundary=${boundary}`,
      'Content-Length': payload.length,
      ...screenHeaders()
    },
    body: payload
  });

  let res = await send(await ensureToken());
  if (res.status === 401) {
    res = await send(await refreshTokens());
  }
  const parsed = parseBody(res.body);
  if (res.status < 200 || res.status >= 300) {
    throw new ApiError(errorMessage(res.status, parsed, 'Could not upload the screen snapshot.'), res.status, parsed);
  }
  return parsed;
}

async function registerDevice(device) {
  const saved = store.read();
  let publicKey = saved.devicePublicKey;
  let privateKey = saved.devicePrivateKey;
  if (!publicKey || !privateKey) {
    const keys = signer.generateDeviceKeys();
    publicKey = keys.publicKey;
    privateKey = keys.privateKey;
    store.update({ devicePublicKey: publicKey, devicePrivateKey: privateKey, registered: false });
  }

  const signedAt = signer.stamp();
  const result = await json('/agent/register', {
    method: 'POST',
    body: {
      deviceId: device.deviceId,
      hostname: device.hostname,
      platform: device.platform,
      publicKey,
      signedAt,
      signature: signer.sign(privateKey, signer.registerPayload(device.deviceId, publicKey, signedAt))
    }
  });
  store.update({ registered: true });
  return result;
}

async function attestChallenge(challenge) {
  const saved = requireKeys();
  const signedAt = signer.stamp();
  const nonce = challenge.nonce;
  const challengeId = String(challenge.challengeId).toLowerCase();
  const payload = signer.clockInPayload(employeeId(), saved.deviceId, challengeId, nonce, signedAt);
  return {
    deviceId: saved.deviceId,
    challengeId,
    nonce,
    signedAt,
    signature: signer.sign(saved.devicePrivateKey, payload)
  };
}

async function clockOutProof() {
  const saved = requireKeys();
  const signedAt = signer.stamp();
  return {
    deviceId: saved.deviceId,
    signedAt,
    signature: signer.sign(
      saved.devicePrivateKey,
      signer.clockOutPayload(employeeId(), saved.deviceId, signedAt)
    )
  };
}

async function clockIn() {
  const challenge = await json('/TimeEntry/clock-in/challenge', { method: 'POST', body: {} });
  const proof = await attestChallenge(challenge);
  return json('/TimeEntry/clock-in', {
    method: 'POST',
    body: {
      source: 0,
      deviceId: proof.deviceId,
      challengeId: proof.challengeId,
      nonce: proof.nonce,
      signature: proof.signature,
      signedAt: proof.signedAt
    }
  });
}

async function heartbeat(payload) {
  const saved = requireKeys();
  const signedAt = signer.stamp();
  const body = {
    ...payload,
    signedAt,
    signature: signer.sign(
      saved.devicePrivateKey,
      signer.heartbeatPayload(employeeId(), saved.deviceId, signedAt, payload.currentApp, payload.idle)
    )
  };
  return json('/screen-capture/heartbeat', { method: 'POST', body });
}

async function recordActivity(session) {
  const saved = requireKeys();
  const signedAt = signer.stamp();
  const startedAt = signer.stamp(session.startedAt);
  const endedAt = signer.stamp(session.endedAt);
  return json('/activity', {
    method: 'POST',
    body: {
      appName: session.appName,
      startedAt,
      endedAt,
      source: 'System',
      deviceId: saved.deviceId,
      signedAt,
      signature: signer.sign(
        saved.devicePrivateKey,
        signer.activityPayload(employeeId(), saved.deviceId, signedAt, session.appName, startedAt, endedAt)
      )
    }
  });
}

async function completeReview(startedAt, endedAt) {
  return json('/screen-capture/reviews', {
    method: 'POST',
    body: { startedAt, endedAt },
    headers: screenHeaders()
  });
}

module.exports = {
  ApiError,
  apiUrl,
  json,
  uploadFrame,
  uploadBatch,
  registerDevice,
  attestChallenge,
  clockOutProof,
  heartbeat,
  login: (email, password) => json('/auth/login', {
    method: 'POST',
    auth: false,
    body: { email, password }
  }),
  logout: (refreshToken) => json('/auth/logout', {
    method: 'POST',
    body: { refreshToken }
  }).catch(() => null),
  me: () => json('/auth/me'),
  clockStatus: () => json('/TimeEntry/clock-status'),
  clockIn,
  clockOut: async () => {
    const proof = await clockOutProof();
    return json('/TimeEntry/clock-out', {
      method: 'POST',
      body: {
        source: 0,
        deviceId: proof.deviceId,
        signature: proof.signature,
        signedAt: proof.signedAt
      }
    });
  },
  breakStart: () => json('/TimeEntry/break-start', { method: 'POST', body: {} }),
  breakEnd: () => json('/TimeEntry/break-end', { method: 'POST', body: {} }),
  captureConfig: () => json('/screen-capture/config'),
  completeReview,
  recordActivity
};
