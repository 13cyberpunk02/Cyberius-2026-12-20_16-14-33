const http = require('http'), fs = require('fs'), path = require('path');
const dir = process.argv[2]; const outDir = path.join(dir, 'png'); fs.mkdirSync(outDir, { recursive: true });
let got = 0;
http.createServer((req, res) => {
  console.log(req.method, req.url);
  if (req.method === 'GET') { res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' }); res.end(fs.readFileSync(path.join(dir, 'signs.html'))); return; }
  let body = ''; req.on('data', d => body += d); req.on('end', () => {
    const [name, data] = body.split('=');
    if (name === 'err') { console.log('PAGE ERROR', decodeURIComponent(data)); res.end('ok'); return; }
    if (name === 'done') { console.log('DONE', got); res.end('ok'); setTimeout(() => process.exit(0), 100); return; }
    fs.writeFileSync(path.join(outDir, name + '.png'), Buffer.from(data.replace(/^data:image\/png;base64,/, ''), 'base64'));
    got++; console.log('saved', name); res.end('ok');
  });
}).listen(8731, '127.0.0.1', () => console.log('listening'));
setTimeout(() => { console.log('TIMEOUT'); process.exit(1); }, 60000);
