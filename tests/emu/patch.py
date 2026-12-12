#!/usr/bin/env python3
"""Patches to rp2040js 1.4.3 that CalcForth's checks need (run by setup.sh).

- DMA pacing timers: the emulator had their period upside down and shifted
  TIMER3 by 36 bits, so PWM audio paced by a timer ran at the wrong rate.
- PIO timing: instructions' delays and the clock divider are honoured, and
  the state machines step with the emulated system clock, one PIO cycle a
  (divided) system clock, instead of a whole instruction at each step of a
  JavaScript timer; no serial port survives otherwise.
- PIO FIFOs: SHIFTCTRL's FJOIN bits join the FIFOs (8 words one way, none
  the other), and changing either bit empties both, as on the chip (the
  SDK's pio_sm_clear_fifos toggles FJOIN_RX twice).

Usage: patch.py DIR   (DIR holds node_modules/rp2040js); running it twice is harmless.
"""
import sys

root = sys.argv[1] + '/node_modules/rp2040js/dist/cjs/'
MARK = '/* patched for CalcForth */'


def patch(path, subs):
    p = root + path
    s = open(p).read()
    if MARK in s:
        return
    for old, new in subs:
        assert s.count(old) == 1, (path, old[:60], s.count(old))
        s = s.replace(old, new)
    open(p, 'w').write(MARK + '\n' + s)
    print('patched', p)


patch('peripherals/dma.js', [
    ("dividend = this.timer3 >>> 36;", "dividend = this.timer3 >>> 16;"),
    ("return ((dividend / divisor) * 1e6) / this.rp2040.clkSys;",
     "return dividend ? ((divisor / dividend) * 1e6) / this.rp2040.clkSys : 0;  /* a request every divisor/dividend clocks */"),
])

patch('peripherals/pio.js', [
    ("        else {\n            this.cycles += delay;\n        }\n    }\n    wait(type, polarity, index) {",
     "        else {\n            this.cycles += delay;\n            this.delayLeft = delay;\n        }\n    }\n    wait(type, polarity, index) {"),
    ("            this.cycles += this.waitDelay;\n            this.execCtrl &= ~EXECCTRL_EXEC_STALLED;",
     "            this.cycles += this.waitDelay;\n            this.delayLeft = Math.max(0, this.waitDelay);\n            this.execCtrl &= ~EXECCTRL_EXEC_STALLED;"),
    ("    step() {\n        if (this.waiting) {\n            this.checkWait();",
     """    tick() {
        if (!this.enabled) return;
        const div = (this.clockDivInt || 65536) * 256 + this.clockDivFrac;
        this.divAcc = (this.divAcc || 0) + 256;
        if (this.divAcc < div) return;
        this.divAcc -= div;
        if (this.delayLeft > 0) { this.delayLeft--; return; }
        if (this.waiting) { this.checkWait(); return; }
        this.updatePC = true;
        this.executeInstruction(this.pio.instructions[this.pc]);
        if (this.updatePC) this.nextPC();
    }
    step() {
        if (this.waiting) {
            this.checkWait();"""),
    ("    run() {\n        for (let i = 0; i < 1000 && !this.stopped; i++) {\n            this.step();\n        }\n        if (!this.stopped) {\n            this.runTimer = setTimeout(() => this.run(), 0);\n        }\n    }",
     "    tick() {\n        for (const machine of this.machines) machine.tick();\n        this.checkChangedPins();\n    }\n    run() {\n        /* stepped by the simulator, one system clock at a time */\n    }"),
    ("    restart() {\n        this.cycles = 0;", "    restart() {\n        this.cycles = 0;\n        this.delayLeft = 0;"),
    ("            case SM0_SHIFTCTRL:\n                this.shiftCtrl = value;\n                break;",
     """            case SM0_SHIFTCTRL: {
                const was = this.shiftCtrl >>> 30;
                this.shiftCtrl = value >>> 0;
                const now = this.shiftCtrl >>> 30;
                if (now !== was) { /* FJOIN_TX (bit 30) and FJOIN_RX (bit 31) */
                    this.txFIFO = new fifo_js_1.FIFO(now & 1 ? 8 : now & 2 ? 0 : 4);
                    this.rxFIFO = new fifo_js_1.FIFO(now & 2 ? 8 : now & 1 ? 0 : 4);
                }
                break;
            }"""),
])

patch('simulator.js', [
    ("""            if (rp2040.core.waiting) {
                const { nanosToNextAlarm } = clock;
                clock.tick(nanosToNextAlarm);
                i += nanosToNextAlarm / cycleNanos;
            }
            else {
                const cycles = rp2040.core.executeInstruction();
                clock.tick(cycles * cycleNanos);
            }""",
     """            const pios = rp2040.pio;
            const running = !pios[0].stopped || !pios[1].stopped;
            if (rp2040.core.waiting && running) {
                for (let k = 0; k < 64 && rp2040.core.waiting; k++, i++) {
                    if (!pios[0].stopped) pios[0].tick();
                    if (!pios[1].stopped) pios[1].tick();
                    clock.tick(cycleNanos);
                }
            }
            else if (rp2040.core.waiting) {
                const { nanosToNextAlarm } = clock;
                clock.tick(nanosToNextAlarm);
                i += nanosToNextAlarm / cycleNanos;
            }
            else {
                const cycles = rp2040.core.executeInstruction();
                if (running) for (let k = 0; k < cycles; k++) {
                    if (!pios[0].stopped) pios[0].tick();
                    if (!pios[1].stopped) pios[1].tick();
                }
                clock.tick(cycles * cycleNanos);
            }"""),
])
