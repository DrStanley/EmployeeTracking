# EmpTrack Desktop

Electron agent for the Employee Tracking system. It signs in with the same API as the Angular app, clocks the employee in, captures the screen while they are on the clock, and records foreground app names.

The tray icon stays visible the whole time the agent is running.

## What it reads locally

- Primary display snapshot, only while clocked in
- Foreground process name, such as `Excel` or `chrome`
- Keyboard and mouse idle time
- Hostname, OS, and a persisted device id

It does not read keystrokes, clipboard contents, window titles, passwords, or files.

## Setup

1. Confirm the production API is reachable at `https://employee-tracking-api.runasp.net/api`.
2. Install and run the desktop agent:

```bash
cd EmployeeTrackingElectron
npm install
npm start
```

To build the Windows installer used by the website download links:

```bash
cd EmployeeTrackingElectron
npm install
npm run dist
```

That writes `EmpTrack-Desktop-Setup-<version>.exe`, using the version in `package.json`, copies it and the update feed (`latest.yml` and the `.blockmap`) to `employee-tracking-app/src/assets/downloads/`, and updates the Angular download links to that versioned file.

Installed copies of EmpTrack Desktop 1.0.1 and later check `https://employeetracking2.netlify.app/assets/downloads/latest.yml` on startup and every 4 hours. When a newer version is published with the website, the app downloads it and restarts to install it after the employee is clocked out. Version 1.0.0 does not include this updater, so that first upgrade still uses the website installer.

The agent always calls the production API at `https://employee-tracking-api.runasp.net/api`.

The agent stays signed in until you choose Sign out. Screen snapshots stay on this computer and upload as one zip when you clock out.

Set ImageKit keys in the API `ScreenCapture:ImageKit` section (`PublicKey`, `PrivateKey`, `UrlEndpoint`). The API uploads those snapshots with the official ImageKit C# SDK. Until the private key is present, snapshots are stored on the API machine.

Sign in with an Employee or Manager account. Admin accounts can open the agent but cannot clock in.

## Clock-in flow

1. Sign in. The agent registers this computer and starts a local bridge on `127.0.0.1:47821`.
2. Keep the agent running. The web app can clock in only when this local agent signs a server challenge.
3. Clock in. If screen capture is enabled in admin policies, the agent takes a snapshot immediately and then on the configured interval.
3. While clocked in, app sessions are posted to `/api/activity` with `source: System`.
4. Clock out. The agent flushes the current app session and schedules the screen review.

Closing the window hides it to the tray. Use **Quit EmpTrack** in the tray menu to exit.

## Config

`src/environments/environment.prod.js` holds the production API URL. `config.json` holds sampling intervals.
