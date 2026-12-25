const crypto = require('crypto');

function stamp(value = new Date()) {
  const date = value instanceof Date ? value : new Date(value);
  return date.toISOString();
}

function sign(secret, payload) {
  return crypto.createHmac('sha256', secret).update(payload).digest('hex');
}

function clockInPayload(employeeId, deviceId, challengeId, nonce, signedAt) {
  return `clock-in|${employeeId}|${deviceId}|${challengeId}|${nonce}|${signedAt}`;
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
  sign,
  clockInPayload,
  heartbeatPayload,
  activityPayload,
  screenPayload
};
