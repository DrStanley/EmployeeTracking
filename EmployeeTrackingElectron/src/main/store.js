const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { app, safeStorage } = require('electron');

function storePath() {
  return path.join(app.getPath('userData'), 'agent-state.json');
}

function defaults() {
  return {
    deviceId: `electron-${crypto.randomUUID()}`,
    devicePublicKey: null,
    devicePrivateKey: null,
    registered: false,
    accessToken: null,
    refreshToken: null,
    accessTokenExpiresAt: null,
    user: null,
    queue: []
  };
}

function encrypt(text) {
  if (!safeStorage.isEncryptionAvailable()) {
    throw new Error('Windows secure storage is required to keep EmpTrack Desktop signed in.');
  }
  return safeStorage.encryptString(text).toString('base64');
}

function decrypt(payload) {
  return safeStorage.decryptString(Buffer.from(payload, 'base64'));
}

function read() {
  try {
    const raw = fs.readFileSync(storePath(), 'utf8');
    const parsedFile = JSON.parse(raw);
    const parsed = parsedFile.encrypted
      ? { ...defaults(), ...JSON.parse(decrypt(parsedFile.encrypted)) }
      : { ...defaults(), ...parsedFile };
    if (!parsed.deviceId) parsed.deviceId = defaults().deviceId;
    if (parsed.deviceSecret) {
      delete parsed.deviceSecret;
      parsed.registered = false;
    }
    if (!parsedFile.encrypted) write(parsed);
    return parsed;
  } catch {
    const initial = defaults();
    write(initial);
    return initial;
  }
}

function write(state) {
  fs.mkdirSync(path.dirname(storePath()), { recursive: true });
  const payload = {
    encrypted: encrypt(JSON.stringify(state))
  };
  fs.writeFileSync(storePath(), JSON.stringify(payload));
}

function update(patch) {
  const next = { ...read(), ...patch };
  write(next);
  return next;
}

module.exports = { read, write, update, defaults };
