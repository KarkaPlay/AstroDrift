# Prompts for Run Perk icons

Generated with the built-in `image_gen.imagegen` tool on 2026-10-03. Each icon used its own generation call with `transparent_background: true`; all were generated as separate transparent PNGs. The generated 1254×1254 PNGs are preserved under `SourceOriginals/`. Production images were fitted to 220×220 within a transparent 256×256 square; the alpha channel was preserved.

## Shared prompt text

The following common text was prefixed to each asset-specific request:

```text
Use case: stylized-concept
Asset type: one isolated transparent 2D mobile game perk icon, single compact ship module.
Style/medium: cohesive polished game inventory icon, stylized hard-surface equipment, clear broad geometry, clean bevels, 2–4 large internal features only, crisp edges, simplified painted surfaces (not photorealistic, not vector glyph); white and pale titanium main body, charcoal recesses, restrained vivid green and amber status lights. Designed to sit on a dark card.
Composition/framing: single centered three-quarter view object, fills 82–88% of square in its longest dimension; bold contour with broad readable parts, silhouette must remain unmistakable when rendered at 96x96 pixels; transparent margin.
Lighting/mood: bright readable key light, subtle edge highlight, no large glow halo.
Materials/textures: clean ceramic armor and brushed metal, minimal surface texture.
Constraints: genuine transparent background and alpha; no card, tile, badge, frame, shadow blob, scene, other objects or colored background; no text, numbers, letters, logo or watermark; no tiny screws or fine textural noise.
```

## Asset-specific prompts

Each block below followed the shared text above. Its semantic label was included for planning only and was not to be rendered.

### `BulletSpeed` — Ускоритель снарядов

```text
Primary request: compact short ship-mounted launcher accelerator: thick cylindrical barrel and two broad luminous impulse coil rings around the bore, forceful straight energy streak exiting the muzzle. Keep silhouette compact and robust, unmistakably a propulsion/acceleration module, not a whole ship or ordinary bullet.
Semantic label for asset planning only (do not render): Projectile Accelerator.
```

### `FireRate` — Импульсный конденсатор

```text
Primary request: compact ship weapon pulse capacitor: a sturdy rectangular armored power module with three broad bright pulse cells arranged in a row and a central connector port, strong repeated rhythm suggesting rapid firing. No bar chart, no clock, no extra bullets.
Semantic label for asset planning only (do not render): Pulse Capacitor.
```

### `TurnSpeed` — Поворотники

```text
Primary request: small spacecraft nose/fuselage segment with two symmetric side-mounted wingtip indicator pods, one green and one amber lamp, each with one broad outward signal flare. Clearly a ship hardware part, playful literal turn signal, no car parts and no curved-arrow symbol.
Semantic label for asset planning only (do not render): Turn Signals.
```

### `BiggerBullets` — Калибратор ствола

```text
Primary request: front three-quarter view of an oversized spacecraft gun muzzle with one wide circular bore and a substantial calibration collar / adjustable metal ring around it. Bold heavy opening makes the larger caliber obvious; no target symbol, no loose bullet.
Semantic label for asset planning only (do not render): Barrel Calibrator.
```

### `ComboExtension` — Комбо-буфер

```text
Primary request: compact ship-mounted timing buffer module: a small squared memory unit with two large linked luminous pulse loops in its front display and a chunky side connector, suggesting stored combo time. No infinity symbol alone, no chain links, no text or numbers.
Semantic label for asset planning only (do not render): Combo Buffer.
```

### `ScoreMultiplier` — Тактический вычислитель

```text
Primary request: compact spacecraft targeting/computation module: angular armored sensor box with one large optical lens and a bold inset aiming reticle etched on the lens glass, two broad data indicator bars. No star, no coins, no digits, no floating HUD panel.
Semantic label for asset planning only (do not render): Tactical Scoring Computer.
```

### `MissileJammer` — Помехогенератор

```text
Primary request: compact ship-mounted electronic-warfare antenna module with a short pair of broad antenna fins and three visible curved interference waves radiating from its center. The hardware itself is prominent; no prohibition sign, no missile, no floating background effect.
Semantic label for asset planning only (do not render): Missile ECM.
```

### `Piercing` — Бронебойный сердечник

```text
Primary request: single heavy armor-piercing spacecraft projectile nose/core as an isolated piece of ammunition: elongated faceted silver body with an oversized hardened needle-point penetrator tip and one broad reinforced band. No target, no arrows, no second projectile.
Semantic label for asset planning only (do not render): Penetrator Core.
```
