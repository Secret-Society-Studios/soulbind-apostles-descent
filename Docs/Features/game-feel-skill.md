# The game-feel skill (installed in the project)

## What

A third-party Claude Code skill: **game-feel**, from
[awesome-gamedev-agent-skills](https://github.com/gamedev-skills/awesome-gamedev-agent-skills) by Abhishek Barali
(Apache-2.0). It's a "juice" playbook: trauma-based camera shake, hit-stop, eased tweens, squash and stretch,
feedback tiers (small / medium / large) and accessibility rules. It's engine-neutral, with Unity 6 code.

Installed at `.claude/skills/game-feel/`:
- `SKILL.md`
- `references/feedback-recipes.md`
- `LICENSE` and `NOTICE`, kept for the Apache-2.0 attribution.

## Decisions

- **Only this skill was installed, not the whole collection.** The repo's suggested command installs all 79
  skills. Only game-feel added something the game needed: impact weight on strikes. The other Unity and design
  ground is already covered by the installed `unity:craft-game-floors` skill.
- **The files were reviewed before installing** (2026-11-28). It contains only instructions and recipes: no
  scripts, downloads, network calls, settings changes, hidden characters or embedded instructions. The two files
  were downloaded from the repo's `main` branch (`skills/disciplines/game-feel/`). A copy on the third-party
  listing site was an older version and wasn't used.
- **Why it's useful here:** the game already had card-by-card strike playback and effects, but every hit
  shook the same way. The skill's tiers, hit-stop and trauma shake give big hits more weight than small ones.
  First use: the strike impact pass (see [strike-impact.md](strike-impact.md)).

## Updating

To update, re-download the two files from the repo and review them again. A skill is instructions the agent
follows, so read every update before replacing these files.
