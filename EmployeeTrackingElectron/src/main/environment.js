function isProduction() {
  return true;
}

function loadEnvironment() {
  return require('../environments/environment.prod');
}

module.exports = { loadEnvironment, isProduction };
