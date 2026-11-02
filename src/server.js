import dgram from 'node:dgram';
import { mkdir, open } from 'node:fs/promises';
import path from 'node:path';
import { parseSyslog } from './syslog.js';

export async function listen({ host = '0.0.0.0', port = 5514, logDir = 'logs', onEntry = () => {}, onError = () => {} } = {}) {
  await mkdir(logDir, { recursive: true });
  const socket = dgram.createSocket(host.includes(':') ? 'udp6' : 'udp4');
  let pending = Promise.resolve();
  let closing = false;
  let failure;
  socket.on('message', (buffer, remote) => {
    if (closing || failure) return;
    const entry = parseSyslog(buffer, remote.address);
    pending = pending.then(async () => {
      const file = path.join(logDir, `kublog-${entry.receivedAt.slice(0, 10)}.jsonl`);
      const handle = await open(file, 'a');
      try { await handle.writeFile(JSON.stringify(entry) + '\n'); }
      finally { await handle.close(); }
      onEntry(entry);
    }).catch(error => { failure = error; onError(error); });
  });
  try {
    await new Promise((resolve, reject) => {
      socket.once('error', reject);
      socket.bind(port, host, () => { socket.removeListener('error', reject); resolve(); });
    });
  } catch (error) {
    socket.close();
    throw error;
  }
  socket.on('error', onError);
  return {
    address: socket.address(),
    async close() {
      closing = true;
      await new Promise(resolve => socket.close(resolve));
      await pending;
      if (failure) throw failure;
    }
  };
}

