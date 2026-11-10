# Junkyard Rocket Club — browser prototype

A standalone Phaser + TypeScript + Vite prototype, separate from the Unity project.

## Run

Requires Node.js 22.18+ (native TypeScript stripping for simulation tests) and npm.

```sh
npm install
npm run dev
```

Open the Local URL printed by Vite. `npm run build` type-checks and builds `dist/`; `npm run preview` serves that build. `npm test` checks simulation behavior and challenge balance.

## Play

1. Choose parts by clicking or tapping their cards. Add fins to complete the starter design.
2. Adjust water and pressure. Stay within the 10-scrap budget. The orange pressure range marks the bottle's burst zone.
3. Launch and watch the flight; pause/resume is available beside the altitude readout.
4. Read the flight report, then return to the workbench. Change one variable and compare against the previous flight.

The 40 m challenge is achievable with available parts. Launches and retries are free. Blueprint, personal best, launch count, and the last completed design persist locally when browser storage is available. Remove buttons and Undo support experimentation. Card buttons and sliders support keyboard operation. Escape returns from results to editing.

## Structure

- `src/simulation.ts`: part data, assembly rules, fixed-step toy physics, and evidence-based flight reports. No Phaser dependency.
- `src/scene.ts`: procedural lake, workbench, rocket visuals, and current/previous flight traces.
- `src/main.ts`: build → countdown → flight → results state flow, DOM controls, optional synthesized sound, storage.
- `src/style.css`: desktop and mobile UI, focus styles, and reduced-motion support for UI transitions.

Flight is simulated at 120 Hz and played at 1.35× speed. Gameplay units are simplified for a predictable toy simulation. There is no flight steering, server, account system, multiplayer, or real-world engineering model. All art is drawn locally in Phaser/SVG. Google Fonts is optional, with system font fallbacks.

## Verification

Run `npm test` and `npm run build`. Browser QA should cover first launch, missing parts, over-budget builds, pressure failure, report → retry, pause/resume, previous trace, persistence after reload, and desktop/mobile layout. Browser evidence is written to ignored `output/playwright/` when captured.
