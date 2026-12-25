const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { app } = require('electron');

function storePath() {
  return path.join(app.getPath('userData'), 'agent-state.json');
}

function defaults() {
  return {
    deviceId: `electron-${crypto.randomUUID()}`,
    deviceSecret: null,
    accessToken: null,
    refreshToken: null,
    accessTokenExpiresAt: null,
    user: null,
    queue: []
  };
}

function read() {
  try {
    const raw = fs.readFileSync(storePath(), 'utf8');
    const parsed = { ...defaults(), ...JSON.parse(raw) };
    if (!parsed.deviceId) {
      parsed.deviceId = defaults().deviceId;
      write(parsed);
    }
    return parsed;
  } catch {
    const initial = defaults();
    write(initial);
    return initial;
  }
}

function write(state) {
  fs.mkdirSync(path.dirname(storePath()), { recursive: true });
  fs.writeFileSync(storePath(), JSON.stringify(state, null, 2));
}

function update(patch) {
  const next = { ...read(), ...patch };
  write(next);
  return next;
}

module.exports = { read, write, update, defaults };
