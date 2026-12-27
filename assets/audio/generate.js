"use strict";

// Original score and sound design for Chess 2.0. All audio is synthesized locally.
const { mkdirSync, writeFileSync } = require("node:fs");
const { join } = require("node:path");
const rate = 22050;
const tau = Math.PI * 2;
const beat = 60 / 84;
const score = new Float64Array(Math.round(64 * beat * rate));
const hz = note => 440 * 2 ** ((note - 69) / 12);
let seed = 314159;

function noise() {
  seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
  return seed / 2147483648 - 1;
}

function voice(samples, start, duration, instrument, amount, wrap = false) {
  const begin = Math.round(start * rate), length = Math.round(duration * rate);
  for (let n = 0; n < length; n++) {
    const offset = begin + n;
    if (!wrap && offset >= samples.length) break;
    samples[offset % samples.length] += instrument(n / rate, duration) * amount;
  }
}

function envelope(t, duration, attack, release) {
  return Math.min(1, t / attack, (duration - t) / release);
}

function keys(note, decay = 3.9) {
  const f = hz(note);
  return (t, duration) => {
    const p = tau * f * t;
    return envelope(t, duration, .012, .13) * Math.exp(-decay * t) *
      (.80 * Math.sin(p) + .15 * Math.exp(-t * 4) * Math.sin(2 * p) + .05 * Math.sin(3.001 * p));
  };
}

function pad(note, drift) {
  const f = hz(note);
  return (t, duration) => {
    const p = tau * f * t;
    return envelope(t, duration, .55, .85) * (.87 + .13 * Math.sin(t * 2.7 + drift)) *
      (.61 * Math.sin(p) + .24 * Math.sin(p * 1.003) + .11 * Math.sin(p * 2 + .4));
  };
}

const harmony = [
  [38, 53, 57, 60, 64], [34, 53, 57, 62, 65], [31, 50, 53, 58, 60], [33, 52, 55, 58, 61],
  [38, 53, 57, 60, 64], [41, 52, 55, 57, 60], [34, 53, 57, 60, 62], [33, 50, 55, 58, 61],
  [34, 53, 57, 62, 64], [36, 52, 55, 58, 62], [38, 53, 57, 60, 64], [38, 52, 57, 62, 65],
  [31, 50, 53, 58, 62], [34, 53, 57, 60, 64], [33, 52, 55, 58, 61], [33, 50, 55, 58, 61]
];
const melody = [
  [1.5, 69], [2.5, 72], [3.25, 74], [5.5, 76], [7, 72],
  [9, 70], [10.5, 67], [12.75, 69], [14, 65], [15.25, 61],
  [17, 69], [18.5, 72], [19.5, 76], [21.75, 74], [23, 72],
  [25.5, 69], [27, 65], [29, 67], [30.5, 64], [31.25, 61],
  [33, 65], [34.5, 69], [35.25, 74], [37, 76], [39, 79],
  [41.5, 77], [42.5, 76], [44, 72], [45.5, 69], [47, 64],
  [49, 70], [50.5, 67], [52, 69], [53.5, 72], [55, 76],
  [57, 74], [58.5, 73], [60, 69], [62, 65]
];

for (const [bar, chord] of harmony.entries()) {
  const t = 4 * bar * beat;
  for (let index = 1; index < chord.length; index++)
    voice(score, t, 4.4 * beat, pad(chord[index], index), .042, true);
  voice(score, t, 2.45 * beat, keys(chord[0], 1.35), .16, true);
  voice(score, t + 2.5 * beat, 1.5 * beat, keys(chord[0] + 12, 2.2), .067, true);
  for (const [index, tone] of [1, 3, 2, 4].entries())
    voice(score, t + (index + .5) * beat, 1.7 * beat, keys(chord[tone], 2.8), .073, true);
  for (const pulse of [0, 2]) {
    voice(score, t + pulse * beat, .20, (s, d) => envelope(s, d, .009, .08) *
      Math.exp(-s * 20) * Math.sin(tau * (44 * s + 1.8 * (1 - Math.exp(-s * 40)))), .07, true);
  }
  for (const pulse of [1, 3]) {
    let past = 0;
    voice(score, t + pulse * beat, .105, (s, d) => {
      const current = noise(), high = current - past;
      past = current;
      return high * envelope(s, d, .005, .045) * Math.exp(-s * 31);
    }, .022, true);
  }
}
for (const [at, note] of melody) {
  voice(score, at * beat, 1.9, keys(note, 2.4), .115, true);
  voice(score, (at + .75) * beat, 1.5, keys(note, 3.1), .032, true);
}

function pcm(samples, peak) {
  let highest = 0;
  for (const value of samples) highest = Math.max(highest, Math.abs(value));
  const output = Buffer.alloc(samples.length * 2);
  for (let i = 0; i < samples.length; i++)
    output.writeInt16LE(Math.round(samples[i] * peak / highest * 32767), i * 2);
  return output;
}

function wave(data) {
  const head = Buffer.alloc(44);
  head.write("RIFF"); head.writeUInt32LE(36 + data.length, 4); head.write("WAVEfmt ", 8);
  head.writeUInt32LE(16, 16); head.writeUInt16LE(1, 20); head.writeUInt16LE(1, 22);
  head.writeUInt32LE(rate, 24); head.writeUInt32LE(rate * 2, 28);
  head.writeUInt16LE(2, 32); head.writeUInt16LE(16, 34);
  head.write("data", 36); head.writeUInt32LE(data.length, 40);
  return Buffer.concat([head, data]);
}

function effect(length, notes, strength, tap = 0) {
  const samples = new Float64Array(Math.round(rate * length));
  for (const [at, note, duration, gain = 1] of notes)
    voice(samples, at, duration, keys(note, 5.2), gain);
  if (tap) {
    let filtered = 0;
    voice(samples, 0, Math.min(.07, length), (t, d) => {
      filtered = .47 * noise() + .53 * filtered;
      return envelope(t, d, .002, .03) * Math.exp(-t * 40) * (filtered + Math.sin(tau * 137 * t));
    }, tap);
  }
  return pcm(samples, strength);
}

function forgeSound(duration, strikes) {
  const samples = new Float64Array(Math.round(rate * duration));
  for (const [at, fundamental, decay, gain] of strikes) {
    voice(samples, at, duration - at, t => {
      const attack = Math.min(1, t / .002);
      return attack * (
        .56 * Math.sin(tau * fundamental * t) * Math.exp(-t * decay) +
        .30 * Math.sin(tau * fundamental * 2.73 * t) * Math.exp(-t * decay * 1.65) +
        .14 * Math.sin(tau * fundamental * 5.19 * t) * Math.exp(-t * decay * 3.2));
    }, gain);
  }
  return pcm(samples, .46);
}

// Keep the order in sync with AudioCue.
const effects = [
  effect(.09, [[0, 72, .075]], .32, .24),                                      // Button
  effect(.13, [[0, 64, .09], [.035, 71, .075, .6]], .29),                     // Select
  effect(.17, [[0, 53, .13], [.04, 60, .11, .6]], .43, .43),                   // Move
  effect(.28, [[0, 48, .19], [.07, 55, .17, .72]], .63, .65),                   // Capture
  effect(.39, [[0, 69, .24], [.10, 73, .24, .83]], .55),                        // Check
  effect(.94, [[0, 62, .44], [.12, 69, .37], [.23, 74, .40], [.37, 77, .51]], .68), // Win
  effect(.55, [[0, 65, .27], [.10, 62, .30], [.20, 69, .30, .65]], .46),      // Stalemate
  effect(.70, [[0, 65, .28], [.14, 60, .34], [.29, 50, .37, .85]], .56),       // Loss
  effect(.46, [[0, 57, .24], [.10, 64, .24], [.19, 69, .25]], .53),             // Round
  effect(.48, [[0, 60, .27], [.07, 66, .28], [.16, 74, .29]], .58),             // Promotion
  effect(.34, [[0, 55, .17], [.07, 49, .19], [.13, 42, .20]], .62, .75),       // PieceLost
  effect(.24, [[0, 52, .14], [.085, 59, .15, .8]], .47, .32),                 // Castle
  effect(.26, [[0, 57, .13], [.047, 64, .12], [.115, 50, .135]], .56, .51),    // EnPassant
  effect(.39, [[0, 40, .20], [.04, 67, .16], [.12, 75, .24]], .64, .80),      // HeroAttack
  effect(.44, [[0, 50, .36], [0, 57, .30], [.08, 69, .34], [.15, 74, .28]], .57, .29), // HeroDefense
  effect(.43, [[0, 60, .19], [.055, 67, .24], [.12, 72, .30], [.19, 76, .23]], .57),   // HeroSupport
  effect(.30, [[0, 74, .19], [.055, 81, .19], [.105, 86, .18]], .48),         // BonusMove
  effect(.20, [[0, 67, .105], [.067, 62, .13]], .38),                         // SkipBonus
  effect(.58, [[0, 60, .29], [.075, 65, .32], [.15, 69, .34], [.23, 74, .32]], .49), // ShopEnter
  effect(.39, [[0, 83, .15], [.045, 88, .16], [.12, 91, .25]], .58, .54),     // Purchase
  effect(.57, [[0, 62, .26], [.07, 69, .26], [.15, 74, .27], [.25, 81, .30]], .58), // Upgrade
  effect(.35, [[0, 79, .16], [.06, 74, .16], [.14, 67, .19]], .48, .26),      // Refund
  effect(.65, [[0, 67, .24], [.08, 71, .27], [.16, 76, .30], [.27, 83, .35]], .61), // Reward
  effect(.59, [[0, 65, .23], [.07, 72, .24], [.14, 77, .27], [.22, 81, .34]], .54), // Achievement
  effect(.14, [[0, 49, .08], [.045, 48, .09]], .30, .24),                     // Invalid
  effect(.29, [[0, 67, .14], [.06, 76, .19]], .43),                           // Saved
  effect(.23, [[0, 67, .14], [.065, 60, .15]], .37),                          // Pause
  effect(.23, [[0, 60, .14], [.065, 67, .15]], .37),                          // Resume
  effect(.34, [[0, 72, .11], [.14, 72, .15]], .44, .22),                       // TimeLow
  effect(.40, [[0, 69, .12], [.09, 61, .13], [.19, 52, .20]], .54),           // Disconnected
  effect(.51, [[0, 53, .25], [.12, 46, .24], [.25, 38, .24]], .54, .40),       // LifeLost
  forgeSound(.49, [[0, 182, 13, .8], [.13, 253, 11, .65]]),                  // ForgeEnter
  forgeSound(.18, [[0, 430, 30, .68], [.035, 630, 29, .32]]),                // ForgeSelect
  forgeSound(.25, [[0, 135, 32, .76], [.065, 108, 33, .50]])                 // ForgeLocked
];
const packed = effects.flatMap(data => {
  const header = Buffer.alloc(4);
  header.writeUInt32LE(data.length);
  return [header, data];
});
writeFileSync(join(__dirname, "effects.pack"), Buffer.concat(packed));
if (process.argv.includes("--effects-only")) return;
writeFileSync(join(__dirname, "quiet-gambit.wav"), wave(pcm(score, .69)));
const scoreFolder = join(__dirname, "score");
mkdirSync(scoreFolder, { recursive: true });
for (const [name, samples] of require("./score")(rate, voice)) {
  let energy = 0;
  for (const sample of samples) energy += sample * sample;
  const target = .142 / Math.sqrt(energy / samples.length);
  const data = Buffer.alloc(samples.length * 2);
  for (let i = 0; i < samples.length; i++)
    data.writeInt16LE(Math.round(24575 * Math.tanh(samples[i] * target / .75)), i * 2);
  writeFileSync(join(scoreFolder, name + ".wav"), wave(data));
}
