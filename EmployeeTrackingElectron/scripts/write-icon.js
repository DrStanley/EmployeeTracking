const fs = require('fs');
const path = require('path');
const { createAppIconPng } = require('../src/main/icon');

const outDir = path.join(__dirname, '..', 'build');
fs.mkdirSync(outDir, { recursive: true });
fs.writeFileSync(path.join(outDir, 'icon.png'), createAppIconPng(256));
