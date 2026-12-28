# Trophies

The trophies of the game work, and they stay on your PC. Nothing connects to PlayStation Network and no account is needed.

In the launcher, **Game > Trophies** shows the ones you have, the ones left and how far along the ones with a counter are. A hidden trophy
stays hidden until you earn it. **Tell me when I earn one** shows a card over the game, with the place, size, time and chime you choose;
**See one now** shows how it looks without unlocking anything.

## Where they are

- **The list, the texts and the pictures** come from your copy of the game (`sce_sys/trophy2/trophy00.ucp`), also when it is a `.zar`.
- **Your progress** is in `Build/RunHybrid/_trophy`: one line for each trophy, with its date. AnyPS5 writes it; the launcher only reads it.
  Updating, repairing and starting from scratch never touch that folder.

## How they are earned

The game reports what happens through its own statistics service. AnyPS5 answers it, keeps the trophy and tells the renderer to show the
card. The card never decides whether a trophy is kept.

- 54 of the 62 trophies that are not the Platinum are unlocked directly by the game.
- 8 depend on a counter, the number of bots rescued.
- The Platinum comes with the last of the base game. The 19 of the expansions are not needed for it.

AnyPS5 keeps only two kinds of statistics (`latest` and `max`), which are the ones these trophies use. The log mentions the others as not
supported: that is expected and costs you nothing.

## For developers

| Variable | Values | Default |
|---|---|---|
| `ASTROHYBRID_TROPHY_NOTIFICATIONS` | 1, 0 | 1 |
| `ASTROHYBRID_TROPHY_POSITION` | `top_right`, `top_left`, `top_center`, `bottom_right`, `bottom_left`, `bottom_center` | `top_right` |
| `ASTROHYBRID_TROPHY_DURATION` | 3 to 10 seconds | 5 |
| `ASTROHYBRID_TROPHY_SIZE` | 75, 100, 125, 150 | 100 |
| `ASTROHYBRID_TROPHY_SOUND` | 1, 0 | 1 |
| `ASTROHYBRID_TROPHY_VOLUME` | 0 to 100 | 70 |

The card and its chime are adapted from Dragon's Crown Pro PC (GPL-2.0). Tests: `Tests/test_trophies.ps1`.
