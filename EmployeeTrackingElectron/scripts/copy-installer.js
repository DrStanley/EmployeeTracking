const fs = require('fs');
const path = require('path');

const pkg = require('../package.json');
const fileName = `EmpTrack-Desktop-Setup-${pkg.version}.exe`;
const source = path.join(__dirname, '..', 'dist', fileName);
const destDir = path.join(__dirname, '..', '..', 'employee-tracking-app', 'src', 'assets', 'downloads');
const dest = path.join(destDir, fileName);
const envFiles = [
  path.join(__dirname, '..', '..', 'employee-tracking-app', 'src', 'environments', 'environment.ts'),
  path.join(__dirname, '..', '..', 'employee-tracking-app', 'src', 'environments', 'environment.prod.ts')
];

if (!fs.existsSync(source)) {
  throw new Error(`Installer not found at ${source}`);
}

fs.mkdirSync(destDir, { recursive: true });
for (const existing of fs.readdirSync(destDir)) {
  if (/^EmpTrack-Desktop-Setup.*\.exe$/i.test(existing) && existing !== fileName) {
    fs.unlinkSync(path.join(destDir, existing));
  }
}
fs.copyFileSync(source, dest);

for (const envFile of envFiles) {
  const current = fs.readFileSync(envFile, 'utf8');
  const updated = current
    .replace(/desktopDownloadUrl:\s*'[^']*'/, `desktopDownloadUrl: 'assets/downloads/${fileName}'`)
    .replace(/desktopDownloadName:\s*'[^']*'/, `desktopDownloadName: '${fileName}'`);
  fs.writeFileSync(envFile, updated);
}

console.log(`Copied installer to ${dest}`);
