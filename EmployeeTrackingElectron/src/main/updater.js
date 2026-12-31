const { app } = require('electron');
const { autoUpdater } = require('electron-updater');
const { loadEnvironment } = require('./environment');

const CHECK_INTERVAL_MS = 4 * 60 * 60 * 1000;
const INSTALL_DELAY_MS = 4000;

let getClockStatus = () => 'clocked-out';
let onChange = () => {};
let onBeforeInstall = () => {};
let checkTimer = null;
let installTimer = null;
let started = false;

const state = {
  currentVersion: '0.0.0',
  status: 'idle',
  availableVersion: null,
  progress: 0,
  error: null,
  message: null
};

function snapshot() {
  return { ...state };
}

function emit() {
  onChange(snapshot());
}

function setState(patch) {
  Object.assign(state, patch);
  emit();
}

function canInstallNow() {
  return getClockStatus() === 'clocked-out';
}

function scheduleInstall() {
  if (state.status !== 'ready') return;
  if (!canInstallNow()) {
    const waiting = `Version ${state.availableVersion} is ready and will install after you clock out.`;
    if (state.message !== waiting) setState({ message: waiting });
    return;
  }
  if (installTimer) return;
  const restarting = `Version ${state.availableVersion} is ready. EmpTrack Desktop will restart to finish the update.`;
  if (state.message !== restarting) setState({ message: restarting });
  installTimer = setTimeout(() => {
    installTimer = null;
    installUpdate();
  }, INSTALL_DELAY_MS);
}

function installUpdate() {
  if (state.status !== 'ready' && state.status !== 'installing') return false;
  if (!canInstallNow()) {
    setState({
      status: 'ready',
      message: `Version ${state.availableVersion} is ready and will install after you clock out.`
    });
    return false;
  }
  if (installTimer) {
    clearTimeout(installTimer);
    installTimer = null;
  }
  setState({
    status: 'installing',
    message: `Installing version ${state.availableVersion}…`
  });
  onBeforeInstall();
  autoUpdater.quitAndInstall(true, true);
  return true;
}

function bindEvents() {
  autoUpdater.on('checking-for-update', () => {
    setState({
      status: 'checking',
      error: null,
      message: 'Checking for updates…'
    });
  });

  autoUpdater.on('update-available', info => {
    setState({
      status: 'available',
      availableVersion: info.version,
      progress: 0,
      error: null,
      message: `Downloading version ${info.version}…`
    });
  });

  autoUpdater.on('update-not-available', () => {
    setState({
      status: 'up-to-date',
      availableVersion: null,
      progress: 0,
      error: null,
      message: `EmpTrack Desktop ${state.currentVersion} is up to date.`
    });
  });

  autoUpdater.on('download-progress', progress => {
    const percent = Math.max(0, Math.min(100, Math.round(progress.percent || 0)));
    setState({
      status: 'downloading',
      progress: percent,
      message: `Downloading version ${state.availableVersion || ''} (${percent}%)`.replace('  ', ' ')
    });
  });

  autoUpdater.on('update-downloaded', info => {
    setState({
      status: 'ready',
      availableVersion: info.version,
      progress: 100,
      error: null,
      message: `Version ${info.version} is ready to install.`
    });
    scheduleInstall();
  });

  autoUpdater.on('error', err => {
    setState({
      status: 'error',
      error: err?.message || 'Could not check for updates.',
      message: 'Could not check for updates.'
    });
  });
}

async function checkForUpdates({ manual = false } = {}) {
  if (!app.isPackaged) {
    setState({
      status: 'disabled',
      message: 'Updates run in the installed desktop app.'
    });
    return snapshot();
  }
  if (state.status === 'downloading' || state.status === 'ready' || state.status === 'installing') {
    if (state.status === 'ready') scheduleInstall();
    return snapshot();
  }
  try {
    await autoUpdater.checkForUpdates();
  } catch (err) {
    setState({
      status: 'error',
      error: err?.message || 'Could not check for updates.',
      message: manual ? 'Could not check for updates.' : null
    });
  }
  return snapshot();
}

function onClockStatusChanged() {
  if (state.status === 'ready') scheduleInstall();
}

function startUpdater(options = {}) {
  getClockStatus = options.getClockStatus || getClockStatus;
  onChange = options.onChange || onChange;
  onBeforeInstall = options.onBeforeInstall || onBeforeInstall;
  state.currentVersion = app.getVersion();

  if (!app.isPackaged) {
    setState({
      status: 'disabled',
      message: `Version ${state.currentVersion}`
    });
    return;
  }

  if (started) return;
  started = true;

  const feedUrl = loadEnvironment().updateFeedUrl;
  autoUpdater.autoDownload = true;
  autoUpdater.autoInstallOnAppQuit = true;
  autoUpdater.allowDowngrade = false;
  autoUpdater.logger = console;
  if (feedUrl) {
    autoUpdater.setFeedURL({
      provider: 'generic',
      url: feedUrl
    });
  }

  bindEvents();
  void checkForUpdates();
  checkTimer = setInterval(() => {
    void checkForUpdates();
  }, CHECK_INTERVAL_MS);
}

function stopUpdater() {
  if (checkTimer) {
    clearInterval(checkTimer);
    checkTimer = null;
  }
  if (installTimer) {
    clearTimeout(installTimer);
    installTimer = null;
  }
}

module.exports = {
  startUpdater,
  stopUpdater,
  checkForUpdates,
  installUpdate,
  onClockStatusChanged,
  snapshot
};
