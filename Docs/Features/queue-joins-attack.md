# Queued cards join the attack (rule change)

## What changed

Cards waiting in the play queue now **join an attack** when you start one. Their ATK counts, and everything
resolves together on Strike.

**Before:** starting an attack (playing an ATK card on a target, which happens automatically when only one
enemy is in reach) first resolved every waiting card as a plain play, so their ATK was lost and the attack began
with only the new card. The user hit this in testing as "even though I have played queue it plays just that one
card". It was deliberate and tested, but players read the queue as one stack, so it felt like a bug.

## How

- `Match.QueueAttackCard` (Core) no longer calls `ResolveQueue` when engaging. The attack preview
  (`UpdateAttackPreview`) already counted every queued card, so it needed no change.
- To use a card for DEF only before attacking, resolve the queue first (Play / `PlayQueued`).

## Tests

- `CardPlayTests.Engaging_ResolvesWaitingCardsFirst_TheirAtkIsLost` became
  `Engaging_WaitingCardsJoinTheAttack`.
- `CardEffectTests.Magician_WithoutAnAttack_GivesNoBonusLater` and `Death_PlayedWithoutAnAttack_ArmsNothing` now
  call `PlayQueued()` before attacking, which keeps their point (a card resolved outside an attack gives no attack
  bonus later).
- All 554 EditMode tests pass, run outside Unity with `dotnet test` (Core + Tests compiled as a .NET project).
- Balance simulation (1,500 SmartBot matches each at 2, 4 and 6 players): identical results, no stalls. The bots
  always resolve their queue before attacking, so the change only affects human play.

## Online

The host runs the rules, so no command or snapshot changed. Host and client should still be on the same build.
