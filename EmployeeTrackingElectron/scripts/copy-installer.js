const fs = require('fs');
const path = require('path');

const pkg = require('../package.json');
const fileName = `EmpTrack-Desktop-Setup-${pkg.version}.exe`;
const distDir = path.join(__dirname, '..', pkg.build?.directories?.output || 'dist-release');
const source = path.join(distDir, fileName);
const latestSource = path.join(distDir, 'latest.yml');
const blockmapSource = `${source}.blockmap`;
const destDir = path.join(__dirname, '..', '..', 'employee-tracking-app', 'src', 'assets', 'downloads');
const dest = path.join(destDir, fileName);
const envFiles = [
  path.join(__dirname, '..', '..', 'employee-tracking-app', 'src', 'environments', 'environment.ts'),
  path.join(__dirname, '..', '..', 'employee-tracking-app', 'src', 'environments', 'environment.prod.ts')
];
const readmeFile = path.join(destDir, 'README.md');

if (!fs.existsSync(source)) {
  throw new Error(`Installer not found at ${source}`);
}
if (!fs.existsSync(latestSource)) {
  throw new Error(`Update feed not found at ${latestSource}`);
}

fs.mkdirSync(destDir, { recursive: true });
for (const existing of fs.readdirSync(destDir)) {
  if (/^EmpTrack-Desktop-Setup.*\.exe(\.blockmap)?$/i.test(existing) && existing !== fileName && existing !== `${fileName}.blockmap`) {
    fs.unlinkSync(path.join(destDir, existing));
  }
}
fs.copyFileSync(source, dest);
fs.copyFileSync(latestSource, path.join(destDir, 'latest.yml'));
if (fs.existsSync(blockmapSource)) {
  fs.copyFileSync(blockmapSource, path.join(destDir, `${fileName}.blockmap`));
}

for (const envFile of envFiles) {
  const current = fs.readFileSync(envFile, 'utf8');
  const updated = current
    .replace(/desktopDownloadUrl:\s*'[^']*'/, `desktopDownloadUrl: 'assets/downloads/${fileName}'`)
    .replace(/desktopDownloadName:\s*'[^']*'/, `desktopDownloadName: '${fileName}'`);
  fs.writeFileSync(envFile, updated);
}

if (fs.existsSync(readmeFile)) {
  const readme = fs.readFileSync(readmeFile, 'utf8')
    .replace(/EmpTrack-Desktop-Setup-[0-9.]+\.exe/g, fileName);
  fs.writeFileSync(readmeFile, readme);
}

console.log(`Copied installer and update feed to ${destDir}`);
