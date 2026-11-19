const rocketTimeline = {
  release: 1300,
  burnout: 3650,
  peak: 5650,
  end: 6450,
};

const rocketStages = [
  { name: 'demoReady', explanation: 'demoReadyCopy', still: 0 },
  { name: 'demoThrust', explanation: 'demoThrustCopy', still: 2550 },
  { name: 'demoCoast', explanation: 'demoCoastCopy', still: rocketTimeline.peak },
];

function drawWaterRocket(context, elapsed) {
  const { release, burnout, peak } = rocketTimeline;
  const clamp = (value) => Math.max(0, Math.min(1, value));
  const powered = clamp((elapsed - release) / (burnout - release));
  const coasting = clamp((elapsed - burnout) / (peak - burnout));
  const lift = 72 * powered ** 1.6 + 46 * (1 - (1 - coasting) ** 2);
  const thrust = elapsed >= release && elapsed < burnout
    ? clamp((elapsed - release) / 160) * (1 - powered ** 3)
    : 0;

  function polygon(points, fill, stroke) {
    context.beginPath();
    context.moveTo(...points[0]);
    for (const point of points.slice(1)) context.lineTo(...point);
    context.closePath();
    context.fillStyle = fill;
    context.fill();
    if (stroke) {
      context.strokeStyle = stroke;
      context.stroke();
    }
  }

  function strokeLine(x1, y1, x2, y2, color, width = 2) {
    context.beginPath();
    context.moveTo(x1, y1);
    context.lineTo(x2, y2);
    context.strokeStyle = color;
    context.lineWidth = width;
    context.stroke();
  }

  function ellipse(x, y, width, height, fill) {
    context.beginPath();
    context.ellipse(x, y, width, height, 0, 0, Math.PI * 2);
    context.fillStyle = fill;
    context.fill();
  }

  function bottlePath() {
    context.beginPath();
    context.moveTo(-52, -181);
    context.quadraticCurveTo(-62, -176, -62, -161);
    context.lineTo(-62, -74);
    context.bezierCurveTo(-62, -47, -44, -40, -24, -26);
    context.quadraticCurveTo(-16, -20, -16, -11);
    context.lineTo(16, -11);
    context.quadraticCurveTo(16, -20, 24, -26);
    context.bezierCurveTo(44, -40, 62, -47, 62, -74);
    context.lineTo(62, -161);
    context.quadraticCurveTo(62, -176, 52, -181);
    context.closePath();
  }

  context.save();
  context.lineJoin = 'round';
  context.lineCap = 'round';
  const sky = context.createLinearGradient(0, 0, 0, 500);
  sky.addColorStop(0, '#14333d');
  sky.addColorStop(1, '#224a58');
  context.fillStyle = sky;
  context.fillRect(0, 0, 800, 500);

  for (let x = 40; x < 800; x += 40) strokeLine(x, 0, x, 500, '#b8e8ef12', 1);
  for (let y = 20; y < 500; y += 40) strokeLine(0, y, 800, y, '#b8e8ef12', 1);

  const center = 400;
  const pad = 419;
  if (lift > 1) {
    context.setLineDash([4, 8]);
    strokeLine(center, pad - lift, center, pad, '#dbebde70');
    context.setLineDash([]);
  }

  ellipse(center, pad + 25, 128, 25, '#14333d');
  ellipse(center, pad + 22, 94, 17, '#193324');
  ellipse(center, pad + 12, 94, 17, '#376462');
  ellipse(center, pad + 9, 57, 10, '#193324');

  context.translate(center, pad - lift);

  // Blue strokes are the expelled water. The gold arrow shows the opposing thrust.
  if (thrust > 0) {
    for (let index = 0; index < 19; index += 1) {
      const age = ((elapsed - release) / 265 + index * 0.211) % 1;
      const spread = Math.sin(index * 97) * (7 + age * 36);
      const distance = age * (60 + thrust * 42);
      context.globalAlpha = thrust * (1 - age) * 0.88;
      strokeLine(spread * 0.5, 6 + distance * 0.73, spread, 10 + distance, '#b8e8ef', 1.5 + 3 * (1 - age));
    }
    context.globalAlpha = thrust;
    const jet = context.createLinearGradient(0, 8, 0, 108);
    jet.addColorStop(0, '#e0f7f6');
    jet.addColorStop(1, '#52daf200');
    polygon([[-12, 7], [12, 7], [25, 104], [-25, 104]], jet);
    context.globalAlpha = 0.4 + thrust * 0.6;
    strokeLine(135, -59, 135, -163, '#ffbe2e', 5);
    strokeLine(135, -163, 123, -148, '#ffbe2e', 5);
    strokeLine(135, -163, 147, -148, '#ffbe2e', 5);
    context.globalAlpha = 1;
  }

  context.lineWidth = 2;
  polygon([[-54, -85], [-111, -32], [-104, -4], [-41, -39]], '#347995', '#a8d7e6');
  polygon([[54, -85], [111, -32], [104, -4], [41, -39]], '#347995', '#a8d7e6');

  bottlePath();
  context.save();
  context.clip();
  const bottle = context.createLinearGradient(-62, 0, 62, 0);
  bottle.addColorStop(0, '#689aa2');
  bottle.addColorStop(0.22, '#396979');
  bottle.addColorStop(0.77, '#407581');
  bottle.addColorStop(1, '#7bb5c0');
  context.fillStyle = bottle;
  context.fillRect(-64, -183, 128, 173);

  if (powered < 1) {
    const waterTop = -84 + 73 * powered ** 0.8;
    const ripple = Math.sin(elapsed / 155) * 3 * thrust;
    const liquid = context.createLinearGradient(0, waterTop, 0, -11);
    liquid.addColorStop(0, '#52daf2');
    liquid.addColorStop(1, '#0081a1');
    context.beginPath();
    context.moveTo(-65, waterTop);
    context.bezierCurveTo(-20, waterTop + ripple, 25, waterTop - ripple, 65, waterTop);
    context.lineTo(65, -10);
    context.lineTo(-65, -10);
    context.closePath();
    context.fillStyle = liquid;
    context.fill();
    context.strokeStyle = '#b8e8ef';
    context.lineWidth = 2;
    context.stroke();
  }

  strokeLine(-45, -159, -45, -75, '#dbf6ed8c', 5);
  for (const rib of [-157, -141, -125]) strokeLine(-53, rib, 53, rib, '#b8e8ef50', 2);
  context.restore();

  bottlePath();
  context.strokeStyle = '#b8e8ef';
  context.lineWidth = 3;
  context.stroke();

  polygon([[-60, -180], [0, -246], [60, -180]], '#e5c087', '#ffe3b3');
  polygon([[0, -246], [20, -181], [60, -180]], '#b38a57');
  polygon([[-63, -183], [63, -183], [63, -173], [-63, -173]], '#d2a16d');
  polygon([[-19, -13], [19, -13], [19, 1], [10, 1], [10, 8], [-10, 8], [-10, 1], [-19, 1]], '#e5c087', '#ffe3b3');
  context.restore();
}

function mountRocketDemo(copy) {
  const canvas = document.querySelector('#rocket-canvas');
  const context = canvas.getContext('2d');
  if (!context) return () => {};

  const button = document.querySelector('#demo-action');
  const phase = document.querySelector('#demo-phase');
  const explanation = document.querySelector('#demo-explanation');
  const motion = matchMedia('(prefers-reduced-motion: reduce)');
  let elapsed = 0;
  let stage = 0;
  let start = 0;
  let frame = 0;

  function refresh() {
    const step = rocketStages[stage];
    phase.textContent = copy(step.name);
    explanation.textContent = copy(step.explanation);
    let action = 'demoPlay';
    if (motion.matches) action = stage === rocketStages.length - 1 ? 'demoReplay' : 'demoNext';
    else if (frame) action = 'demoPause';
    else if (elapsed >= rocketTimeline.end) action = 'demoReplay';
    else if (elapsed > 0) action = 'demoResume';
    button.textContent = copy(action);
  }

  function render() {
    const scale = Math.min(2.5, window.devicePixelRatio || 1);
    const pixels = Math.round(canvas.clientWidth * scale);
    if (pixels > 0 && pixels !== canvas.width) {
      canvas.width = pixels;
      canvas.height = Math.round(pixels * 5 / 8);
    }
    context.setTransform(canvas.width / 800, 0, 0, canvas.height / 500, 0, 0);
    drawWaterRocket(context, elapsed);
  }

  function advance(now) {
    elapsed = Math.min(rocketTimeline.end, now - start);
    const nextStage = elapsed < rocketTimeline.release ? 0 : elapsed < rocketTimeline.burnout ? 1 : 2;
    const stageChanged = nextStage !== stage;
    stage = nextStage;
    frame = elapsed < rocketTimeline.end ? requestAnimationFrame(advance) : 0;
    render();
    if (stageChanged || !frame) refresh();
  }

  button.addEventListener('click', () => {
    if (motion.matches) {
      stage = (stage + 1) % rocketStages.length;
      elapsed = rocketStages[stage].still;
      render();
    } else if (frame) {
      cancelAnimationFrame(frame);
      frame = 0;
    } else {
      if (elapsed >= rocketTimeline.end) {
        elapsed = 0;
        stage = 0;
        render();
      }
      start = performance.now() - elapsed;
      frame = requestAnimationFrame(advance);
    }
    refresh();
  });

  motion.addEventListener('change', () => {
    cancelAnimationFrame(frame);
    frame = 0;
    elapsed = motion.matches ? rocketStages[stage].still : 0;
    if (!motion.matches) stage = 0;
    render();
    refresh();
  });

  document.querySelector('#rocket-demo').hidden = false;
  new ResizeObserver(render).observe(canvas);
  render();
  refresh();
  return refresh;
}
