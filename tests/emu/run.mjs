// Run a CalcForth RP2040 UF2 in rp2040js with stand-ins for the PicoCalc's
// keyboard controller (I2C1 0x1F) and PSRAM (GP20 CS, GP21 SCK, GP2 SI, GP3 SO),
// type the lines of a script into UART0 and print what comes back.
// usage: node run.mjs <dir with node_modules/rp2040js> <bootrom.ts> <image.uf2> <script> [seconds]
// (tests/emu/run.sh sets it up and runs the checks; see tests/emu/README.md)
// env: BIOS=0x16 (0 = a BIOS before 1.6)  STALE_US=500 (a read sooner than this after
//      the request gets the previous answer)  READY_AFTER=n  KEYS=...
//      PSRAM=0 (no chip)  PSRAM_LAG=n (answer n clocks late)
import { readFileSync } from 'fs';
import { createRequire } from 'module';
const [,, libdir, bootromPath, imagePath, scriptPath, secs] = process.argv;
const require = createRequire(libdir + '/');
const { Simulator, ConsoleLogger, LogLevel } = require('rp2040js');

const words = readFileSync(bootromPath, 'utf8').match(/0x[0-9a-fA-F]{8}/g).map((h) => parseInt(h, 16) >>> 0);
const sim = new Simulator();
const mcu = sim.rp2040;
mcu.logger = new ConsoleLogger(LogLevel.Error);
mcu.loadBootrom(new Uint32Array(words));
const uf2 = readFileSync(imagePath);
for (let off = 0; off + 512 <= uf2.length; off += 512) {
  const b = uf2.subarray(off, off + 512);
  const dv = new DataView(b.buffer, b.byteOffset, 512);
  if (dv.getUint32(0, true) !== 0x0a324655) continue;
  mcu.flash.set(b.subarray(32, 32 + dv.getUint32(16, true)), dv.getUint32(12, true) - 0x10000000);
}
const nowUs = () => sim.clock.nanos / 1000;
const { attachLCD } = await import('./vlcd.mjs');
const shot = attachLCD(mcu);
let out = '';
// a line is fed after a prompt, or (for lines that [IF] and [ELSE] skip, which get no prompt) once
// the firmware has echoed the last line, so nothing is typed ahead while the firmware is busy
let lastLine = '', echoSince = '';
const lastEchoed = () => { const t = lastLine.trim(); return !t || echoSince.includes(t.slice(-16)); };
let win = '', seenEnd = false; const END = process.env.END || '';
mcu.uart[0].onByte = (v) => { echoSince = (echoSince + String.fromCharCode(v)).slice(-600); win = (win + String.fromCharCode(v)).slice(-400); if (END && new RegExp(END).test(win)) seenEnd = true; out += String.fromCharCode(v); if (out.length > 20000) out = out.slice(-4000); lastOut = Date.now(); process.stdout.write(String.fromCharCode(v)); };
const lines = readFileSync(scriptPath, 'utf8').split('\n');
let li = 0, lastFeed = 0;
const pending = [];
const FEED = Number(process.env.FEED || 4), FEEDMS = Number(process.env.FEEDMS || 5), IDLE = Number(process.env.IDLE || 0);
let lastOut = Date.now();
setInterval(() => { for (let k = 0; k < FEED && pending.length; k++) mcu.uart[0].feedByte(pending.shift().charCodeAt(0)); }, FEEDMS);

// ---- keyboard controller, after the PicoCalc BIOS: a write [reg] or [reg|0x80, v]
// prepares the answer when its STOP arrives, and a read returns it.
const stats = { requests: 0, reads: 0, stale: 0, nacks: 0 };
{
  const i2c = mcu.i2c[1];
  const bios = Number(process.env.BIOS ?? 0x16);
  const staleUs = Number(process.env.STALE_US ?? 500);
  const readyAfter = Number(process.env.READY_AFTER || 0);
  const regs = { 0x05: 200, 0x0a: 30, 0x0b: 87 };
  const keyq = [];
  let keysQueued = false, attempts = 0, wbuf = [], answer = [0, 0], prevAnswer = [0, 0], tStop = 0;
  let mode = 0, rbytes = [];
  i2c.onStart = () => i2c.completeStart();
  i2c.onConnect = (addr, m) => {
    if (addr !== 0x1f) { i2c.completeConnect(false); return; }
    if (attempts++ < readyAfter) { stats.nacks++; i2c.completeConnect(false); return; }
    mode = m;
    if (m === 0) wbuf = [];
    else {
      stats.reads++;
      const fresh = nowUs() - tStop >= staleUs;
      if (!fresh) stats.stale++;
      rbytes = (fresh ? answer : prevAnswer).slice();
    }
    i2c.completeConnect(true);
  };
  i2c.onWriteByte = (v) => { wbuf.push(v); i2c.completeWrite(true); };
  i2c.onReadByte = () => i2c.completeRead(rbytes.length ? rbytes.shift() : 0);
  i2c.onStop = () => {
    if (mode === 0 && wbuf.length) {
      stats.requests++;
      const w = wbuf[0] & 0x80, reg = wbuf[0] & 0x7f;
      prevAnswer = answer;
      if (reg === 0x01) answer = [0, bios];
      else if (reg === 0x09) {
        if (!keysQueued && process.env.KEYS && out.includes('GO-KEYS')) {
          keysQueued = true;
          for (const ch of process.env.KEYS.replace(/\\r/g, '\r')) {
            const c = ch === '\r' ? 0x0a : ch.charCodeAt(0);
            keyq.push([1, c], [3, c]);
          }
        }
        answer = keyq.length ? keyq.shift() : [0, 0];
      } else if (reg in regs) {
        if (w && wbuf.length > 1) regs[reg] = wbuf[1];
        answer = [reg, regs[reg]];
      } else if (reg === 0x0e) answer = bios >= 0x14 ? [reg, 1] : [0, 0];
      else answer = [0, 0];
      tStop = nowUs();
    }
    i2c.completeStop();
  };
}

// ---- APS6404 PSRAM in SPI mode: 0x9F Read ID, 0x0B Fast Read, 0x03 Read, 0x02 Write
const pstats = { tx: 0, maxCsUs: 0 };
if (process.env.PSRAM !== '0') {
  const mem = new Uint8Array(8 << 20);
  const g = mcu.gpio, CS = 20, SCK = 21, SI = 2, SO = 3;
  const lag = Number(process.env.PSRAM_LAG || 0);
  const id = [0x0d, 0x5d, 0x52, 0x21, 0x9a, 0x6b, 0x2c, 0x47];
  let sel = false, n = 0, cmd = 0, addr = 0, inb = 0, csAt = 0;
  g[SO].setInputValue(true);
  const bitAt = (k) => { // the k-th answer bit after the request
    if (cmd === 0x9f) return (id[(k >> 3) & 7] >> (7 - (k & 7))) & 1;
    const a = (addr + (k >> 3)) & 0x7fffff;
    return (mem[a] >> (7 - (k & 7))) & 1;
  };
  g[CS].addListener((st) => {
    if (st === 0 && !sel) { sel = true; n = 0; cmd = 0; addr = 0; csAt = nowUs(); pstats.tx++; }
    else if (st !== 0 && sel) {
      sel = false;
      pstats.maxCsUs = Math.max(pstats.maxCsUs, nowUs() - csAt);
      if (process.env.PSRAM_LOG && nowUs() - csAt > 100) console.log(`\n[psram: CS low ${(nowUs() - csAt).toFixed(1)} us from ${(csAt / 1e6).toFixed(4)} s, ${n} clocks, cmd ${cmd.toString(16)}]`);
      g[SO].setInputValue(true);
    }
  });
  g[SCK].addListener((st) => {
    if (!sel) return;
    if (st === 1) { // rising: take a bit
      const bit = g[SI].value === 1 ? 1 : 0;
      n++;
      if (n <= 8) cmd = (cmd << 1) | bit;
      else if (n <= 32) addr = ((addr << 1) | bit) & 0xffffff;
      else if (cmd === 0x02) {
        inb = (inb << 1) | bit;
        if ((n - 32) % 8 === 0) { mem[addr & 0x7fffff] = inb & 0xff; addr++; inb = 0; }
      }
    } else { // falling: the next answer bit
      const first = (cmd === 0x0b ? 40 : cmd === 0x03 || cmd === 0x9f ? 32 : 1e9) + lag;
      g[SO].setInputValue(n >= first ? !!bitAt(n - first) : true);
    }
  });
}

// rp2040js gives a DMA timer's period upside down (X/Y where it should be Y/X): put it right
{
  const dma = mcu.dma, orig = dma.getTimer.bind(dma);
  dma.getTimer = (treq) => {
    const regs = { 0x3b: dma.timer0, 0x3c: dma.timer1, 0x3d: dma.timer2, 0x3e: dma.timer3 };
    if (!(treq in regs)) return orig(treq);
    const x = regs[treq] >>> 16, y = regs[treq] & 0xffff;
    if (!x || !y) return 0;
    return (y / x) * 1e6 / mcu.clkSys;
  };
}
if (process.env.CAPTURE) {   // the levels written to PWM slice 5's compare register
  const { writeFileSync } = await import('fs');
  const cap = [];
  const orig = mcu.writeUint32.bind(mcu);
  mcu.writeUint32 = (addr, v) => { if ((addr >>> 0) === 0x40050070) cap.push(v >>> 0); return orig(addr, v); };
  process.on('exit', () => writeFileSync(process.env.CAPTURE, Buffer.from(new Uint32Array(cap).buffer)));
}
mcu.core.PC = 0x10000000;
const t0 = Date.now();
const limit = (Number(secs) || 60) * 1000;
const report = () => `[emulated ${(nowUs() / 1e6).toFixed(1)} s] [kbd: ${stats.requests} requests, ${stats.reads} reads, ${stats.stale} stale, ${stats.nacks} refused] [psram: ${pstats.tx} transfers, CS low at most ${pstats.maxCsUs.toFixed(1)} us]`;
function pump() {
  const atPrompt = out.endsWith('ok\r\n') || out.endsWith('compiled\r\n') || out.endsWith('tour.\r\n') ||
    (IDLE && li > 0 && pending.length === 0 && Date.now() - lastOut > IDLE && lastEchoed());
  if (li < lines.length && pending.length === 0 && atPrompt && Date.now() - lastFeed > 50) {
    lastLine = lines[li]; echoSince = '';
    pending.push(...(lines[li++] + '\r'));
    lastFeed = Date.now();
    out = ''; // the next prompt must come after this line
    lastOut = Date.now();
  }
  if (li >= lines.length && pending.length === 0 && (END ? seenEnd : out.endsWith('ok\r\n'))) {
    if (process.env.SHOT) shot(process.env.SHOT);
    console.log('\n[script done] ' + report()); process.exit(0);
  }
  if (Date.now() - t0 > limit) { console.log('\n[timeout] ' + report()); process.exit(1); }
  setTimeout(pump, 20);
}
setTimeout(pump, 100);
if (process.env.DMADBG) {
  let n = 0, lastT = 0, same = 0;
  for (const ch of mcu.dma.channels) {
    const orig = ch.transfer;
    ch.transfer = () => {
      n++;
      const t = nowUs();
      if (t === lastT) { if (++same > 200000) { console.log(`\n[dma storm: ch ${ch.index} treq ${ch.treqValue} t ${t} count ${ch.transCount}]`); process.exit(2); } } else { same = 0; lastT = t; }
      orig();
    };
  }
  const origStart = mcu.dma.channels[0].start;
  setInterval(() => console.log(`\n[dma transfers ${n}]`), 2000);
}
if (process.env.SYMS) {
  const syms = readFileSync(process.env.SYMS, 'utf8').trim().split('\n').map((l) => { const [a, , n] = l.split(' '); return [parseInt(a, 16), n]; });
  const sym = (pc) => { let best = '?'; for (const [a, n] of syms) { if (a <= pc) best = n; else break; } return best; };
  setInterval(() => { const pc = mcu.core.PC; console.log(`\n[pc ${pc.toString(16)} ${sym(pc)} lr ${(mcu.core.LR>>>0).toString(16)} ${sym(mcu.core.LR)} ipsr ${mcu.core.IPSR} t ${(nowUs()/1e6).toFixed(3)}]`); }, 1000);
}
sim.execute();

// ---- the hardware words' checks: UART1 looped back, pins on a bus with a
// pull-up, wires between pins, an I2C memory at $50 on I2C0, and the same
// memory as an I2C device driven bit by bit on two pins
{
  const { GPIOPinState: S } = require('rp2040js');
  if (process.env.LOOP_UART1) mcu.uart[1].onByte = (v) => mcu.uart[1].feedByte(v);
  const mem = new Uint8Array(256);
  let ptr = 0;
  // I2C0: the protocol-level model
  {
    const i2c = mcu.i2c[0];
    let mode = 0, first = true;
    i2c.onStart = () => i2c.completeStart();
    i2c.onConnect = (addr, m) => { if (addr !== 0x50) { i2c.completeConnect(false); return; } mode = m; first = true; i2c.completeConnect(true); };
    i2c.onWriteByte = (v) => { if (first) { ptr = v; first = false; } else mem[ptr++ & 255] = v; ptr &= 255; i2c.completeWrite(true); };
    i2c.onReadByte = () => { i2c.completeRead(mem[ptr++ & 255]); ptr &= 255; };
    i2c.onStop = () => i2c.completeStop();
  }
  // pads: what each pin drives (or let go, high), ANDed with anything pulling it low
  const pads = (process.env.PADS || '').split(',').filter(Boolean).map(Number);
  const wires = {};
  for (const w of (process.env.WIRES || '').split(',').filter(Boolean)) { const [a, b] = w.split(':').map(Number); (wires[a] ||= []).push(b); }
  const own = {}, pulledLow = {}, fromWire = {};
  const lvl = (st) => st !== S.Low && st !== S.InputPullDown;
  const bus = (p) => (own[p] ?? true) && !pulledLow[p] && (fromWire[p] ?? true);
  const watchers = [];
  const update = (p) => { const v = bus(p); mcu.gpio[p].setInputValue(v); for (const w of watchers) w(p, v); };
  for (const p of pads) {
    own[p] = lvl(mcu.gpio[p].value);
    update(p);
    mcu.gpio[p].addListener((st) => {
      own[p] = lvl(st);
      update(p);
      for (const q of wires[p] || []) { fromWire[q] = own[p]; update(q); }
    });
  }
  // an I2C slave at $50, bit by bit, on SI2C="sda,scl"
  if (process.env.SI2C) {
    const [sda, scl] = process.env.SI2C.split(',').map(Number);
    let sdaV = true, sclV = true, state = 'idle', n = 0, sh = 0, rw = 0, ack = false, firstData = true, out = 0;
    const pull = (low) => { pulledLow[sda] = low; update(sda); };
    watchers.push((p, v) => {
      if (p === sda && v !== sdaV) {
        sdaV = v;
        if (sclV && !pulledLow[sda]) { // the master changed SDA while SCL was high
          if (!v) { state = 'addr'; n = 0; sh = 0; }   // START
          else { state = 'idle'; pull(false); }        // STOP
        }
        return;
      }
      if (p !== scl || v === sclV) return;
      sclV = v;
      if (state === 'idle') return;
      if (v) { // rising: data is sampled
        if (n < 8) {
          if (state !== 'read') sh = (sh << 1 | (sdaV ? 1 : 0)) & 255;
        } else if (state === 'read') ack = !sdaV; // the master's ACK
        n++;
        return;
      }
      // falling
      if (n === 8) { // the byte is in: answer it
        if (state === 'addr') {
          if ((sh >> 1) === 0x50) { rw = sh & 1; pull(true); ack = true; firstData = true; }
          else { state = 'idle'; ack = false; }
        } else if (state === 'write') {
          if (firstData) { ptr = sh; firstData = false; } else { mem[ptr] = sh; ptr = (ptr + 1) & 255; }
          pull(true);
        } else if (state === 'read') pull(false); // let the master answer
        return;
      }
      if (n === 9) { // after the ACK clock
        n = 0; sh = 0;
        if (state === 'addr') state = rw ? 'read' : 'write';
        else if (state === 'read' && !ack) { state = 'idle'; pull(false); return; }
        if (state === 'read') { out = mem[ptr]; ptr = (ptr + 1) & 255; pull(!(out & 0x80)); }
        else pull(false);
        return;
      }
      if (state === 'read' && n < 8) pull(!((out << n) & 0x80));
    });
  }
}
