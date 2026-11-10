# MR tabletop UI workflow update

- Material categories replace the material items within their existing row. Outgoing items finish their exit before the category tiles are created; choosing a category performs the reverse transition. Interaction stays blocked on moving tiles.
- The coin amount is the last aligned slot of the permanent first row. Menu utilities no longer contain the wallet.
- Completing assembly exposes liquid and gas categories in the second row. Their choices open descriptive tooltips; composition changes only after explicit confirmation. Changing propellant clears the previous pressure through the existing preparation rules.
- Water and pressure arcs share the dock plane height. Their captions and values are fixed below the arcs. Pressure uses white/orange/red gradients derived from the weakest bottle and the real pressure limit. These three colours are editable in each XR UIColor Palette.
- Assembly presentation now interpolates from the workbench to the launch pad using the production transfer progress, including its model fitting. The replay datum seats the lowest connected geometry on the pad instead of placing the bottle centre at the pad surface.
- Solo tabletop automatically starts countdown after transfer and challenge locking finish. Mobile behaviour and multiplayer launch authority remain on their existing paths. The bottom annulus stays visible during countdown and ignores rotation input.
- Results directly show a flight plot, flight metrics and advice. Only Return to modify and Save blueprint remain as actions. The results canvas tracks the head at 0.35 m; its save modal also faces the head. The MR table and working UI keep their anchors.

Validation uses native fingertip clicks and drags, real socket assembly, propellant confirmation, production mounting/countdown/flight, blueprint saving, head movement and returning to assembly. Current results and captures are written beside this file. Headset validation has not been performed by this editor workflow.
