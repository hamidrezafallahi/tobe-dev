// Builds a single self-contained index.html from shell.html + screens.css + page scripts.
// Usage: node build.js   (run inside design/prototype)
const fs = require('fs'), path = require('path');
const dir = __dirname;
const read = f => fs.readFileSync(path.join(dir, f), 'utf8');
let html = read('shell.html');
html = html.replace('<link rel="stylesheet" href="screens.css">', () => `<style>\n${read('screens.css')}\n</style>`);
html = html.replace(/<script src="([\w-]+\.js)"><\/script>/g, (_, f) => `<script>\n${read(f)}\n</script>`);
const out = `<!doctype html>\n<html lang="en">\n<head>\n<meta charset="utf-8">\n<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">\n${html}\n</html>\n`;
fs.writeFileSync(path.join(dir, 'index.html'), out);
console.log('index.html written,', Math.round(out.length / 1024), 'KB');
