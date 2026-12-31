const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('emptrack', {
  getState: () => ipcRenderer.invoke('state:get'),
  login: (payload) => ipcRenderer.invoke('auth:login', payload),
  logout: () => ipcRenderer.invoke('auth:logout'),
  clockIn: () => ipcRenderer.invoke('clock:in'),
  clockOut: () => ipcRenderer.invoke('clock:out'),
  startBreak: () => ipcRenderer.invoke('clock:break-start'),
  endBreak: () => ipcRenderer.invoke('clock:break-end'),
  checkForUpdates: () => ipcRenderer.invoke('updates:check'),
  installUpdate: () => ipcRenderer.invoke('updates:install'),
  onState: (callback) => {
    const listener = (_event, state) => callback(state);
    ipcRenderer.on('state:changed', listener);
    return () => ipcRenderer.removeListener('state:changed', listener);
  }
});
