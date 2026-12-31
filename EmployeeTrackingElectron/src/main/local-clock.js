const { execFileSync } = require('child_process');

let cachedOffset = null;
let cachedAt = 0;

function osUtcOffsetMinutes() {
  if (cachedOffset !== null && Date.now() - cachedAt < 30 * 60 * 1000) {
    return cachedOffset;
  }

  if (process.platform === 'win32') {
    try {
      const output = execFileSync(
        'powershell.exe',
        [
          '-NoProfile',
          '-NonInteractive',
          '-Command',
          '[int][TimeZoneInfo]::Local.GetUtcOffset([DateTime]::UtcNow).TotalMinutes'
        ],
        { timeout: 4000, windowsHide: true, encoding: 'utf8' }
      );
      const parsed = parseInt(String(output).trim(), 10);
      if (!Number.isNaN(parsed)) {
        cachedOffset = parsed;
        cachedAt = Date.now();
        return cachedOffset;
      }
    } catch {
      // Fall back to the runtime offset if Windows cannot report the taskbar clock.
    }
  }

  cachedOffset = -new Date().getTimezoneOffset();
  cachedAt = Date.now();
  return cachedOffset;
}

module.exports = { osUtcOffsetMinutes };
