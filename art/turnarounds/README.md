# Character turnarounds

A front and a back picture of each character, the inputs for generating each role's 3D figure:
`<character>-front.png` and `<character>-back.png`, each on a white 1024 px square with the figure 900 px tall and
its feet on the same line in both views. They were cut from the five low-poly cast sheets in `sheets/` (3 December
2026) and enlarged from about 330–475 px to 900 px; the two pictures of a character share one scale.

| Character | Role |
| --- | --- |
| apprenticejester, gravedigger, henchman, hunter, jester, matchmaker, meddler, mimic, nightwatch, pickpocket, protector, seer, sibling, sleepwalker, spy, werewolf, wolfshaman | The role of the same name |
| villager, villager-2 | The Villager's two looks: the girl and the bearded man |
| witch | The old Seer witch, kept because `art/sources/witch.glb` (the Seer's current figure) was generated from her |

| Sheet | Characters, top to bottom |
| --- | --- |
| `sheets/cast-1.png` | villager, villager-2, seer, gravedigger |
| `sheets/cast-2.png` | nightwatch, pickpocket, meddler, sleepwalker |
| `sheets/cast-3.png` | mimic, hunter, protector, matchmaker |
| `sheets/cast-4.png` | sibling, spy, werewolf, wolfshaman |
| `sheets/cast-5.png` | henchman, jester, apprenticejester |

`sheets/clear-1.png` to `clear-5.png` are the same cast on a clear background, in the same order as `cast-1` to
`cast-5`. The cards in the app are cut from them (`art/make_cards.py`).
