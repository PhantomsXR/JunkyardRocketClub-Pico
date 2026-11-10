export type Category = 'bottle' | 'nozzle' | 'fins' | 'nose';
export interface Part { id: string; category: Category; name: string; description: string; cost: number; mass: number }
export const PARTS: Part[] = [
  { id: 'soda', category: 'bottle', name: 'Soda bottle', description: 'Lightweight · 500 ml', cost: 2, mass: 0.035 },
  { id: 'jug', category: 'bottle', name: 'Big gulp', description: 'More capacity · more mass', cost: 4, mass: 0.075 },
  { id: 'narrow', category: 'nozzle', name: 'Bottle cap', description: 'A gentle, longer burn', cost: 1, mass: 0.008 },
  { id: 'wide', category: 'nozzle', name: 'Garden nozzle', description: 'A short, powerful kick', cost: 3, mass: 0.02 },
  { id: 'cardboard', category: 'fins', name: 'Cardboard fins', description: 'Light · a little wobbly', cost: 1, mass: 0.015 },
  { id: 'plastic', category: 'fins', name: 'Plastic fins', description: 'Steady · extra drag', cost: 3, mass: 0.04 },
  { id: 'paper', category: 'nose', name: 'Paper cone', description: 'Light · low drag', cost: 1, mass: 0.006 },
  { id: 'cork', category: 'nose', name: 'Cork nose', description: 'Heavier · better balance', cost: 2, mass: 0.03 },
];
export interface Blueprint { bottle: string; nozzle: string; fins: string | null; nose: string | null; water: number; pressure: number }
export const DEFAULT_BLUEPRINT: Blueprint = { bottle: 'soda', nozzle: 'narrow', fins: null, nose: 'paper', water: 35, pressure: 60 };
export const BUDGET = 10;
export function partsOf(b: Blueprint): Part[] { return PARTS.filter(p => b[p.category] === p.id); }
export function costOf(b: Blueprint): number { return partsOf(b).reduce((sum, p) => sum + p.cost, 0); }
export function validate(b: Blueprint): string | null {
  if (!PARTS.some(p => p.category === 'bottle' && p.id === b.bottle)) return 'Add a bottle to get started.';
  if (!PARTS.some(p => p.category === 'nozzle' && p.id === b.nozzle)) return 'Your rocket needs a nozzle.';
  if (!b.fins) return 'Attach a set of fins before launch.';
  if (costOf(b) > BUDGET) return `Over budget by ${costOf(b) - BUDGET} scrap. Swap a part.`;
  return null;
}
export interface Sample { t: number; height: number; velocity: number; x: number; angle: number; powered: boolean }
export interface Flight {
  samples: Sample[]; height: number; duration: number; burnout: number; burst: boolean;
  tumbleAt: number | null; diagnosis: string; suggestion: string; blueprint: Blueprint;
}
// Toy physics in game units. Fixed-step integration makes a blueprint repeatable at any display FPS.
export function simulate(b: Blueprint): Flight {
  const samples: Sample[] = [];
  const dt = 1 / 120;
  const capacity = b.bottle === 'jug' ? 0.85 : 0.5;
  const dryMass = partsOf(b).reduce((sum, p) => sum + p.mass, 0.025);
  const wide = b.nozzle === 'wide';
  const initialWater = capacity * b.water / 100;
  const flow = wide ? 0.35 : 0.17;
  const burnout = initialWater / flow;
  const burst = b.pressure > (b.bottle === 'jug' ? 88 : 82);
  const unstable = b.fins === 'cardboard' && b.nose !== 'cork' && b.pressure > 66;
  let t = 0, height = 0, velocity = 0, peak = 0;
  let tumbleAt: number | null = null;
  for (let i = 0; i < 7200; i++) {
    const powered = t < burnout && !(burst && t >= 0.3);
    if (unstable && !powered && velocity > 3 && tumbleAt === null) tumbleAt = t;
    const tumbling = tumbleAt !== null;
    const water = Math.max(0, initialWater - flow * t);
    const mass = dryMass + water;
    const thrust = powered ? (wide ? 21 : 12.5) * (b.pressure / 100) * Math.max(0.25, 1 - t / (burnout * 1.65)) : 0;
    const dragCoefficient = (b.nose === 'paper' ? 0.0012 : b.nose === 'cork' ? 0.00165 : 0.0024)
      + (b.fins === 'plastic' ? 0.00045 : 0.0002) + (tumbling ? 0.011 : 0);
    const drag = dragCoefficient * velocity * Math.abs(velocity);
    velocity += (thrust / mass - 9.81 - drag / mass) * dt;
    height = Math.max(0, height + velocity * dt);
    peak = Math.max(peak, height);
    const angle = burst && t > 0.3 ? (t - 0.3) * 5 : tumbling ? (t - tumbleAt!) * 3 : Math.sin(t * 5) * (b.fins === 'plastic' ? 0.025 : 0.075);
    samples.push({ t, height, velocity, x: tumbling ? (t - tumbleAt!) * 6 : Math.sin(t * 0.8) * 1.5, angle, powered });
    if (t > Math.max(burnout, 0.5) && height <= 0 && velocity < 0) break;
    t += dt;
  }
  let diagnosis = 'A clean flight. Your rocket stayed upright through its coast to the top.';
  let suggestion = 'Try changing just the nozzle, then compare the two flight traces.';
  if (burst) { diagnosis = 'The bottle burst 0.3 seconds after launch. Pressure exceeded its game limit.'; suggestion = `Lower pressure to ${b.bottle === 'jug' ? 88 : 82}% or below and keep the rest of this design.`; }
  else if (tumbleAt !== null) { diagnosis = `Your rocket started tumbling at ${tumbleAt.toFixed(1)} seconds, just after thrust ended. The extra drag cut the climb short.`; suggestion = 'Try plastic fins or a cork nose to keep this high-pressure design balanced.'; }
  else if (b.water > 55) { diagnosis = 'A heavy start. Your large water load used much of the thrust just getting off the pad.'; suggestion = 'Try 30–45% water with the same parts and pressure.'; }
  else if (b.water < 22) { diagnosis = 'Thrust ended early. The rocket ran out of water before building much speed.'; suggestion = 'Try adding water to extend the burn. Start around 35%.'; }
  else if (b.pressure < 40) { diagnosis = 'A gentle launch. Low pressure limited the speed before the coast.'; suggestion = 'Try a little more pressure. The orange zone marks the bottle’s game limit.'; }
  return { samples, height: peak, duration: samples.at(-1)!.t, burnout, burst, tumbleAt, diagnosis, suggestion, blueprint: { ...b } };
}
export function sampleAt(flight: Flight, t: number): Sample {
  return flight.samples[Math.min(flight.samples.length - 1, Math.max(0, Math.floor(t * 120)))];
}
