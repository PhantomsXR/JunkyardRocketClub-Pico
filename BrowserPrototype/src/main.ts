import Phaser from 'phaser';
import './style.css';
import { BUDGET, DEFAULT_BLUEPRINT, PARTS, costOf, simulate, validate, sampleAt, type Blueprint, type Category, type Flight } from './simulation';
import { WorkshopScene, type WorldState } from './scene';

const STORAGE = 'jrc-browser-v1';
interface Save { blueprint: Blueprint; best: number; launches: number; last?: Blueprint }
let save: Save = { blueprint: { ...DEFAULT_BLUEPRINT }, best: 0, launches: 0 };
try {
  const stored = JSON.parse(localStorage.getItem(STORAGE) ?? 'null');
  if (stored && typeof stored === 'object') {
    const b = stored.blueprint;
    if (b && ['bottle','nozzle','fins','nose'].every(c => (c === 'fins' || c === 'nose') && b[c] === null || PARTS.some(p => p.category === c && p.id === b[c])) && Number.isFinite(b.water) && b.water >= 10 && b.water <= 75 && Number.isFinite(b.pressure) && b.pressure >= 20 && b.pressure <= 100) {
      save = { blueprint: b, best: Number.isFinite(stored.best) ? Math.max(0, stored.best) : 0, launches: Number.isFinite(stored.launches) ? Math.max(0, Math.floor(stored.launches)) : 0 };
      if (stored.last && validate(stored.last) === null && Number.isFinite(stored.last.water) && Number.isFinite(stored.last.pressure)) save.last = stored.last;
    }
  }
} catch { /* Storage is optional. The workshop still works in private/restricted browsers. */ }
const state: WorldState = { mode: 'build', blueprint: { ...save.blueprint }, flight: null, previous: save.last ? simulate(save.last) : null, time: 0, countdown: 3 };
let history: Blueprint[] = [];
let muted = false;
let paused = false;
let previousBest = save.best;
let audio: AudioContext | null = null;
const icon = (category: Category, variant = '') => {
  const shapes: Record<Category, string> = {
    bottle: '<path d="M20 6h8v7l6 8v24H14V21l6-8z" fill="#b8d5c3"/><path d="M14 28h20v9H14z" fill="#ca6845"/><path d="M20 6h8v7h-8z" fill="#718c73"/>',
    nozzle: '<path d="M12 15h24v12H12z" fill="#5f7b68"/><path d="M18 27h12v12H18z" fill="#bd7047"/><path d="M15 11h18v5H15z" fill="#9aac8c"/><path d="M19 39h10" stroke="#405e4b" stroke-width="3"/>',
    fins: '<path d="M24 8L7 41h17zm3 8v25h14z" fill="'+(variant === 'plastic' ? '#68826b' : '#bf8b59')+'"/><path d="M20 23L13 37m18-9l5 9" stroke="#f3e4c4" stroke-width="1.5"/>',
    nose: variant === 'cork' ? '<rect x="13" y="15" width="24" height="24" rx="6" fill="#b58c59"/><path d="M19 21h2m6 10h3m-12 3h2m9-11h2" stroke="#785e3f" stroke-width="2"/>' : '<path d="M24 7L8 41h32z" fill="#dcc9a0"/><path d="M24 7l5 34" stroke="#a48b64"/><path d="M8 41h32" stroke="#a48b64" stroke-width="2"/>',
  };
  return `<svg viewBox="0 0 48 48" aria-hidden="true">${shapes[category]}</svg>`;
};

document.querySelector<HTMLDivElement>('#app')!.innerHTML = `
  <header class="masthead">
    <a class="brand" href="./" aria-label="Junkyard Rocket Club home"><span class="brandmark">↟</span><span>JUNKYARD<br>ROCKET CLUB<span class="brand-dot">®</span></span></a>
    <div class="club-motto">A LITTLE SCRAP.<br><b>A LOT OF POSSIBILITIES.</b></div>
    <div class="header-right"><span class="prototype"><i></i> BACKYARD TEST SITE</span><button id="sound" class="icon-button" aria-label="Mute sound" aria-pressed="false">♪</button></div>
  </header>
  <main>
    <div class="intro"><div><p class="eyebrow">THE BACKYARD IS THE LAUNCHPAD.</p><h1>Big dreams.<br class="mobile-break"> Questionable engineering.</h1></div><div class="record"><span>PERSONAL BEST</span><strong id="best">0.0 <small>m</small></strong></div></div>
    <div class="game-shell">
      <aside class="workshop" aria-label="Rocket assembly">
        <div class="workshop-heading"><div><span class="eyebrow">01 / MAKE SOMETHING FLY</span><h2>Your workbench</h2></div><span class="scrap" id="budget"></span></div>
        <div class="parts-heading"><span>THE GOOD STUFF</span><button id="undo" class="text-button" disabled>↶ Undo</button></div>
        <div id="parts"></div>
        <div class="tuning"><div class="section-label">A LITTLE FINE-TUNING</div>
          <label class="slider-label" for="water">Water fill <output id="water-value"></output></label><input id="water" type="range" min="10" max="75" step="5"><div class="range-captions"><span>LIGHTER</span><span>LONGER BURN</span></div>
          <label class="slider-label pressure-label" for="pressure">Pressure <output id="pressure-value"></output></label><input id="pressure" type="range" min="20" max="100" step="2"><div class="range-captions"><span>GENTLE</span><span id="pressure-limit">BURST ZONE &gt;82%</span></div>
        </div>
        <p id="build-hint" class="build-hint"></p>
        <button id="launch" class="primary launch-button">Let's launch this thing <span>↗</span></button>
        <p class="launch-note">FREE RETRIES. GLORIOUS FAILURES.</p>
      </aside>
      <section class="world-panel" aria-label="Rocket workbench and launch field">
        <div class="world-top"><div class="location"><span class="location-dot"></span> WILLOW LAKE · PAD 01</div><span id="weather">CALM SKIES / NO WIND</span></div>
        <div id="world" role="img" aria-label="Your assembled bottle rocket on a workbench beside a lake"></div>
        <div id="build-callout"><span class="handwritten">Probably going to fly.</span><svg viewBox="0 0 100 70" aria-hidden="true"><path d="M4 5q75-8 75 50m-13-11l13 13 9-16" fill="none" stroke="currentColor" stroke-width="2"/></svg></div>
        <div id="flight-hud" hidden><div><span>ALTITUDE</span><strong id="altitude">0.0<small> m</small></strong></div><div><span id="flight-phase">POWERED ASCENT</span><b id="flight-speed">0.0 m/s</b></div><button id="pause" class="icon-button" aria-label="Pause flight">Ⅱ</button></div>
        <div id="countdown" hidden aria-live="polite"></div>
        <div class="field-target" id="field-target"><span>THIS WEEK'S CLUB CHALLENGE</span><b>Clear the treetops. Reach 40 m.</b><span class="target-line">— — — — — — — — — —</span></div>
        <div class="world-bottom"><span id="scene-caption">BUILT BY YOU. TESTED BY GRAVITY.</span><span id="trace-key" hidden>··· PREVIOUS FLIGHT</span><span class="field-coordinate">35° N / SOMEONE'S BACKYARD</span></div>
        <div id="results" hidden role="dialog" aria-modal="true" aria-labelledby="result-title" tabindex="-1"></div>
      </section>
    </div>
    <footer><span><b>THE CLUB RULE:</b> Change one thing. See what happens.</span><span class="footer-right">BUILD → LAUNCH → LEARN → REPEAT <i>✳</i></span></footer>
  </main>
  <div id="status" class="sr-only" aria-live="polite"></div>
`;
const $ = <T extends HTMLElement = HTMLElement>(id: string) => document.getElementById(id) as T;
const categories: Category[] = ['bottle', 'nozzle', 'fins', 'nose'];
function persist() {
  save.blueprint = { ...state.blueprint };
  try { localStorage.setItem(STORAGE, JSON.stringify(save)); } catch { /* Non-persistent play remains available. */ }
}
function renderBuild() {
  const b = state.blueprint;
  $('parts').innerHTML = categories.map((c, i) => `<div class="part-group"><div class="part-label"><span>0${i + 1} / ${c === 'nose' ? 'NOSE CONE' : c.toUpperCase()}</span>${c === 'nose' || c === 'fins' ? `<button class="remove-part" data-remove="${c}" ${!b[c] ? 'disabled' : ''} aria-label="Remove ${c}">Remove</button>` : ''}</div><div class="part-options">${PARTS.filter(p => p.category === c).map(p => `<button class="part ${b[c] === p.id ? 'selected' : ''}" data-part="${p.id}" aria-pressed="${b[c] === p.id}" title="${p.description}"><span class="part-art">${icon(c,p.id)}</span><span class="part-copy"><b>${p.name}</b><small>${p.description}</small></span><span class="part-cost">${p.cost}<small>SCRAP</small></span><span class="selected-tick">✓</span></button>`).join('')}</div></div>`).join('');
  $('budget').innerHTML = `<b>${BUDGET - costOf(b)}</b><span>/${BUDGET}<br>SCRAP LEFT</span>`;
  $('budget').classList.toggle('over-budget', costOf(b) > BUDGET);
  ($('water') as HTMLInputElement).value = String(b.water);
  ($('pressure') as HTMLInputElement).value = String(b.pressure);
  $('water-value').textContent = `${b.water}%`;
  $('pressure-value').textContent = `${b.pressure}%`;
  const limit = b.bottle === 'jug' ? 88 : 82;
  $('pressure-limit').textContent = `BURST ZONE >${limit}%`;
  $('pressure-value').classList.toggle('danger', b.pressure > limit);
  $('pressure').style.setProperty('--limit', `${(limit - 20) / 80 * 100}%`);
  const error = validate(b);
  $('build-hint').textContent = error ?? (b.pressure > limit ? 'High pressure! This bottle will burst. Try it, or dial it down.' : 'All parts accounted for. Let’s see what it can do.');
  ($('launch') as HTMLButtonElement).disabled = !!error || state.mode !== 'build';
  ($('undo') as HTMLButtonElement).disabled = history.length === 0 || state.mode !== 'build';
  $('best').innerHTML = `${save.best.toFixed(1)} <small>m</small>`;
}
function edit(change: Partial<Blueprint>) {
  if (state.mode !== 'build') return;
  history.push({ ...state.blueprint });
  history = history.slice(-30);
  state.blueprint = { ...state.blueprint, ...change };
  persist(); renderBuild();
}
$('parts').addEventListener('click', event => {
  const button = (event.target as HTMLElement).closest<HTMLButtonElement>('button');
  if (!button || button.disabled) return;
  const part = PARTS.find(p => p.id === button.dataset.part);
  if (part) edit({ [part.category]: part.id });
  else if (button.dataset.remove) edit({ [button.dataset.remove]: null });
});
for (const key of ['water', 'pressure'] as const) {
  $(key).addEventListener('input', () => edit({ [key]: Number(($(key) as HTMLInputElement).value) }));
}
$('undo').addEventListener('click', () => {
  if (state.mode !== 'build') return;
  const b = history.pop();
  if (b) { state.blueprint = b; persist(); renderBuild(); }
});
function tone(frequency: number, duration: number, type: OscillatorType = 'sine', volume = 0.05) {
  if (muted || !audio) return;
  const osc = audio.createOscillator(), gain = audio.createGain();
  osc.type = type; osc.frequency.setValueAtTime(frequency, audio.currentTime);
  gain.gain.setValueAtTime(volume, audio.currentTime); gain.gain.exponentialRampToValueAtTime(0.001, audio.currentTime + duration);
  osc.connect(gain).connect(audio.destination); osc.start(); osc.stop(audio.currentTime + duration);
}
$('sound').addEventListener('click', () => {
  muted = !muted;
  $('sound').textContent = muted ? '♫̸' : '♪';
  $('sound').setAttribute('aria-label', muted ? 'Enable sound' : 'Mute sound');
  $('sound').setAttribute('aria-pressed', String(muted));
});
$('pause').addEventListener('click', () => {
  paused = !paused;
  $('pause').textContent = paused ? '▶' : 'Ⅱ';
  $('pause').setAttribute('aria-label', paused ? 'Resume flight' : 'Pause flight');
});
$('launch').addEventListener('click', () => {
  if (state.mode !== 'build' || validate(state.blueprint)) return;
  try { audio ??= new AudioContext(); void audio.resume().catch(() => {}); } catch { /* Silent play is supported. */ }
  previousBest = save.best;
  state.flight = simulate(state.blueprint);
  state.mode = 'countdown'; state.time = 0; state.countdown = 3;
  $('countdown').hidden = false; $('countdown').textContent = '3';
  $('build-callout').hidden = true; $('field-target').hidden = true;
  $('scene-caption').textContent = 'STAND BACK. SCIENCE IS HAPPENING.';
  document.querySelector('aside')!.inert = true;
  document.querySelector('aside')!.classList.add('locked');
  renderBuild(); tone(340, 0.12);
  $('status').textContent = 'Launch countdown started. Three, two, one.';
  if (matchMedia('(max-width: 720px)').matches) document.querySelector('.world-panel')!.scrollIntoView({ block: 'start', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth' });
});

function chart(f: Flight): string {
  const previous = state.previous;
  const maxHeight = Math.max(40, f.height, previous?.height ?? 0) * 1.1;
  const maxTime = Math.max(f.duration, previous?.duration ?? 0, 1);
  const points = (flight: Flight) => flight.samples.filter((_, i) => i % 12 === 0).map(s => `${8 + s.t / maxTime * 314},${78 - s.height / maxHeight * 65}`).join(' ');
  return `<svg class="flight-chart" viewBox="0 0 330 93" role="img" aria-label="Height over time. Orange is this flight${previous ? '; dashed green is the previous flight' : ''}."><path d="M8 78H322M8 43H322M8 10H322" stroke="#d8d9ca" stroke-dasharray="3 5"/>${previous ? `<polyline points="${points(previous)}" fill="none" stroke="#879580" stroke-width="2" stroke-dasharray="4 4"/>` : ''}<polyline points="${points(f)}" fill="none" stroke="#c55f39" stroke-width="2.5"/><text x="8" y="91" fill="#6a7867" font-size="8" font-family="monospace">LAUNCH</text><text x="322" y="91" text-anchor="end" fill="#6a7867" font-size="8" font-family="monospace">LANDING</text></svg>`;
}
function finish() {
  const f = state.flight!;
  state.mode = 'results';
  save.launches++; save.best = Math.max(save.best, f.height); save.last = { ...f.blueprint }; persist();
  $('flight-hud').hidden = true;
  const delta = state.previous ? f.height - state.previous.height : null;
  const newBest = f.height > previousBest + 0.05;
  const badge = f.burst ? 'A SPECTACULAR LEARNING EXPERIENCE' : f.height >= 40 ? 'TREETOPS CLEARED. CLUB APPROVED.' : newBest ? 'A NEW PERSONAL BEST' : 'ANOTHER EXPERIMENT IN THE BOOKS';
  $('results').innerHTML = `<div class="report-top"><span>FIELD NOTES / FLIGHT ${String(save.launches).padStart(3, '0')}</span><span>↗</span></div><p class="eyebrow result-badge">${badge}</p><h2 id="result-title">${f.burst ? 'Well, that happened.' : f.tumbleAt !== null ? 'A little wobbly. A lot learned.' : 'Look at that thing go.'}</h2><div class="result-height">${f.height.toFixed(1)}<span>METERS HIGH</span></div><div class="result-stats"><span>${delta === null ? 'YOUR FIRST FLIGHT' : `${delta >= 0 ? '+' : ''}${delta.toFixed(1)} m VS. LAST FLIGHT`}</span><span>${f.duration.toFixed(1)} s AIRTIME</span></div>${chart(f)}<p class="diagnosis">${f.diagnosis}</p><div class="suggestion"><span>NEXT EXPERIMENT</span><p>${f.suggestion}</p></div><button id="retry" class="primary">Back to the workbench <span>↶</span></button><p class="report-footnote">Your design is saved. Change one thing and try again.</p>`;
  $('results').hidden = false; $('results').focus();
  $('retry').addEventListener('click', retry);
  $('best').innerHTML = `${save.best.toFixed(1)} <small>m</small>`;
  $('status').textContent = `Flight complete. ${f.height.toFixed(1)} meters. ${f.diagnosis}`;
  tone(newBest ? 660 : 390, 0.3);
}
function retry() {
  state.previous = state.flight; state.flight = null;
  state.mode = 'build'; state.time = 0; paused = false;
  $('results').hidden = true; $('build-callout').hidden = false; $('field-target').hidden = false;
  $('trace-key').hidden = true;
  $('pause').textContent = 'Ⅱ'; $('pause').setAttribute('aria-label', 'Pause flight');
  $('scene-caption').textContent = 'SAME ROCKET. ONE SMALL CHANGE. BIG POSSIBILITIES.';
  document.querySelector('aside')!.inert = false;
  document.querySelector('aside')!.classList.remove('locked');
  $('world').setAttribute('aria-label', 'Your assembled bottle rocket on a workbench beside a lake');
  renderBuild(); $('launch').focus({ preventScroll: true });
  if (matchMedia('(max-width: 720px)').matches) document.querySelector('aside')!.scrollIntoView({ block: 'start', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth' });
}
document.addEventListener('keydown', e => {
  if (state.mode !== 'results') return;
  if (e.key === 'Escape') { e.preventDefault(); retry(); }
  // The result sheet has one action; keep keyboard focus on that action while it is open.
  if (e.key === 'Tab') { e.preventDefault(); $('retry').focus(); }
});
renderBuild();
const scene = new WorkshopScene(() => state);
const game = new Phaser.Game({ type: Phaser.AUTO, parent: 'world', transparent: true, scene: [scene], scale: { mode: Phaser.Scale.RESIZE, width: '100%', height: '100%' }, render: { antialias: true }, banner: false, audio: { noAudio: true } });
let countdownElapsed = 0;
let lastCountdown = 3;
game.events.on('step', (_time: number, delta: number) => {
  const dt = Math.min(delta / 1000, 0.06);
  if (state.mode === 'build') { countdownElapsed = 0; lastCountdown = 3; return; }
  if (state.mode === 'countdown') {
    countdownElapsed += dt;
    const remaining = Math.ceil(3 - countdownElapsed);
    if (remaining !== lastCountdown && remaining > 0) { $('countdown').textContent = String(remaining); tone(340, 0.12); lastCountdown = remaining; }
    if (countdownElapsed >= 3) {
      state.mode = 'flight'; $('countdown').hidden = true; $('flight-hud').hidden = false;
      $('trace-key').hidden = !state.previous;
      $('scene-caption').textContent = 'NO STEERING. JUST HOPE.'; tone(110, 0.8, 'sawtooth', 0.025);
      $('world').setAttribute('aria-label', 'The rocket is flying. The altitude readout tracks its height.');
    }
  } else if (state.mode === 'flight' && !paused) {
    state.time = Math.min(state.flight!.duration, state.time + dt * 1.35);
    const sample = sampleAt(state.flight!, state.time);
    $('altitude').innerHTML = `${sample.height.toFixed(1)}<small> m</small>`;
    $('flight-speed').textContent = `${Math.abs(sample.velocity).toFixed(1)} m/s`;
    $('flight-phase').textContent = state.flight!.burst && state.time > 0.3 ? 'BOTTLE BURST' : sample.powered ? 'POWERED ASCENT' : sample.velocity > 0 ? 'COASTING UP' : 'COMING BACK DOWN';
    if (state.time >= state.flight!.duration) finish();
  }
});
// Expose read-only snapshots only during development, for diagnosing real playthroughs.
if (import.meta.env.DEV) Object.defineProperty(window, '__rocketDebug', { get: () => ({ mode: state.mode, blueprint: { ...state.blueprint }, time: state.time, height: state.flight?.height, previous: state.previous?.height }) });
