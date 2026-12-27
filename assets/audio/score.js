"use strict";

// Original themes. Rhythm, arrangement and timbre take cues from the four supplied MP3s.
const major = [0, 2, 4, 5, 7, 9, 11];
const minor = [0, 2, 3, 5, 7, 8, 10];
const dorian = [0, 2, 3, 5, 7, 9, 10];
const harmonic = [0, 2, 3, 5, 7, 8, 11];
const tau = Math.PI * 2;
const frequency = note => 440 * 2 ** ((note - 69) / 12);

const grooves = {
  arcade: { bass: [0, .75, 1.5, 2, 2.75, 3.5], kick: [0, 1.5, 2, 2.75], snare: [1, 3], arp: .5, swing: .04, duty: .25 },
  sprint: { bass: [0, .5, 1.25, 2, 2.5, 3.25], kick: [0, 1, 2, 3], snare: [1, 3], arp: .25, swing: .01, duty: .125 },
  depth: { bass: [0, 1.25, 2.5, 3.25], kick: [0, 1.75, 2.5], snare: [1, 3], arp: .5, swing: .02, duty: .25 },
  siege: { bass: [0, .5, 1.5, 2, 2.5, 3.5], kick: [0, 1, 2, 2.75], snare: [1, 3], arp: .5, swing: 0, duty: .5 },
  shop: { bass: [0, 1.5, 2, 3.5], kick: [0, 2.5], snare: [1, 3], arp: .5, swing: .14, duty: .25 }
};

// Each phrase consists of two bars of [beat, scale degree, length].
const score = [
  ["first-rank", 142, 48, mix(major, 10), "arcade", [0, 3, 5, 4, 0, 1, 3, 4], [5, 3, 0, 4],
    [[[0, 0, .5], [.75, 2, .27], [1.5, 4, .5], [2.5, 5, .45], [3.25, 4, .6]],
     [[0, 2, .5], [1, 1, .32], [1.75, 2, .45], [2.5, 0, 1.12]]]],
  ["pixel-tempo", 156, 50, major, "sprint", [0, 4, 5, 3, 1, 3, 5, 4], [3, 4, 2, 5],
    [[[0, 4, .3], [.5, 2, .26], [1, 4, .38], [1.5, 7, .45], [2.25, 9, .62], [3.25, 7, .57]],
     [[.25, 6, .27], [.75, 7, .45], [1.5, 4, .5], [2.25, 2, .27], [2.75, 3, .46], [3.5, 1, .41]]]],
  ["cross-file", 132, 45, dorian, "arcade", [0, 2, 3, 1, 0, 6, 3, 4], [3, 4, 0, 6],
    [[[.5, 0, .54], [1.25, 4, .37], [2, 5, .68], [3, 4, .63]],
     [[0, 2, .32], [.75, 1, .64], [1.75, -1, .35], [2.5, 0, 1]]]],
  ["hidden-depths", 123, 40, minor, "depth", [0, 5, 2, 6, 0, 3, 5, 4], [2, 3, 0, 1],
    [[[.5, 4, .7], [1.5, 2, .6], [2.75, 0, .85]],
     [[0, -1, .6], [1, 0, .4], [1.75, 2, .4], [2.5, 3, .55], [3.25, 1, .62]]]],
  ["fog-of-war", 112, 46, dorian, "depth", [0, 6, 3, 1, 0, 2, 1, 4], [6, 3, 2, 0],
    [[[0, 2, 1.15], [1.5, 4, .55], [2.5, 7, 1.1]],
     [[.25, 6, .7], [1.25, 5, .43], [2, 4, .45], [3, 1, .72]]]],
  ["clockwork-vault", 134, 43, harmonic, "depth", [0, 1, 4, 0, 5, 2, 1, 4], [5, 1, 6, 4],
    [[[0, 0, .28], [.5, 2, .32], [1, 4, .38], [1.75, 6, .42], [2.5, 7, 1]],
     [[0, 4, .33], [.75, 2, .27], [1.25, 1, .42], [2, 0, .31], [2.75, -1, .7]]]],
  ["last-rampart", 110, 38, harmonic, "siege", [0, 5, 3, 4, 0, 1, 5, 4], [5, 3, 1, 4],
    [[[0, 0, 1.1], [1.5, 4, .57], [2.5, 6, 1.1]],
     [[0, 7, .7], [1, 5, .65], [2, 4, .53], [2.75, 1, .52], [3.5, 0, .4]]]],
  ["black-banner", 148, 41, minor, "siege", [0, 1, 5, 4, 0, 3, 1, 4], [5, 2, 3, 1],
    [[[0, 4, .55], [.75, 0, .55], [1.5, 7, .85], [2.75, 5, .77]],
     [[0, 4, .37], [.5, 5, .39], [1, 4, .81], [2, 1, .43], [2.75, 2, .65], [3.5, -1, .4]]]],
  ["copper-counter", 105, 43, dorian, "shop", [0, 3, 2, 5, 0, 1, 3, 4], [3, 1, 2, 6],
    [[[.5, 7, .57], [1.5, 4, .58], [2.5, 2, .73]],
     [[0, 1, .42], [.75, 3, .38], [1.5, 4, .63], [2.75, 0, .8]]]],
  ["token-jukebox", 120, 47, major, "shop", [0, 5, 1, 4, 3, 2, 1, 4], [3, 4, 5, 1],
    [[[0, 2, .5], [.75, 4, .45], [1.5, 6, .55], [2.5, 7, .46], [3.25, 4, .5]],
     [[.5, 5, .55], [1.5, 3, .52], [2.5, 2, .35], [3.25, 0, .5]]]]
];

function mix(scale, seventh) {
  return [...scale.slice(0, 6), seventh];
}

function degree(scale, number) {
  return scale[((number % 7) + 7) % 7] + Math.floor(number / 7) * 12;
}

function chip(note, wave, duty) {
  const f = frequency(note);
  const partials = [];
  for (let h = 1; h <= (wave === "pulse" ? 9 : 7) && f * h < 9200; h++) {
    const gain = wave === "pulse" ? Math.sin(Math.PI * h * duty) / (h * Math.sin(Math.PI * duty)) :
      h % 2 ? (h % 4 === 1 ? 1 : -1) / (h * h) : 0;
    if (Math.abs(gain) > .004) partials.push([tau * f * h, gain]);
  }
  return (t, length) => {
    const attack = wave === "pulse" ? .005 : .011;
    const release = wave === "pulse" ? .042 : .08;
    const envelope = Math.min(1, t / attack, (length - t) / release);
    const decay = Math.exp(-t * (wave === "pluck" ? 7 : 1.5));
    const vibrato = .055 * Math.sin(tau * 5.6 * t) * Math.min(1, t * 4);
    let signal = 0;
    for (const [phase, gain] of partials) signal += Math.sin(phase * t + vibrato) * gain;
    return envelope * decay * signal;
  };
}

function percussion(kind, index) {
  let state = (0x765a + 97 * index) & 0x7fff;
  let nextEdge = 0, raw = 0, smooth = 0, previous = 0;
  return (t, length) => {
    const shape = Math.min(1, t / .003, (length - t) / .026);
    if (kind === "kick")
      return shape * Math.exp(-t * 15) * Math.sin(tau * (42 * t + 1.65 * (1 - Math.exp(-t * 65))));
    if (t >= nextEdge) {
      state = (state >>> 1) | (((state ^ (state >>> 1)) & 1) << 14);
      raw = state & 1 ? 1 : -1;
      nextEdge += 1 / (kind === "snare" ? 8300 : 12000);
    }
    smooth += .5 * (raw - smooth);
    const edge = smooth - previous;
    previous = smooth;
    return shape * (kind === "snare"
      ? Math.exp(-t * 23) * (.66 * smooth + .34 * Math.sin(tau * 171 * t))
      : Math.exp(-t * 45) * edge);
  };
}

function render(track, rate, put) {
  const [id, bpm, root, scale, style, chords, bridge, phrase] = track;
  const groove = grooves[style];
  const beat = 60 / bpm;
  const bars = 40;
  const samples = new Float64Array(Math.round(bars * 4 * beat * rate));
  const shop = style === "shop", siege = style === "siege", fast = style === "sprint";
  for (let bar = 0; bar < bars; bar++) {
    const section = Math.floor(bar / 8), local = bar % 8;
    const chord = section === 2 ? bridge[local % bridge.length] : chords[local];
    const at = (count, swing = true) => (4 * bar + count +
      (swing && Math.round(count * 4) % 4 === 2 ? groove.swing : 0)) * beat;
    const play = (count, length, synth, gain, swing) => put(samples, at(count, swing), length * beat, synth, gain, true);
    const note = (relative, octave) => root + degree(scale, relative) + octave * 12;
    const bass = section === 2 && local < 4 ? [0, 1.5, 2.75] : groove.bass;
    for (const [index, count] of bass.entries()) {
      const tone = [0, 0, 4, 0, 7, 4][index];
      const length = Math.min(.83, (bass[index + 1] || 4) - count - .065);
      play(count, length, chip(note(chord + tone, chord + tone >= 7 ? -1 : 0), "triangle"), siege ? .33 : .26);
      if (siege && section !== 2 && index % 3 === 0)
        play(count, length, chip(note(chord, 1), "pulse", .125), .067);
    }
    const arpeggio = section === 2 || shop ? [0, 4, 2, 6, 4, 2, 0, 4] : [0, 4, 7, 2, 4, 6, 2, 4];
    const interval = section === 0 && fast ? .5 : groove.arp;
    for (let index = 0; index < 4 / interval; index++) {
      if (shop && index % 4 === 0 || section === 2 && local < 4 && index % 2 === 0) continue;
      const pitch = note(chord + arpeggio[(index + (section === 4 ? 2 : 0)) % arpeggio.length], 1);
      play(index * interval, interval * .79, chip(pitch, shop ? "pluck" : "triangle"), fast ? .056 : .075);
    }
    const tune = phrase[bar % 2];
    if (section !== 0 || local >= 4) {
      for (const [index, [count, pitch, length]] of tune.entries()) {
        if (section === 2 && index % 2 !== 0 || section === 4 && local >= 6 && index >= 2) continue;
        const tonic = local % 4 >= 2 ? (chord === 4 ? 1 : 2) : 0;
        const leadNote = note(pitch + tonic + (section === 2 ? 2 : 0), section === 2 && siege ? 1 : 2);
        const tone = chip(leadNote, shop ? "pluck" : "pulse", section === 3 ? .25 : groove.duty);
        play(count, length, tone, shop ? .14 : .13);
        if (section !== 2 && (section === 3 || siege || index % 2 === 0))
          play(count + (shop ? .66 : .75), length * .85, tone, shop ? .031 : .037);
        if (section === 3 && index % 2 === 0)
          play(count, length * .86, chip(leadNote - (siege ? 12 : 7), "triangle"), .048);
      }
    }
    for (const [index, count] of groove.kick.entries()) {
      if (section === 2 && index % 2 > 0) continue;
      play(count, .19 / beat, percussion("kick", bar * 19 + index), siege ? .32 : shop ? .16 : .25, false);
    }
    for (const count of groove.snare)
      play(count, (shop ? .085 : .142) / beat, percussion("snare", bar * 11 + count), shop ? .09 : .17, false);
    const hats = local === 7 ? [.5, 1.5, 2.5, 3, 3.25, 3.5, 3.75] : [.5, 1.5, 2.5, 3.5];
    for (const [index, count] of hats.entries())
      play(count, .064 / beat, percussion("hat", bar * 7 + index), section === 0 ? .044 : .058);
  }
  return [id, samples];
}

module.exports = function* (rate, voice) {
  for (const track of score) yield render(track, rate, voice);
};
