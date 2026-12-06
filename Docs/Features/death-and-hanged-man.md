# Death execute and The Hanged Man's immediate bonus (2026-12-01)

## Death: execute after the hit

**Asked:** "make the death execute the enemy when the card damage puts the enemy HP below 10, kinda like Elder Dragon in LoL."

**Before:** the target had to be under 10 Vessel *before* the hit, so the hit itself could never bring it into range.

**Now:** in a Strike with Death, each target hit is executed if the hit breaks DEF and leaves it with less than
10 Vessel (`Match.Strike`, `DeathEffect.ExecuteBelowVessel`). Example: 15 Vessel, no DEF, Death hits for 7: 8 is left,
so the target is executed.

- DEF still has to break. A hit fully absorbed by DEF executes nobody.
- Exactly 10 left is not "below 10", so that target lives.
- Each target of a multi-target Strike is checked on its own.
- Card text is now "Execute an opponent your attack leaves below 10 Vessel." The printed card art still says
  the old line, so it needs an art update.
- Tests: `Death_HitLeavesTenVessel_IsNotExecuted`, `Death_HitLeavesNineVessel_IsExecuted`,
  `Death_HitThatBringsTargetUnderTen_Executes` (they replace the two "before the hit" tests).
- No protocol change: the snapshot field and commands are the same, only the rule's check moved.

## The Hanged Man: +5 in this attack

**Asked:** "the Hanged Man bonus attack should immediately be added on the attack, not next round."

**Found:** the rules already added the +5 to the attack when the queue resolved on Strike. But the queue's
ATK total before Strike left it out, so the attack looked like it lacked the bonus, and the +5 then showed up as
a buff on the next turn.

**Now:** `CardEffect` has a second `GetAttackPreview(CardPlayContext, sameBefore)` for previews that depend on
the match. The Hanged Man returns +5 when the player has the lowest Vessel (ties count), so the queue's ATK
includes it as soon as the card joins the attack. The "2 rounds" part is unchanged: the +5 also stays for the
player's next turn.

- The Strike's per-card split still gives The Hanged Man (0 printed ATK) no swing of its own. Its +5 is spread
  over the other cards' hits, and the total damage is right.
- Test: `HangedMan_InAnAttack_BonusShowsBeforeStrike`.

Not compiled or run yet: run the EditMode tests in the Test Runner.
