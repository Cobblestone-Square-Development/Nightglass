# Character turnarounds

A front, a side and a back picture of each character, the inputs for generating each role's 3D figure:
`<character>-front.png`, `<character>-side.png` and `<character>-back.png`, each on a white 1024 px square with the
figure 900 px tall at its tallest view and its feet on the same line in all three. The side view gives the 3D
generator the depth of the face and body, which the front and back alone leave it to guess. They are cut by
`art/make_turnarounds.py` from the three-view sheets `sheets/views-1.png` to `views-5.png` (3 December 2026), which
hold the characters in the same order as `cast-1` to `cast-5`. Some side views face left and some right; that's fine
for the generator.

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
