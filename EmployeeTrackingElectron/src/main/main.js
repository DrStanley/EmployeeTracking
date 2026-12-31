const { app, BrowserWindow, Tray, Menu, ipcMain, nativeImage, Notification } = require('electron');
const path = require('path');
const { Tracker } = require('./tracker');
const { createAppIconPng } = require('./icon');
const { startLocalServer } = require('./local-server');
const updater = require('./updater');

let mainWindow = null;
let tray = null;
let tracker = null;
let quitting = false;

const gotLock = app.requestSingleInstanceLock();
if (!gotLock) {
  app.quit();
}

function iconImage() {
  return nativeImage.createFromBuffer(createAppIconPng(64));
}

function currentState() {
  return {
    ...tracker.snapshot(),
    update: updater.snapshot()
  };
}

function sendState(state) {
  const payload = {
    ...state,
    update: updater.snapshot()
  };
  if (mainWindow && !mainWindow.isDestroyed()) {
    mainWindow.webContents.send('state:changed', payload);
  }
  updateTray(payload);
  updater.onClockStatusChanged();
}

function createWindow() {
  mainWindow = new BrowserWindow({
    width: 440,
    height: 760,
    minWidth: 400,
    minHeight: 680,
    maximizable: false,
    fullscreenable: false,
    show: false,
    autoHideMenuBar: true,
    title: 'EmpTrack Desktop',
    icon: iconImage(),
    backgroundColor: '#f8fafc',
    webPreferences: {
      preload: path.join(__dirname, 'preload.js'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true
    }
  });

  mainWindow.loadFile(path.join(__dirname, '..', 'renderer', 'index.html'));
  mainWindow.once('ready-to-show', () => {
    mainWindow.setSize(440, 760);
    mainWindow.center();
    mainWindow.show();
  });
  mainWindow.on('close', event => {
    if (!quitting) {
      event.preventDefault();
      mainWindow.hide();
    }
  });
}

function showWindow() {
  if (!mainWindow) createWindow();
  mainWindow.show();
  mainWindow.focus();
}

function updateTray(state) {
  if (!tray) return;
  const status = !state?.signedIn
    ? 'Signed out'
    : state.clockStatus === 'clocked-in'
      ? `Clocked in${state.currentApp ? ` · ${state.currentApp}` : ''}`
      : state.clockStatus === 'on-break'
        ? 'On break'
        : 'Clocked out';
  const update = state?.update;
  tray.setToolTip(`EmpTrack Desktop — ${status}`);
  tray.setContextMenu(Menu.buildFromTemplate([
    { label: status, enabled: false },
    { type: 'separator' },
    { label: 'Open EmpTrack', click: showWindow },
    {
      label: 'Clock in',
      enabled: !!state?.signedIn && state.canTrack && state.clockStatus === 'clocked-out' && !state.busy,
      click: () => tracker.clockIn()
    },
    {
      label: 'Clock out',
      enabled: !!state?.signedIn && state.canTrack && state.clockStatus !== 'clocked-out' && !state.busy,
      click: () => tracker.clockOut()
    },
    { type: 'separator' },
    {
      label: update?.status === 'ready' ? `Install version ${update.availableVersion}` : 'Check for updates',
      enabled: update?.status !== 'checking' && update?.status !== 'downloading' && update?.status !== 'installing',
      click: () => {
        if (update?.status === 'ready') updater.installUpdate();
        else void updater.checkForUpdates({ manual: true }).then(() => sendState(tracker.snapshot()));
      }
    },
    { type: 'separator' },
    {
      label: 'Quit EmpTrack',
      click: () => {
        quitting = true;
        app.quit();
      }
    }
  ]));
}

function createTray() {
  tray = new Tray(iconImage().resize({ width: 16, height: 16 }));
  tray.on('click', showWindow);
  updateTray(currentState());
}

function registerIpc() {
  ipcMain.handle('state:get', () => currentState());
  ipcMain.handle('auth:login', (_event, payload) => tracker.login(payload.email, payload.password));
  ipcMain.handle('auth:logout', () => tracker.logout());
  ipcMain.handle('clock:in', () => tracker.clockIn());
  ipcMain.handle('clock:out', () => tracker.clockOut());
  ipcMain.handle('clock:break-start', () => tracker.startBreak());
  ipcMain.handle('clock:break-end', () => tracker.endBreak());
  ipcMain.handle('updates:check', async () => {
    await updater.checkForUpdates({ manual: true });
    return currentState();
  });
  ipcMain.handle('updates:install', () => {
    updater.installUpdate();
    return currentState();
  });
}

app.whenReady().then(async () => {
  tracker = new Tracker(sendState);
  updater.startUpdater({
    getClockStatus: () => tracker.clockStatus,
    onChange: () => sendState(tracker.snapshot()),
    onBeforeInstall: () => {
      quitting = true;
    }
  });
  registerIpc();
  createWindow();
  createTray();
  startLocalServer(tracker);
  await tracker.start();

  if (Notification.isSupported()) {
    new Notification({
      title: 'EmpTrack Desktop',
      body: 'The desktop agent is running in the tray.'
    }).show();
  }
});

app.on('second-instance', showWindow);
app.on('before-quit', () => {
  quitting = true;
  updater.stopUpdater();
  tracker?.stopPresence();
  tracker?.clearTimers();
});
app.on('window-all-closed', event => {
  event.preventDefault();
});
