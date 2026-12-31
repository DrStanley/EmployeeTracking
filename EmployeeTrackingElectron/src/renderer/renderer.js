const loginView = document.getElementById('login-view');
const homeView = document.getElementById('home-view');
const title = document.getElementById('title');
const statusPill = document.getElementById('status-pill');
const banner = document.getElementById('banner');
const envLine = document.getElementById('env-line');
const emailInput = document.getElementById('email');
const passwordInput = document.getElementById('password');
const loginBtn = document.getElementById('login-btn');
const logoutBtn = document.getElementById('logout-btn');
const clockInBtn = document.getElementById('clock-in-btn');
const clockOutBtn = document.getElementById('clock-out-btn');
const breakBtn = document.getElementById('break-btn');
const timerEl = document.getElementById('timer');
const clockLine = document.getElementById('clock-line');
const userLine = document.getElementById('user-line');
const currentApp = document.getElementById('current-app');
const idleState = document.getElementById('idle-state');
const frameCount = document.getElementById('frame-count');
const lastCapture = document.getElementById('last-capture');
const deviceLine = document.getElementById('device-line');
const queueCount = document.getElementById('queue-count');
const versionLine = document.getElementById('version-line');
const updateLine = document.getElementById('update-line');
const checkUpdateBtn = document.getElementById('check-update-btn');
const installUpdateBtn = document.getElementById('install-update-btn');

let latest = null;

function formatDuration(startedAt) {
  if (!startedAt) return '0h 0m';
  const diffMs = Date.now() - parseInstant(startedAt).getTime();
  const hours = Math.max(0, Math.floor(diffMs / 3600000));
  const mins = Math.max(0, Math.floor((diffMs % 3600000) / 60000));
  return `${hours}h ${mins}m`;
}

function parseInstant(value) {
  const text = String(value);
  const normalized = /Z$|[+-]\d{2}:\d{2}$/.test(text) ? text : `${text}Z`;
  return new Date(normalized);
}

function formatTime(value) {
  if (!value) return '—';
  const date = parseInstant(value);
  if (Number.isNaN(date.getTime())) return '—';
  const offset = latest?.windowsOffsetMinutes;
  if (typeof offset === 'number') {
    const shifted = new Date(date.getTime() + offset * 60000);
    let hours = shifted.getUTCHours();
    const minutes = String(shifted.getUTCMinutes()).padStart(2, '0');
    const suffix = hours >= 12 ? 'PM' : 'AM';
    hours = hours % 12 || 12;
    return `${hours}:${minutes} ${suffix}`;
  }
  return date.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });
}

function setBanner(state) {
  const text = state.error || state.notice;
  banner.textContent = text || '';
  banner.classList.toggle('hidden', !text);
  banner.classList.toggle('notice', !state.error && !!state.notice);
}

function renderUpdate(state) {
  const update = state.update || {};
  versionLine.textContent = `Version ${update.currentVersion || '—'}`;
  updateLine.textContent = update.message || '';
  const busy = update.status === 'checking' || update.status === 'downloading' || update.status === 'installing';
  checkUpdateBtn.disabled = busy || update.status === 'disabled';
  checkUpdateBtn.textContent = update.status === 'checking'
    ? 'Checking…'
    : update.status === 'downloading'
      ? `Downloading ${update.progress || 0}%`
      : 'Check for updates';
  const canInstall = update.status === 'ready';
  installUpdateBtn.classList.toggle('hidden', !canInstall);
  installUpdateBtn.disabled = !canInstall || state.clockStatus !== 'clocked-out';
}

function render(state) {
  latest = state;
  const signedIn = !!state.signedIn;
  loginView.classList.toggle('hidden', signedIn);
  homeView.classList.toggle('hidden', !signedIn);
  title.textContent = signedIn ? (state.user?.fullName || 'On the clock') : 'Sign in';
  if (envLine) envLine.textContent = `Production · ${state.apiUrl}`;
  setBanner(state);
  renderUpdate(state);

  if (!signedIn) {
    statusPill.textContent = 'Signed out';
    statusPill.className = 'pill out';
    loginBtn.disabled = !!state.busy;
    return;
  }

  userLine.textContent = `${state.user?.email || ''} · ${(state.user?.roles || []).join(', ')}`;
  currentApp.textContent = state.currentApp || '—';
  idleState.textContent = state.idle ? 'Yes' : 'No';
  frameCount.textContent = String(state.frameCount || 0);
  lastCapture.textContent = formatTime(state.lastCaptureAt);
  deviceLine.textContent = state.device ? `${state.device.hostname} · ${state.device.platform}` : '—';
  queueCount.textContent = String(state.queued || 0);

  const status = state.clockStatus;
  if (status === 'clocked-in') {
    statusPill.textContent = 'Clocked in';
    statusPill.className = 'pill in';
    clockLine.textContent = `Started ${formatTime(state.clockedInAt)}`;
    timerEl.textContent = formatDuration(state.clockedInAt);
  } else if (status === 'on-break') {
    statusPill.textContent = 'On break';
    statusPill.className = 'pill break';
    clockLine.textContent = `Break started ${formatTime(state.breakStartedAt)}`;
    timerEl.textContent = formatDuration(state.breakStartedAt);
  } else {
    statusPill.textContent = 'Clocked out';
    statusPill.className = 'pill out';
    clockLine.textContent = state.canTrack ? 'Ready to clock in' : 'This account cannot clock in';
    timerEl.textContent = '0h 0m';
  }

  clockInBtn.classList.toggle('hidden', status !== 'clocked-out');
  clockOutBtn.classList.toggle('hidden', status === 'clocked-out');
  breakBtn.classList.toggle('hidden', status === 'clocked-out');
  breakBtn.textContent = status === 'on-break' ? 'End break' : 'Start break';

  const blocked = !!state.busy || !state.canTrack;
  clockInBtn.disabled = blocked;
  clockOutBtn.disabled = !!state.busy;
  breakBtn.disabled = !!state.busy;
  logoutBtn.disabled = !!state.busy;
}

loginBtn.addEventListener('click', () => {
  window.emptrack.login({
    email: emailInput.value.trim(),
    password: passwordInput.value
  });
});

logoutBtn.addEventListener('click', () => window.emptrack.logout());
clockInBtn.addEventListener('click', () => window.emptrack.clockIn());
clockOutBtn.addEventListener('click', () => window.emptrack.clockOut());
breakBtn.addEventListener('click', () => {
  if (latest?.clockStatus === 'on-break') window.emptrack.endBreak();
  else window.emptrack.startBreak();
});
checkUpdateBtn.addEventListener('click', () => window.emptrack.checkForUpdates());
installUpdateBtn.addEventListener('click', () => window.emptrack.installUpdate());

window.emptrack.onState(render);
window.emptrack.getState().then(render);
setInterval(() => {
  if (latest?.clockStatus === 'clocked-in') timerEl.textContent = formatDuration(latest.clockedInAt);
  if (latest?.clockStatus === 'on-break') timerEl.textContent = formatDuration(latest.breakStartedAt);
}, 1000);
