// Virtual ST7365P fed from the emulated SPI1 + D/C pin; writes a PNG.
import { writeFileSync } from 'fs';
import { deflateSync } from 'zlib';
export function attachLCD(mcu) {
  const W = 320, FH = 480;
  const fb = new Uint16Array(W * FH);
  let cmd = 0, params = [], xs = 0, xe = 319, ys = 0, ye = 479, wx = 0, wy = 0, tfa = 0, vsa = 480, vsp = 0;
  let pend8 = -1, rd = null;
  const spi = mcu.spi[1];
  function putPx(c) {
    if (wy <= ye && wy < FH && wx < W) fb[wy * W + wx] = c;
    if (++wx > xe) { wx = xs; wy++; }
  }
  function endCmd() {
    const p = params;
    if (cmd === 0x2a && p.length >= 4) { xs = (p[0] << 8) | p[1]; xe = (p[2] << 8) | p[3]; }
    if (cmd === 0x2b && p.length >= 4) { ys = (p[0] << 8) | p[1]; ye = (p[2] << 8) | p[3]; }
    if (cmd === 0x33 && p.length >= 6) { tfa = (p[0] << 8) | p[1]; vsa = (p[2] << 8) | p[3]; }
    if (cmd === 0x37 && p.length >= 2) { vsp = (p[0] << 8) | p[1]; }
  }
  spi.onTransmit = (v) => {
    const dc = mcu.gpio[14].outputValue;
    const bits = spi.dataBits;
    if (!dc) { endCmd(); cmd = v & 0xff; params = []; pend8 = -1; if (cmd === 0x2c) { wx = xs; wy = ys; } rd = cmd === 0x2e ? { x: xs, y: ys, i: -1 } : null; }
    else if (cmd === 0x2e && rd) { // RAMRD: a dummy byte, then R, G, B per pixel
      let out = 0;
      if (rd.i < 0) rd.i = 0;
      else {
        const c = fb[rd.y * W + rd.x], comp = rd.i++ % 3;
        out = comp === 0 ? ((c >> 11) & 31) << 3 : comp === 1 ? ((c >> 5) & 63) << 2 : (c & 31) << 3;
        if (comp === 2 && ++rd.x > xe) { rd.x = xs; rd.y++; }
      }
      spi.completeTransmit(out);
      return;
    }
    else if (cmd === 0x2c) {
      if (bits === 16) putPx(v & 0xffff);
      else if (pend8 < 0) pend8 = v & 0xff; else { putPx((pend8 << 8) | (v & 0xff)); pend8 = -1; }
    } else { params.push(v & 0xff); if (cmd === 0x37 || cmd === 0x2a || cmd === 0x2b || cmd === 0x33) endCmd(); }
    spi.completeTransmit(0xff);
  };
  return function shot(path) {
    console.log(`\n[vlcd tfa=${tfa} vsa=${vsa} vsp=${vsp}]`);
    const rows = [];
    const vis = (y) => (y < tfa ? y : y < tfa + vsa ? tfa + (((vsp - tfa) + (y - tfa)) % vsa) : y);
    const raw = Buffer.alloc(320 * (1 + 320 * 3));
    let k = 0;
    for (let y = 0; y < 320; y++) {
      raw[k++] = 0;
      const my = vis(y);
      for (let x = 0; x < 320; x++) {
        const c = fb[my * W + x];
        raw[k++] = (((c >> 11) & 31) * 255 / 31) | 0;
        raw[k++] = (((c >> 5) & 63) * 255 / 63) | 0;
        raw[k++] = ((c & 31) * 255 / 31) | 0;
      }
    }
    const crcT = []; for (let n = 0; n < 256; n++) { let c = n; for (let i = 0; i < 8; i++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; crcT[n] = c >>> 0; }
    const crc = (b) => { let c = 0xffffffff; for (const x of b) c = crcT[(c ^ x) & 0xff] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; };
    const chunk = (t, d) => { const len = Buffer.alloc(4); len.writeUInt32BE(d.length); const td = Buffer.concat([Buffer.from(t), d]); const c = Buffer.alloc(4); c.writeUInt32BE(crc(td)); return Buffer.concat([len, td, c]); };
    const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(320, 0); ihdr.writeUInt32BE(320, 4); ihdr[8] = 8; ihdr[9] = 2;
    writeFileSync(path, Buffer.concat([Buffer.from([0x89, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]));
  };
}
