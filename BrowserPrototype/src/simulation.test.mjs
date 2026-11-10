import test from 'node:test';
import assert from 'node:assert/strict';
import { simulate, sampleAt, validate, costOf, BUDGET, DEFAULT_BLUEPRINT } from './simulation.ts';

const starter = { ...DEFAULT_BLUEPRINT, fins: 'cardboard' };
test('a complete launch is repeatable and returns to the ground', () => {
  const a = simulate(starter), b = simulate(starter);
  assert.deepEqual(a, b);
  assert.ok(a.height > 15 && a.height < 40);
  assert.equal(a.samples.at(-1).height, 0);
  assert.ok(a.samples.every(s => Number.isFinite(s.height) && s.height >= 0));
  assert.equal(sampleAt(a, 1000), a.samples.at(-1));
});
test('assembly validation blocks missing fins and overspending', () => {
  assert.match(validate(DEFAULT_BLUEPRINT), /fins/);
  assert.equal(validate(starter), null);
  const expensive = { ...starter, bottle: 'jug', nozzle: 'wide', fins: 'plastic', nose: 'cork' };
  assert.ok(costOf(expensive) > BUDGET);
  assert.match(validate(expensive), /Over budget/);
});
test('stability changes give a useful high-pressure experiment', () => {
  const unstable = simulate({ ...starter, pressure: 80 });
  const stable = simulate({ ...starter, pressure: 80, fins: 'plastic' });
  assert.ok(unstable.tumbleAt !== null);
  assert.equal(stable.tumbleAt, null);
  assert.ok(stable.height > unstable.height);
  assert.match(unstable.diagnosis, /tumbling/);
});
test('overpressure has a reproducible burst and a specific recovery suggestion', () => {
  const f = simulate({ ...starter, pressure: 84 });
  assert.equal(f.burst, true);
  assert.ok(f.height < simulate(starter).height);
  assert.match(f.suggestion, /82%/);
  assert.equal(simulate({ ...starter, pressure: 82 }).burst, false);
});
test('the height challenge is achievable within the budget', () => {
  const b = { ...starter, bottle: 'jug', fins: 'plastic', water: 50, pressure: 88 };
  assert.equal(validate(b), null);
  const f = simulate(b);
  assert.ok(f.height >= 40);
  assert.equal(f.burst, false);
});
test('both water extremes yield distinct, actionable reports', () => {
  const low = simulate({ ...starter, water: 10 });
  const high = simulate({ ...starter, water: 75 });
  assert.match(low.diagnosis, /ran out of water/);
  assert.match(high.diagnosis, /heavy start/i);
  assert.notEqual(low.height, high.height);
});
