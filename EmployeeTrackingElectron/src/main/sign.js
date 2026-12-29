const crypto = require('crypto');

function stamp(value = new Date()) {
  const date = value instanceof Date ? value : new Date(value);
  return date.toISOString();
}

function generateDeviceKeys() {
  const pair = crypto.generateKeyPairSync('ec', {
    namedCurve: 'prime256v1',
    publicKeyEncoding: { type: 'spki', format: 'der' },
    privateKeyEncoding: { type: 'pkcs8', format: 'pem' }
  });
  return {
    publicKey: pair.publicKey.toString('base64'),
    privateKey: pair.privateKey
  };
}

function sign(privateKey, payload) {
  return crypto.sign('sha256', Buffer.from(payload, 'utf8'), {
    key: privateKey,
    dsaEncoding: 'ieee-p1363'
  }).toString('base64');
}

function registerPayload(deviceId, publicKey, signedAt) {
  return `register|${deviceId}|${publicKey}|${signedAt}`;
}

function clockInPayload(employeeId, deviceId, challengeId, nonce, signedAt) {
  return `clock-in|${employeeId}|${deviceId}|${challengeId}|${nonce}|${signedAt}`;
}

function clockOutPayload(employeeId, deviceId, signedAt) {
  return `clock-out|${employeeId}|${deviceId}|${signedAt}`;
}

function heartbeatPayload(employeeId, deviceId, signedAt, currentApp, idle) {
  return `heartbeat|${employeeId}|${deviceId}|${signedAt}|${currentApp || ''}|${idle ? '1' : '0'}`;
}

function activityPayload(employeeId, deviceId, signedAt, appName, startedAt, endedAt) {
  return `activity|${employeeId}|${deviceId}|${signedAt}|${appName}|${startedAt}|${endedAt}`;
}

function screenPayload(employeeId, deviceId, signedAt) {
  return `screen|${employeeId}|${deviceId}|${signedAt}`;
}

module.exports = {
  stamp,
  generateDeviceKeys,
  sign,
  registerPayload,
  clockInPayload,
  clockOutPayload,
  heartbeatPayload,
  activityPayload,
  screenPayload
};
