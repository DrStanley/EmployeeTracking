const fs = require('fs');
const path = require('path');
const { app } = require('electron');
const api = require('./api');
const store = require('./store');
const system = require('./system');
const { createZip } = require('./zip');
const { loadEnvironment } = require('./environment');
const { osUtcOffsetMinutes } = require('./local-clock');

function loadConfig() {
  try {
    return require('../../config.json');
  } catch {
    return {
      idleSeconds: 180,
      appSampleSeconds: 5,
      appFlushSeconds: 60,
      statusPollSeconds: 30
    };
  }
}

class Tracker {
  constructor(onChange) {
    this.onChange = onChange;
    this.config = loadConfig();
    this.busy = false;
    this.error = null;
    this.notice = null;
    this.clockStatus = 'clocked-out';
    this.clockedInAt = null;
    this.breakStartedAt = null;
    this.expectedClockOutAt = null;
    this.captureEnabled = false;
    this.captureInterval = 5;
    this.currentApp = null;
    this.appStartedAt = null;
    this.lastCaptureAt = null;
    this.frameCount = 0;
    this.idle = false;
    this.device = null;
    this.timers = [];
    this.reviewStartedAt = null;
    this.captures = [];
    this.presenceTimer = null;
  }

  snapshot() {
    const saved = store.read();
    return {
      signedIn: !!(saved.accessToken || saved.refreshToken),
      user: saved.user,
      apiUrl: api.apiUrl(),
      production: loadEnvironment().production,
      device: this.device,
      busy: this.busy,
      error: this.error,
      notice: this.notice,
      clockStatus: this.clockStatus,
      clockedInAt: this.clockedInAt,
      breakStartedAt: this.breakStartedAt,
      expectedClockOutAt: this.expectedClockOutAt,
      captureEnabled: this.captureEnabled,
      captureInterval: this.captureInterval,
      currentApp: this.currentApp,
      lastCaptureAt: this.lastCaptureAt,
      frameCount: this.frameCount,
      idle: this.idle,
      queued: (saved.queue || []).length,
      canTrack: this.canTrack(),
      windowsOffsetMinutes: osUtcOffsetMinutes()
    };
  }

  emit() {
    this.onChange(this.snapshot());
  }

  canTrack() {
    const roles = store.read().user?.roles || [];
    return roles.includes('Employee') || roles.includes('Manager');
  }

  async start() {
    this.clearLeftoverCaptures();
    const saved = store.read();
    this.device = system.deviceInfo(saved.deviceId);
    if (saved.accessToken || saved.refreshToken) {
      try {
        await this.refreshSession();
      } catch (err) {
        if (err.status === 401 || err.status === 403) {
          store.update({
            accessToken: null,
            refreshToken: null,
            accessTokenExpiresAt: null,
            user: null
          });
        }
        this.error = err.message;
      }
    }
    this.emit();
  }

  async refreshSession() {
    const me = await api.me();
    store.update({
      user: {
        email: me.email,
        fullName: me.fullName,
        roles: me.roles || [],
        accountStatus: store.read().user?.accountStatus || 'Active',
        employeeId: me.employeeId
      }
    });
    if (this.canTrack()) {
      await this.registerDevice();
      await this.loadCaptureConfig();
      await this.syncClockStatus(false);
      await this.sendHeartbeat();
      this.startPresence();
    }
    await this.flushQueue();
  }

  async registerDevice() {
    const saved = store.read();
    this.device = system.deviceInfo(saved.deviceId);
    await api.registerDevice(this.device);
  }

  localStatus(employeeId) {
    const saved = store.read();
    const signedIn = !!(saved.accessToken || saved.refreshToken);
    const currentId = saved.user?.employeeId;
    const sameAccount = !employeeId || !currentId
      || String(employeeId).toLowerCase() === String(currentId).toLowerCase();
    return {
      running: true,
      signedIn,
      sameAccount,
      registered: !!saved.registered && !!saved.devicePrivateKey,
      clockStatus: this.clockStatus,
      canTrack: this.canTrack()
    };
  }

  async attest(body) {
    if (!this.canTrack()) throw new Error('Sign in to EmpTrack Desktop with an employee or manager account.');
    if (!store.read().registered) await this.registerDevice();
    const employeeId = store.read().user?.employeeId;
    if (body.employeeId && employeeId && String(body.employeeId).toLowerCase() !== String(employeeId).toLowerCase()) {
      throw new Error('EmpTrack Desktop is signed in as a different account.');
    }
    if (!body.challengeId || !body.nonce) throw new Error('A clock-in challenge is required.');
    return api.attestChallenge(body);
  }

  async clockOutProof(body) {
    if (!this.canTrack()) throw new Error('Sign in to EmpTrack Desktop with an employee or manager account.');
    if (!store.read().registered) await this.registerDevice();
    const employeeId = store.read().user?.employeeId;
    if (body.employeeId && employeeId && String(body.employeeId).toLowerCase() !== String(employeeId).toLowerCase()) {
      throw new Error('EmpTrack Desktop is signed in as a different account.');
    }
    return api.clockOutProof();
  }

  startPresence() {
    if (this.presenceTimer) return;
    this.presenceTimer = setInterval(() => {
      void this.sendHeartbeat().catch(err => {
        this.error = err.message;
        this.emit();
      });
    }, 20000);
  }

  stopPresence() {
    if (this.presenceTimer) {
      clearInterval(this.presenceTimer);
      this.presenceTimer = null;
    }
  }

  async login(email, password) {
    this.busy = true;
    this.error = null;
    this.notice = null;
    this.emit();
    try {
      const res = await api.login(email, password);
      store.update({
        accessToken: res.accessToken,
        refreshToken: res.refreshToken,
        accessTokenExpiresAt: res.accessTokenExpiresAt,
        user: {
          email: res.email,
          fullName: res.fullName,
          roles: res.roles || [],
          accountStatus: res.accountStatus
        }
      });
      if (res.accountStatus === 'Suspended') {
        this.notice = 'Your account is suspended.';
      }
      await this.refreshSession();
    } catch (err) {
      this.error = err.message;
    } finally {
      this.busy = false;
      this.emit();
    }
  }

  async logout() {
    this.stopPresence();
    await this.stopTracking(false);
    const refreshToken = store.read().refreshToken;
    if (refreshToken) await api.logout(refreshToken);
    store.update({
      accessToken: null,
      refreshToken: null,
      accessTokenExpiresAt: null,
      user: null
    });
    this.clockStatus = 'clocked-out';
    this.clockedInAt = null;
    this.breakStartedAt = null;
    this.currentApp = null;
    this.notice = null;
    this.error = null;
    this.emit();
  }

  async loadCaptureConfig() {
    try {
      const config = await api.captureConfig();
      this.captureEnabled = !!config.enabled;
      this.captureInterval = Math.min(60, Math.max(1, config.intervalMinutes || 5));
    } catch {
      this.captureEnabled = false;
      this.captureInterval = 5;
    }
  }

  async syncClockStatus(fromPoll) {
    if (!this.canTrack()) return;
    const status = await api.clockStatus();
    const previous = this.clockStatus;
    this.clockStatus = status.status || 'clocked-out';
    this.clockedInAt = status.clockedInAt || null;
    this.breakStartedAt = status.breakStartedAt || null;
    this.expectedClockOutAt = status.expectedClockOutAt || null;

    if (this.clockStatus === 'clocked-in') {
      if (!this.reviewStartedAt) this.reviewStartedAt = this.clockedInAt;
      this.startTracking();
    } else if (this.clockStatus === 'on-break') {
      this.pauseTracking();
    } else {
      if (previous !== 'clocked-out') {
        if (fromPoll) this.notice = 'You were clocked out automatically.';
        try {
          await this.uploadCaptures();
        } catch (err) {
          this.error = err.message;
        }
        await this.finishReview();
      }
      await this.stopTracking();
    }
    this.emit();
  }

  async clockIn() {
    await this.run(async () => {
      if (!this.canTrack()) throw new Error('This account cannot clock in. Use an employee or manager account.');
      if (store.read().user?.accountStatus === 'Suspended') throw new Error('Your account is suspended.');
      await this.loadCaptureConfig();
      if (!store.read().registered) await this.registerDevice();
      const result = await api.clockIn();
      this.clockStatus = 'clocked-in';
      this.clockedInAt = result.timestamp;
      this.expectedClockOutAt = result.expectedClockOutAt || null;
      this.breakStartedAt = null;
      this.reviewStartedAt = result.timestamp;
      this.frameCount = 0;
      this.captures = [];
      this.notice = this.captureEnabled
        ? 'Clocked in. Snapshots stay on this computer until you clock out.'
        : 'Clocked in. App names are being recorded.';
      this.startTracking();
      if (this.captureEnabled) await this.captureNow();
    });
  }

  async clockOut() {
    await this.run(async () => {
      await this.flushAppSession();
      await this.uploadCaptures();
      const result = await api.clockOut();
      this.clockStatus = 'clocked-out';
      this.clockedInAt = null;
      this.breakStartedAt = null;
      this.expectedClockOutAt = null;
      this.notice = result.message?.includes('automatically')
        ? result.message
        : 'Clocked out. The screen review is running for a manager or admin.';
      await this.finishReview();
      await this.stopTracking(false);
    });
  }

  async startBreak() {
    await this.run(async () => {
      await this.flushAppSession();
      await api.breakStart();
      this.clockStatus = 'on-break';
      this.breakStartedAt = new Date().toISOString();
      this.notice = 'Break started. Tracking is paused.';
      this.pauseTracking();
    });
  }

  async endBreak() {
    await this.run(async () => {
      await api.breakEnd();
      this.clockStatus = 'clocked-in';
      this.breakStartedAt = null;
      this.notice = 'Break ended. Tracking resumed.';
      this.startTracking();
    });
  }

  async run(work) {
    this.busy = true;
    this.error = null;
    this.emit();
    try {
      await work();
    } catch (err) {
      this.error = err.message;
    } finally {
      this.busy = false;
      this.emit();
    }
  }

  startTracking() {
    this.clearTimers();
    this.timers.push(setInterval(() => void this.sampleApp(), this.config.appSampleSeconds * 1000));
    this.timers.push(setInterval(() => void this.flushAppSession(true), this.config.appFlushSeconds * 1000));
    this.timers.push(setInterval(() => void this.pollStatus(), this.config.statusPollSeconds * 1000));
    this.startPresence();
    if (this.captureEnabled) {
      this.timers.push(setInterval(() => void this.captureNow(), this.captureInterval * 60 * 1000));
    }
    void this.sampleApp();
  }

  pauseTracking() {
    this.clearTimers();
    this.timers.push(setInterval(() => void this.pollStatus(), this.config.statusPollSeconds * 1000));
    this.currentApp = null;
    this.appStartedAt = null;
    this.idle = false;
  }

  async stopTracking() {
    this.clearTimers();
    await this.flushAppSession();
    this.currentApp = null;
    this.appStartedAt = null;
    this.idle = false;
  }

  clearTimers() {
    this.timers.forEach(timer => clearInterval(timer));
    this.timers = [];
  }

  async pollStatus() {
    try {
      await this.syncClockStatus(true);
      await this.sendHeartbeat();
      await this.flushQueue();
    } catch (err) {
      this.error = err.message;
      this.emit();
    }
  }

  async sampleApp() {
    if (this.clockStatus !== 'clocked-in') return;
    try {
      const idle = system.idleSeconds() >= this.config.idleSeconds;
      const appName = idle ? 'Idle' : await system.foregroundApp();
      this.idle = idle;
      if (!this.currentApp) {
        this.currentApp = appName;
        this.appStartedAt = new Date();
        this.emit();
        return;
      }
      if (appName !== this.currentApp) {
        await this.flushAppSession();
        this.currentApp = appName;
        this.appStartedAt = new Date();
      }
      this.emit();
    } catch (err) {
      this.error = err.message;
      this.emit();
    }
  }

  async flushAppSession(restart = false) {
    if (!this.currentApp || !this.appStartedAt) return;
    const endedAt = new Date();
    if (endedAt - this.appStartedAt < 1000) {
      if (!restart) {
        this.appStartedAt = null;
      }
      return;
    }

    const session = {
      appName: this.currentApp,
      startedAt: this.appStartedAt.toISOString(),
      endedAt: endedAt.toISOString(),
      source: 'System'
    };

    try {
      await api.recordActivity(session);
      if (this.error && this.error.startsWith('App activity is queued')) this.error = null;
    } catch (err) {
      this.enqueue({ type: 'activity', payload: session });
      this.error = `App activity is queued until EmpTrack Desktop can save it. ${err.message}`;
      this.emit();
    }

    if (restart && this.clockStatus === 'clocked-in') {
      this.appStartedAt = endedAt;
    } else {
      this.appStartedAt = null;
    }
  }

  async captureNow() {
    if (!this.captureEnabled || this.clockStatus !== 'clocked-in') return;
    try {
      const image = await system.capturePrimaryScreen();
      const capturedAt = new Date().toISOString();
      const name = `${String(this.captures.length + 1).padStart(3, '0')}.jpg`;
      const folder = path.join(app.getPath('userData'), 'captures');
      fs.mkdirSync(folder, { recursive: true });
      const file = path.join(folder, `${Date.now()}-${name}`);
      fs.writeFileSync(file, image);
      this.captures.push({ name, capturedAt, file });
      this.lastCaptureAt = capturedAt;
      this.frameCount += 1;
      this.emit();
    } catch (err) {
      this.error = err.message;
      this.emit();
    }
  }

  clearLeftoverCaptures() {
    const folder = path.join(app.getPath('userData'), 'captures');
    if (!fs.existsSync(folder)) return;
    for (const name of fs.readdirSync(folder)) {
      try { fs.unlinkSync(path.join(folder, name)); } catch { /* leftover cleanup is best effort */ }
    }
  }

  async uploadCaptures() {
    if (!this.captures.length) return;
    const files = this.captures.map(item => ({
      name: item.name,
      data: fs.readFileSync(item.file)
    }));
    files.push({
      name: 'manifest.json',
      data: Buffer.from(JSON.stringify(this.captures.map(item => ({
        file: item.name,
        capturedAt: item.capturedAt
      }))))
    });
    await api.uploadBatch(createZip(files));
    this.captures.forEach(item => {
      try { fs.unlinkSync(item.file); } catch { /* keep the file if deletion fails */ }
    });
    this.captures = [];
  }

  async sendHeartbeat() {
    if (!this.canTrack()) return;
    if (!store.read().registered) await this.registerDevice();
    const saved = store.read();
    await api.heartbeat({
      deviceId: saved.deviceId,
      hostname: this.device?.hostname,
      platform: this.device?.platform,
      currentApp: this.clockStatus === 'clocked-out' ? null : this.currentApp,
      idle: this.clockStatus === 'clocked-out' ? false : this.idle
    });
  }

  async finishReview() {
    if (!this.captureEnabled || !this.reviewStartedAt || this.frameCount === 0) {
      this.reviewStartedAt = null;
      return;
    }
    try {
      await api.completeReview(this.reviewStartedAt, new Date().toISOString());
    } catch (err) {
      this.error = `Clock-out was saved. The screen review could not be scheduled. ${err.message}`;
    }
    this.reviewStartedAt = null;
  }

  enqueue(item) {
    const saved = store.read();
    const queue = [...(saved.queue || []), item].slice(-40);
    store.update({ queue });
  }

  async flushQueue() {
    const saved = store.read();
    const queue = [...(saved.queue || [])];
    if (!queue.length || !saved.accessToken) return;

    const remaining = [];
    for (const item of queue) {
      try {
        if (item.type === 'activity') {
          await api.recordActivity(item.payload);
        } else if (item.type === 'frame') {
          await api.uploadFrame(Buffer.from(item.payload.image, 'base64'), item.payload.capturedAt);
        }
      } catch {
        remaining.push(item);
      }
    }
    store.update({ queue: remaining });
  }
}

module.exports = { Tracker };
