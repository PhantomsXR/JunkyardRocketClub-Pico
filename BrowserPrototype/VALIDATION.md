# Browser prototype verification — 2026-11-01

## Automated checks

- `npm test`: six passing simulation tests covering deterministic flight and landing, assembly/budget validation, stability tradeoffs, overpressure recovery, challenge feasibility, and water extremes.
- `npm run build`: TypeScript check and Vite production build pass. Vite reports a bundle-size advisory for the Phaser-containing bundle (approximately 340 kB gzip).

## Browser playthrough

Verified in the Codex in-app Chromium browser using the local Vite server.

- Eight selectable part cards and a rendered Phaser canvas appear on boot.
- Missing fins disable launch and show a specific assembly hint.
- Fins install visually and enable launch.
- Countdown transitions to flight; assembly is locked while watching.
- Pause changes to Resume and stops flight advancement; resuming completes the flight.
- High-pressure cardboard fins produce a tumbling report (observed 29.7 m with the large bottle, 35% water, 76% pressure).
- At 100% pressure the large bottle bursts; the report shows 2.6 m and recommends reducing pressure to 88% or below.
- Results preserve the blueprint; returning to the workbench enables editing.
- Expensive parts produce “Over budget by 1 scrap” and disable launch. Undo restores the previous nozzle and a valid budget.
- The large bottle, bottle cap, plastic fins, paper cone, 50% water, and 88% pressure reach 57.2 m for 9 scrap.
- Best height, selected parts, and tuning survive loading a separate tab. Previous-flight comparison appears in subsequent reports and in the flight view.
- Desktop layout checked at 1440×1000 and mobile at 390×844. Neither has horizontal overflow. Mobile launch scrolls to the field and retry returns to assembly.
- A fresh final desktop tab reports no browser warning/error logs.

## Captured evidence

Ignored local artifacts under `output/playwright/`:

- `desktop-workbench.jpg`
- `mobile-workbench.jpg`
- `mobile-results.jpg`

## Scope and limits

This verifies the prototype loop in one Chromium environment, with a simplified repeatable simulation. Safari/Firefox and physical touch devices have not been tested. Google Fonts uses system fallbacks when unavailable. No multiplayer or backend is included. Publication was skipped at the user's request; the app remains local.
