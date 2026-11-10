import Phaser from 'phaser';
import { type Blueprint, type Flight, type Sample, sampleAt } from './simulation';

export interface WorldState { mode: 'build' | 'countdown' | 'flight' | 'results'; blueprint: Blueprint; flight: Flight | null; previous: Flight | null; time: number; countdown: number }

export class WorkshopScene extends Phaser.Scene {
  private art!: Phaser.GameObjects.Graphics;
  private rocket!: Phaser.GameObjects.Graphics;
  private labels: Phaser.GameObjects.Text[] = [];
  private state: () => WorldState;
  constructor(state: () => WorldState) { super('workshop'); this.state = state; }
  create() {
    this.art = this.add.graphics();
    this.rocket = this.add.graphics();
    for (let i = 0; i < 6; i++) this.labels.push(this.add.text(0, 0, '', { fontFamily: 'monospace', fontSize: '12px', color: '#577166' }));
    this.game.events.emit('world-ready');
  }
  update() {
    const { width, height } = this.scale;
    const sx = width / 1000, sy = height / 700;
    const g = this.art.clear().setScale(sx, sy);
    const s = this.state();
    const flight = s.flight;
    const sample = flight ? sampleAt(flight, s.time) : null;
    const airborne = s.mode === 'flight' || s.mode === 'results';
    const camera = airborne && sample ? Math.max(0, sample.height * 3 - 255) : 0;
    const ground = 530 + camera;

    g.fillStyle(0xdce7dd).fillRect(0, 0, 1000, 700);
    g.fillStyle(0xe5ebe0).fillCircle(740, 100 + camera * 0.06, 140);
    g.fillStyle(0xf4f0d9).fillCircle(754, 115 + camera * 0.06, 43);
    this.cloud(g, 160, 110 + camera * 0.1, 1.1);
    this.cloud(g, 610, 225 + camera * 0.12, 0.7);
    this.cloud(g, 910, 310 + camera * 0.1, 0.9);
    g.fillStyle(0xb7ccbc).fillPoints([{x:0,y:ground-140},{x:100,y:ground-210},{x:220,y:ground-135},{x:360,y:ground-245},{x:570,y:ground-100},{x:730,y:ground-190},{x:1000,y:ground-110},{x:1000,y:900},{x:0,y:900}], true);
    g.fillStyle(0x94b5a1).fillPoints([{x:0,y:ground-55},{x:150,y:ground-125},{x:330,y:ground-42},{x:620,y:ground-130},{x:840,y:ground-30},{x:1000,y:ground-90},{x:1000,y:1000},{x:0,y:1000}], true);
    g.fillStyle(0xacc9bd).fillRect(0, ground - 30, 1000, 500);
    g.lineStyle(2, 0xd5e2d4, 0.6);
    for (let i = 0; i < 24; i++) {
      const x = (i * 137) % 1000, y = ground - 15 + (i * 37) % 160;
      g.lineBetween(x, y, x + 30 + i % 4 * 20, y);
    }
    g.fillStyle(0x758e62).fillEllipse(500, ground + 112, 1300, 160);
    g.fillStyle(0x8a9d6f).fillEllipse(150, ground + 170, 1050, 190);
    for (let i = 0; i < 25; i++) {
      const x = i * 43 + 5, y = ground + 120 + Math.sin(i * 3) * 30;
      g.lineStyle(2, 0x607950, 0.5).lineBetween(x, y, x - 3, y - 9).lineBetween(x, y, x + 4, y - 12);
    }
    // Fence, trees and launch flag establish scale without getting in the flight path.
    g.lineStyle(4, 0x647961).lineBetween(780, ground + 64, 1000, ground + 64).lineBetween(780, ground + 86, 1000, ground + 86);
    for (let x = 790; x < 1000; x += 50) g.fillStyle(0x72866b).fillRect(x, ground + 40, 7, 75);
    for (const [x, y, size] of [[80,ground-45,55],[130,ground-28,40],[900,ground-55,65]]) {
      g.fillStyle(0x6d7d60).fillRect(x - 4, y, 8, 90);
      g.fillStyle(0x6d916f).fillCircle(x, y, size).fillCircle(x - 20, y + 15, size * 0.75);
    }
    g.lineStyle(3, 0x4e6756).lineBetween(670, ground - 60, 670, ground + 60);
    g.fillStyle(0xcf623d).fillTriangle(672, ground - 60, 735, ground - 44, 672, ground - 28);

    this.labels.forEach(l => l.setVisible(false));
    if (airborne) {
      const maxHeight = Math.max(80, (flight?.height ?? 80) * 1.15);
      const step = maxHeight > 150 ? 50 : 20;
      for (let i = 0; i < 6; i++) {
        const h = i * step;
        const y = ground - h * 3;
        if (y < 20 || y > 650) continue;
        g.lineStyle(1, 0x537565, 0.22);
        for (let x = 24; x < 950; x += 16) g.lineBetween(x, y, x + 5, y);
        this.labels[i].setText(`${h} m`).setPosition(24 * sx, (y - 20) * sy).setVisible(true).setFontSize(Math.max(10, 12 * sx));
      }
      if (s.previous) this.trace(g, s.previous, ground, s.previous.duration, 0xf6f0dd, 0.65, true);
      if (flight) this.trace(g, flight, ground, s.time, 0xd0643e, 0.8, false);
      const targetY = ground - 40 * 3;
      if (targetY > 15 && targetY < 650) {
        g.lineStyle(2, 0xb17e3b, 0.5);
        for (let x = 350; x < 720; x += 14) g.lineBetween(x, targetY, x + 6, targetY);
      }
    }

    // A timber workbench becomes a small launch stand when the rocket leaves it.
    g.fillStyle(0x3b5944, 0.16).fillEllipse(490, ground + 90, 310, 28);
    g.fillStyle(0x8c6945).fillRect(345, ground + 20, 16, 100).fillRect(625, ground + 20, 16, 100);
    g.fillStyle(0xa27c50).fillRect(325, ground, 335, 24);
    g.fillStyle(0xbc9564).fillRect(315, ground - 8, 355, 14);
    g.lineStyle(2, 0x7f6041, 0.4).lineBetween(335, ground + 6, 640, ground + 6);
    g.fillStyle(0x3b564b).fillRoundedRect(455, ground - 24, 78, 17, 3);
    g.lineStyle(4, 0x526b60).lineBetween(476, ground - 24, 476, ground - 90);
    if (!airborne) {
      g.lineStyle(2, 0xd5c99e).strokeEllipse(501, ground - 15, 130, 24);
      if (!s.blueprint.fins) {
        g.lineStyle(2, 0x9b7848, 0.6);
        for (let i = 0; i < 6; i++) g.lineBetween(424 + i * 5, ground - 105 + i * 9, 428 + i * 5, ground - 98 + i * 9);
      }
    }
    const rx = 500 + (airborne && sample ? sample.x * 3 : 0);
    const ry = airborne && sample ? ground - 77 - sample.height * 3 : ground - 135;
    const rocketScale = airborne ? 0.55 : 1.35;
    const r = this.rocket.clear().setPosition(rx * sx, ry * sy).setScale(sx * rocketScale, sy * rocketScale).setRotation(airborne ? sample?.angle ?? 0 : -0.045);
    const b = s.blueprint;
    if (airborne && sample?.powered && s.time > 0) {
      r.fillStyle(0xf8f3dc, 0.7).fillTriangle(-9, 64, 9, 64, Math.sin(s.time * 60) * 5, 120 + Math.sin(s.time * 90) * 12);
      r.fillStyle(0xc8e3db, 0.8).fillTriangle(-5, 64, 5, 64, 0, 102);
    }
    if (b.fins) {
      const finColor = b.fins === 'plastic' ? 0x516f5d : 0xc78b57;
      r.fillStyle(finColor).fillTriangle(-24, 8, -53, 57, -23, 51).fillTriangle(24, 8, 53, 57, 23, 51);
      r.lineStyle(1, 0x554f3d, 0.55).lineBetween(-27, 25, -44, 50).lineBetween(27, 25, 44, 50);
    }
    const bw = b.bottle === 'jug' ? 70 : 54;
    r.fillStyle(0xcce5d6).fillRoundedRect(-bw / 2, -60, bw, 104, 15);
    r.lineStyle(2, 0x4e7765).strokeRoundedRect(-bw / 2, -60, bw, 104, 15);
    const water = airborne && sample ? Math.max(0, b.water * (1 - s.time / (flight?.burnout ?? 1))) : b.water;
    r.fillStyle(0x79b8ae, 0.9).fillRoundedRect(-bw / 2 + 3, 41 - 94 * water / 100, bw - 6, 94 * water / 100 + 1, 5);
    r.fillStyle(0xf5f0dc).fillRect(-bw / 2 - 2, -33, bw + 4, 31);
    r.fillStyle(0xd36742).fillRect(-bw / 2 - 2, -25, bw + 4, 15);
    r.lineStyle(2, 0xf5f0dc, 0.8).lineBetween(-bw / 2 + 8, -47, -bw / 2 + 8, -38).lineBetween(-bw / 2 + 8, 5, -bw / 2 + 8, 26);
    r.fillStyle(0x9dbbaa).fillRect(-10, 44, 20, 14);
    r.fillStyle(b.nozzle === 'wide' ? 0x617b66 : 0xcd653e).fillRoundedRect(b.nozzle === 'wide' ? -15 : -10, 55, b.nozzle === 'wide' ? 30 : 20, 10, 2);
    if (b.nose === 'paper') {
      r.fillStyle(0xf3e7c8).fillTriangle(-bw / 2 - 2, -57, 0, -104, bw / 2 + 2, -57);
      r.lineStyle(1, 0x9e8e68).lineBetween(0, -104, 9, -57);
    } else if (b.nose === 'cork') {
      r.fillStyle(0xac8457).fillRoundedRect(-bw / 2, -80, bw, 23, 8);
      r.fillStyle(0x795d3d).fillCircle(-9, -70, 2).fillCircle(10, -65, 1.5);
    }
    if (flight?.burst && s.time > 0.3 && airborne) {
      r.clear();
      for (let i = 0; i < 12; i++) {
        const a = i * 2.4, distance = Math.min(100, (s.time - 0.3) * 50);
        r.fillStyle(i % 3 ? 0xbcd5c7 : 0xd36742, Math.max(0, 1 - s.time / 4)).fillTriangle(Math.cos(a)*distance,Math.sin(a)*distance,Math.cos(a)*distance+9,Math.sin(a)*distance+2,Math.cos(a)*distance+4,Math.sin(a)*distance+12);
      }
    }
  }
  private cloud(g: Phaser.GameObjects.Graphics, x: number, y: number, size: number) {
    g.fillStyle(0xf3f2e6, 0.73).fillEllipse(x,y,120*size,28*size).fillEllipse(x-15*size,y-13*size,55*size,40*size).fillEllipse(x+25*size,y-10*size,50*size,30*size);
  }
  private trace(g: Phaser.GameObjects.Graphics, flight: Flight, ground: number, until: number, color: number, alpha: number, dotted: boolean) {
    g.lineStyle(dotted ? 2 : 3, color, alpha);
    for (let i = 12; i < flight.samples.length && flight.samples[i].t <= until; i += 12) {
      if (dotted && i % 24 === 0) continue;
      const a: Sample = flight.samples[i-12], b: Sample = flight.samples[i];
      g.lineBetween(500 + a.x * 3 + (dotted ? -35 : 0), ground - 77 - a.height * 3, 500 + b.x * 3 + (dotted ? -35 : 0), ground - 77 - b.height * 3);
    }
  }
}
