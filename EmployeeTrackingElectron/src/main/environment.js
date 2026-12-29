const { app } = require('electron');

function isProduction() {
  return app.isPackaged;
}

function loadEnvironment() {
  return isProduction()
    ? require('../environments/environment.prod')
    : require('../environments/environment');
}

module.exports = { loadEnvironment, isProduction };
