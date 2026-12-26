// Server contoh untuk pengembang, hanya loopback. Tanpa dependensi npm.
// node Docs/preview-server.cjs
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const prefix = '/api/community/v1/';
const routes = new Map([
  ['/health', 'health'],
  ['/api/web/v1/status', 'status'],
  ['/api/web/v1/launcher', 'launcher_version'],
  ['/api/web/v1/changelog', 'changelog'],
  ['/api/web/v1/rankings', 'rankings'],
  ['/api/web/v1/results', 'results'],
  ['/api/web/v1/lobbies', 'lobbies']
]);
for (const name of ['live','competitions','leaderboards','myclub/pvp','myclub/vscom'])
  routes.set(prefix + name, name);
const port = Number(process.argv[2] || 18418);
const server = http.createServer((req, res) => {
  const name = routes.get(req.url);
  if (req.method !== 'GET' || !name) { res.writeHead(404); res.end(); return; }
  const data = JSON.parse(fs.readFileSync(path.join(__dirname, 'examples', name + '.json'), 'utf8'));
  if (name === 'status') data.checked_at = new Date().toISOString();
  res.writeHead(200, {'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store'});
  res.end(JSON.stringify(data));
});
server.listen(port, '127.0.0.1', () => console.log('DATA CONTOH | http://127.0.0.1:' + port));
