# Card preview animation on hover and drag (2026-12-01)

When you hover a card in your hand (or a finger holds it on a phone), or drag it, that card's effect animation now
plays on your Apostle in its **preview** form: shorter (0.34 s), smaller (80%) and see-through (72%), from
`FrameFx.PlayArcana(..., preview: true)`. It plays at once when a new card is picked up, then repeats every 1.1 s
while the card stays held.

- **Which animation:** the same mapping the real effect uses (`MatchController.EffectOf`). Heal cards show Heal,
  Fool and Strength show Purify, curses show Debuff, attack cards (including The World) show Slash, the rest show Buff.
- **Decision:** this replaces the earlier "only an aura while dragging, no animation" rule, at the user's request.
  The coloured aura over the play queue stays.
- **Skipped while a Strike plays** (`StrikeDisplay.Active`), so a preview never mixes with real hits.
- Works with **Show me on cards** ([show-me-on-cards.md](show-me-on-cards.md)), which keeps your Apostle in view
  while you look.

Files: `TableHandsView.TickCardPreview` (timing), `MatchController.PlayCardPreviewOnAvatar` (plays it).
Tuning: `PreviewRepeat` in `TableHandsView`, and the preview size, length and alpha in `FrameFx.PlayArcana`.
