export const severities = ['EMERG', 'ALERT', 'CRIT', 'ERROR', 'WARN', 'NOTICE', 'INFO', 'DEBUG'];

// Remove terminal control sequences, including OSC hyperlinks and C1 controls.
export function safe(value) {
  return String(value).replace(/\x1b\][^\x07\x1b]*(?:\x07|\x1b\\)/g, '')
    .replace(/\x1b\[[0-?]*[ -/]*[@-~]/g, '')
    .replace(/[\x00-\x1f\x7f-\x9f]/g, ' ');
}

export function parseSyslog(buffer, address, now = new Date()) {
  const raw = buffer.toString('utf8');
  const entry = { receivedAt: now.toISOString(), source: address, facility: null,
    severity: null, hostname: '', app: '', timestamp: '', message: raw, raw };
  const priority = raw.match(/^<(\d{1,3})>/);
  if (!priority || Number(priority[1]) > 191) return entry;
  const pri = Number(priority[1]);
  entry.facility = Math.floor(pri / 8);
  entry.severity = pri % 8;
  const body = raw.slice(priority[0].length);
  // RFC 5424: retain structured data in message so no incoming data is lost.
  const modern = body.match(/^1 (\S+) (\S+) (\S+) (\S+) (\S+) ([\s\S]*)$/);
  if (modern) {
    Object.assign(entry, { timestamp: modern[1], hostname: modern[2], app: modern[3],
      procid: modern[4], msgid: modern[5], message: modern[6] });
    return entry;
  }
  const legacy = body.match(/^([A-Z][a-z]{2}\s+\d{1,2} \d{2}:\d{2}:\d{2}) (\S+) ([\s\S]*)$/);
  if (legacy) Object.assign(entry, { timestamp: legacy[1], hostname: legacy[2], message: legacy[3] });
  else entry.message = body;
  return entry;
}
