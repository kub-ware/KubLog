import { test } from 'node:test';
import assert from 'node:assert/strict';
import dgram from 'node:dgram';
import { mkdtemp, readFile, readdir, rm } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { parseSyslog, safe } from '../src/syslog.js';
import { listen } from '../src/server.js';

test('RFC3164 priority, timestamp and host', () => {
  const e = parseSyslog(Buffer.from('<34>Oct 11 22:14:15 router sshd: login'), '127.0.0.1');
  assert.equal(e.facility, 4); assert.equal(e.severity, 2);
  assert.equal(e.hostname, 'router'); assert.equal(e.message, 'sshd: login');
});
test('RFC5424 preserves structured data and Unicode', () => {
  const e = parseSyslog(Buffer.from('<165>1 2026-11-02T12:00:00Z router app 12 ID [meta x="a"] Grüße'), '::1');
  assert.equal(e.app, 'app'); assert.equal(e.severity, 5);
  assert.equal(e.message, '[meta x="a"] Grüße');
});
test('invalid priority stays raw; terminal escape sequences are removed', () => {
  assert.equal(parseSyslog(Buffer.from('<999>bad'), 'x').severity, null);
  assert.equal(safe('\x1b[2Jhello\n\x1b]0;title\x07world'), 'hello world');
});
test('real UDP receipt is persisted as JSONL before notification', async () => {
  const dir = await mkdtemp(path.join(os.tmpdir(), 'kublog-'));
  let server;
  const client = dgram.createSocket('udp4');
  try {
    let resolveEntry;
    const received = new Promise(resolve => { resolveEntry = resolve; });
    server = await listen({ host: '127.0.0.1', port: 0, logDir: dir, onEntry: resolveEntry });
    client.send('<14>test message', server.address.port, '127.0.0.1');
    const entry = await Promise.race([received, new Promise((_, reject) => {
      const t = setTimeout(() => reject(new Error('UDP timeout')), 3000); t.unref();
    })]);
    await server.close(); server = null;
    const files = await readdir(dir);
    const saved = JSON.parse((await readFile(path.join(dir, files[0]), 'utf8')).trim());
    assert.deepEqual(saved, entry); assert.equal(saved.message, 'test message');
  } finally { client.close(); if (server) await server.close(); await rm(dir, { recursive: true, force: true }); }
});
