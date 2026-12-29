The website download links serve the versioned installer from this folder, currently `EmpTrack-Desktop-Setup-1.0.0.exe`.

Build it from the desktop project:

```bash
cd EmployeeTrackingElectron
npm install
npm run dist
```

`npm run dist` names the installer from the version in `EmployeeTrackingElectron/package.json` and updates the Angular download links to that file.
