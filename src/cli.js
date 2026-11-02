import readline from 'node:readline';
import { listen } from './server.js';
import { safe, severities } from './syslog.js';

const help = `KubLog 0.1.0 - Syslog im Terminal

Start: node src/cli.js [--host 0.0.0.0] [--port 5514] [--log-dir logs] [--plain]

UDP-Empfang; IPv4 und IPv6 (mit --host ::). JSONL-Dateien pro UTC-Tag.
Tasten: P Pause | / Filter | S Schweregrad | C Ansicht leeren | Q Beenden
Filter mit Enter bestaetigen, Escape abbrechen. Strg+C beendet sauber.
--plain schreibt Zeilen ohne interaktive Ansicht (auch bei umgeleiteter Ausgabe).
`;
const options = { host: '0.0.0.0', port: 5514, logDir: 'logs' };
let plain = !process.stdout.isTTY || !process.stdin.isTTY;
try {
  const args = process.argv.slice(2);
  for (let i = 0; i < args.length; i++) {
    const arg = args[i];
    if (arg === '--help' || arg === '-h') { console.log(help); process.exit(0); }
    if (arg === '--plain') { plain = true; continue; }
    if (!['--host', '--port', '--log-dir'].includes(arg) || !args[i + 1] || args[i + 1].startsWith('--'))
      throw new Error(`Ungueltiges Argument: ${arg}. Siehe --help.`);
    const value = args[++i];
    if (arg === '--port') {
      if (!/^\d+$/.test(value) || Number(value) < 1 || Number(value) > 65535) throw new Error('Port muss zwischen 1 und 65535 liegen.');
      options.port = Number(value);
    } else options[arg === '--host' ? 'host' : 'logDir'] = value;
  }
} catch (error) { console.error(error.message); process.exit(1); }

let entries = [], total = 0, paused = false, filter = '', maxSeverity = 7, editing = false, draft = '';
let dirty = true, stopping = false, server, timer;
const colors = [91, 91, 91, 31, 33, 36, 32, 90];
function line(entry) {
  return `${entry.receivedAt.slice(11, 19)} ${String(entry.severity === null ? 'RAW' : severities[entry.severity]).padEnd(6)} ${entry.source} ${entry.hostname} ${entry.app} ${entry.message}`;
}
function render() {
  if (plain || !dirty || (paused && !editing)) return;
  dirty = false;
  const width = Math.max(1, process.stdout.columns || 80);
  const height = Math.max(5, process.stdout.rows || 24);
  const clip = value => safe(value).slice(0, Math.max(0, width - 1));
  const visible = entries.filter(e => (e.severity === null || e.severity <= maxSeverity) && safe(line(e)).toLowerCase().includes(filter.toLowerCase()));
  const rows = [ ` KUBLOG | UDP ${options.host}:${options.port} | ${total} empfangen ${paused ? '| PAUSE' : '| LIVE'}`,
    ` Filter: ${filter || '*'} | Schweregrad: ${severities[maxSeverity]} und hoeher | P Pause / Filter S Level C Leeren Q Ende`,
    '-'.repeat(Math.min(width - 1, 160)) ];
  const tail = visible.slice(-Math.max(1, height - 5));
  let screen = rows.map(clip).join('\n') + '\n';
  for (const e of tail) screen += `\x1b[${colors[e.severity] || 37}m${clip(line(e))}\x1b[0m\n`;
  screen += '\n' + clip(editing ? `Suche: ${draft}_` : `Protokoll: ${pathLabel()} | Puffer: ${entries.length}/2000`);
  process.stdout.write('\x1b[H\x1b[2J' + screen);
}
function pathLabel() { return options.logDir; }
function restore() {
  if (!plain) { process.stdin.setRawMode(false); process.stdin.pause(); process.stdout.write('\x1b[?25h\x1b[?1049l'); }
}
async function stop(error) {
  if (stopping) return;
  stopping = true;
  clearInterval(timer);
  try { if (server) await server.close(); } catch (e) { error ||= e; }
  restore();
  if (error) { console.error(`KubLog: ${error.message}`); process.exitCode = 1; }
}
try {
  server = await listen({ ...options, onEntry(entry) {
    total++;
    if (plain) console.log(safe(line(entry)));
    else { entries.push(entry); if (entries.length > 2000) entries.shift(); dirty = true; }
  }, onError: error => { void stop(error); } });
  if (plain) console.error(`KubLog lauscht auf UDP ${options.host}:${options.port}; Logs: ${options.logDir}`);
  else {
    process.stdout.write('\x1b[?1049h\x1b[?25l');
    readline.emitKeypressEvents(process.stdin);
    process.stdin.setRawMode(true);
    process.stdin.resume();
    process.stdin.on('keypress', (text, key = {}) => {
      if (key.ctrl && key.name === 'c') return void stop();
      if (editing) {
        if (key.name === 'escape') editing = false;
        else if (key.name === 'return') { filter = draft; editing = false; }
        else if (key.name === 'backspace') draft = draft.slice(0, -1);
        else if (text && !key.ctrl && !key.meta) draft += safe(text);
      } else {
        switch (key.name) {
          case 'q': return void stop();
          case 'p': paused = !paused; break;
          case 's': maxSeverity = (maxSeverity + 1) % 8; break;
          case 'c': entries = []; break;
          default: if (text === '/') { editing = true; draft = filter; }
        }
      }
      dirty = true;
      render();
    });
    process.stdout.on('resize', () => { dirty = true; });
    timer = setInterval(render, 100);
    render();
  }
  process.on('SIGINT', () => { void stop(); });
  process.on('SIGTERM', () => { void stop(); });
} catch (error) { await stop(error); }
