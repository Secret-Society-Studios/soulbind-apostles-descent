# Your HUD panel no longer blocks board taps

## Problem

Your own Apostle panel (top left, `ApostlePanelView` in its readable layout) is 420 x 207, but its HUD art
only fills the top of it. Its background was invisible but still caught clicks (`raycastTarget = true`).
So the empty area under your portrait swallowed taps on the board underneath it. It shows in the Scene view
as an empty white rectangle under the HUD art.

## Fix

`Assets/Scripts/UI/ApostlePanelView.cs`, `UseReadableLayout`: your own panel's background no longer catches
clicks.

## Why that's safe

A portrait click is only used to pick a combo target (`MatchHud.OnPortraitClicked`), and you can never
pick yourself. Opponent panels and name plates are unchanged and still catch clicks for targeting.
