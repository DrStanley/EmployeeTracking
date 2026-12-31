const fs = require('fs');
const os = require('os');
const path = require('path');
const { execFile } = require('child_process');
const { app, powerMonitor, screen, desktopCapturer } = require('electron');

function foregroundScriptPath() {
  const candidates = [
    path.join(process.resourcesPath || '', 'app.asar.unpacked', 'scripts', 'foreground.ps1'),
    path.join(`${app.getAppPath()}.unpacked`, 'scripts', 'foreground.ps1'),
    path.join(app.getAppPath(), 'scripts', 'foreground.ps1')
  ];
  return candidates.find(file => file && fs.existsSync(file)) || candidates[candidates.length - 1];
}

function deviceInfo(deviceId) {
  return {
    deviceId,
    hostname: os.hostname(),
    platform: os.platform(),
    release: os.release(),
    arch: os.arch(),
    username: os.userInfo().username
  };
}

function idleSeconds() {
  return powerMonitor.getSystemIdleTime();
}

function mapAppName(name) {
  const clean = String(name || '').trim();
  if (!clean) return 'Unknown';
  if (/^electron$/i.test(clean) || /^EmpTrack/i.test(clean)) return 'EmpTrack Desktop';
  return clean.slice(0, 100);
}

function foregroundApp() {
  if (process.platform === 'win32') {
    const script = foregroundScriptPath();
    return new Promise(resolve => {
      execFile(
        'powershell.exe',
        ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', script],
        { timeout: 4000, windowsHide: true },
        (err, stdout) => resolve(mapAppName(err ? '' : stdout))
      );
    });
  }

  if (process.platform === 'darwin') {
    return new Promise(resolve => {
      execFile(
        'osascript',
        ['-e', 'tell application "System Events" to get name of first application process whose frontmost is true'],
        { timeout: 4000 },
        (err, stdout) => resolve(mapAppName(err ? '' : stdout))
      );
    });
  }

  return Promise.resolve('Unknown');
}

async function capturePrimaryScreen() {
  const display = screen.getPrimaryDisplay();
  const scale = display.scaleFactor || 1;
  const width = Math.max(1280, Math.round(display.size.width * scale));
  const height = Math.max(720, Math.round(display.size.height * scale));
  const sources = await desktopCapturer.getSources({
    types: ['screen'],
    thumbnailSize: { width, height }
  });

  const match = sources.find(source => String(source.display_id) === String(display.id)) || sources[0];
  if (!match || match.thumbnail.isEmpty()) {
    throw new Error('Could not capture the screen.');
  }

  return match.thumbnail.toJPEG(90);
}

module.exports = {
  deviceInfo,
  idleSeconds,
  foregroundApp,
  capturePrimaryScreen
};
