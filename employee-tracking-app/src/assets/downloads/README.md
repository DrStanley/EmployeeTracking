The website download links serve the versioned installer from this folder, currently `EmpTrack-Desktop-Setup-1.0.1.exe`.

Build it from the desktop project:

```bash
cd EmployeeTrackingElectron
npm install
npm run dist
```

`npm run dist` names the installer from the version in `EmployeeTrackingElectron/package.json`, copies `latest.yml` and the installer `.blockmap` next to it, and updates the Angular download links to that file. Installed desktop apps read `latest.yml` from this folder to find the newest version.
