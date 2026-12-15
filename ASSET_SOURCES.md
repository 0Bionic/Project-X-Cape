# Project X-Cape: Asset Sources

Add a row here whenever an asset from outside the team goes into the project, and add the same credit to the
Credits screen (`Assets/Prefabs/UI/CreditsPanel.prefab`, object `Credits Text`).

## Phase 1 (highway and bus stop)

| Asset | Author | Source | Licence | Where it is used |
|---|---|---|---|---|
| Pixel Vehicle Pack | Kenney (kenney.nl) | https://opengameart.org/content/pixel-vehicle-pack | CC0 | `Assets/Sprites/KenneyVehicles/`: the bus, taxi, green SUV, blue car, police car and bus stop sign, all unchanged |

### Phase 1 sounds

| Asset | Author | Source | Licence | Where it is used |
|---|---|---|---|---|
| 80 CC0 RPG SFX | rubberduck | https://opengameart.org/content/80-cc0-rpg-sfx | CC0 | `Assets/Audio/Phase1/`: `LedgeCrumble` (stones_03), `LedgeBreak` (stones_02), `SpikeFall` (item_stone_03) |

## Phase 3-1 (Space-Y security office)

### Downloaded

| Asset | Author | Source | Licence | Where it is used |
|---|---|---|---|---|
| Topdown Shooter pack | Kenney (kenney.nl) | https://opengameart.org/content/topdown-shooter | CC0 | `Assets/Sprites/Phase3-1/`: all `Furniture_*`, `Prop_Plant`, `Prop_Crate`, `Prop_CrateSmall`, `Prop_KitchenCounter`, `Floor_Checker`, `Floor_Concrete`, `Floor_Wood`, `SpaceY_Walls` (cropped and rearranged; tinted in Unity) |
| Office space tileset | no2games | https://opengameart.org/content/office-space-tileset | CC0 | `Assets/Sprites/Phase3-1/Elevator_Doors.png` (door frames cropped into one strip) |
| Cyberpunk Moonlight Sonata (v2) | Joth | https://opengameart.org/content/cyberpunk-moonlight-sonata | CC0 | `Assets/Audio/Music/Cyberpunk_Moonlight_Sonata.mp3` |

CC0 does not require credit, but it is good manners to give it.

### Made for this project

AI-generated to match the Kenney art, in `Assets/Sprites/Phase3-1/`:
`Prop_ServerRack`, `Prop_CCTVWall`, `Prop_GunLocker`, `Prop_VendingMachine`, `Prop_Monitor`,
`Prop_Keyboard`, `Prop_KeycardReader`, `Item_Keycard`, `Weapon_Pistol`, `Bullet_Guard`,
`Floor_HazardStripe`, `Floor_SpaceYSign` (lettering uses the Michroma font).

### Reused from elsewhere in the project

- `Guard_Shoot.png` and `Guard_Dead.png` are copies of `Shot_1.png` and `Dead.png` from `Assets/Sprites/Soldier_3`, sliced into even frames.
- Glorb, the guard's idle/walk/run animations, hearts, ammo and medkit icons, crosshair, hit effects, menu buttons, fonts and sound effects come from the other phases.

## Phase 2 audio

| File | Original | Author | Source | Licence |
|---|---|---|---|---|
| `Assets/Audio/Music/Espionage.ogg` | Espionage | brandon75689 (submitted by HaelDB) | https://opengameart.org/content/espionage | CC0 (also offered as OGA-BY 3.0) |
| `Assets/Audio/Phase2/Caught.wav` | sfx_sounds_negative2 | Juhani Junkala (SubspaceAudio) | https://opengameart.org/content/512-sound-effects-8-bit-style | CC0 |
| `Assets/Audio/Phase2/DwellerSpotted.wav` | sfx_sound_nagger2 | same pack | same | CC0 |
| `Assets/Audio/Phase2/Footstep.wav` | sfx_movement_footsteps1a | same pack | same | CC0 |
| `Assets/Audio/Phase2/Hit.wav` | sfx_damage_hit5 | same pack | same | CC0 |
| `Assets/Audio/Phase2/OfficerAlert.wav` | sfx_alarm_loop6 | same pack | same | CC0 |
| `Assets/Audio/Phase2/OfficerDown.wav` | sfx_deathscream_human8 | same pack | same | CC0 |

## Phase 2 billboards

### Downloaded

| Asset | Author | Source | Licence | Where it is used |
|---|---|---|---|---|
| Eagle icon vector | Rahadian indra Putra | https://www.vecteezy.com/vector-art/14243340 | Vecteezy Free License, **credit required** | The eagle on `Billboard_02`, `05`, `06`, `08`, `11`, `13`, `14` and `15` in `Assets/Sprites/Phase2Billboards/` (recoloured) |

- The credit ships with the game in `Assets/StreamingAssets/Phase2ArtCredits.txt`. Keep it there.
- **Do not add the original SVG, or the eagle as a separate image, to this repo.** The licence does not allow sharing it as a standalone file, and this repo is public.
- The Free License does not cover products for resale. Selling the game would need a Pro licence or a different eagle.

### Made for this project

In `Assets/Sprites/Phase2Billboards/`, AI-generated:

- The layout and lettering of all 16 `Billboard_*` posters.
- Elong's face on the posters is the project's own `Assets/Sprites/Phase3/Ending/Elon_Face_Detached.png`, unaltered. Its original source still needs recording (see below).
- The details added to `Phase2-roads` and `Phase2-Buildings` in `Assets/Maps/`: road markings, window reflections, brick marks and roof fittings.
- The lettering uses the Impact font that comes with Windows. Only the finished images are in the project, not the font file.

## Badges

The N, I, C and E badges in `Assets/Sprites/Inventory/` are AI-generated for this project. The letters use the Chakra Petch font.

## Rest of the project

### Recorded

| Asset | Author | Source | Licence |
|---|---|---|---|
| Parallax backgrounds: plains, snowy mountains, caves | Admurin | See `Assets/Backgrounds/Phase1/CREDITS.txt` | Creator's own terms: free to use in games, no standalone redistribution, no AI training |
| Parallax cave background | SlashDashGamesStudio / Seetyaji | See `Assets/Backgrounds/Phase1/CREDITS.txt` | CC BY 4.0, **credit required** |
| Free Rat Pack | Phewcumber | https://phewcumber.itch.io/rat-pack | Creator's own terms: free to use in games, no standalone redistribution, no AI training |
| LPC bears, deer, lions and more | tapatilorenzo | https://opengameart.org/content/lpc-bears-deer-lions-and-more | CC BY 4.0, **credit required** |
| Campfire (pixel art, animated) | ArlanTR | https://opengameart.org/content/campfire-pixel-art-animated | CC0 |
| SpritePilot Environment Pack (`CrumblingBlock.png`) | SpritePilot | See `Assets/Sprites/CrumblingBlock.LICENSE.txt` | CC0 |
| Tiny Hero Sprites Pixel Art (Glorb, `Assets/Sprites/3 Dude_Monster`) | CraftPix.net | https://opengameart.org/content/tiny-hero-sprites-pixel-art | OGA-BY 3.0, **credit required** |
| 2D Pixel Art Platformer, Biome - American Forest | Superposition Principle | https://assetstore.unity.com/packages/package/255694 | Unity Asset Store licence |
| Upbeat Chiptune Theme (`Assets/Audio/Music/fasttheme.ogg`) | nihilocrat | https://opengameart.org/content/upbeat-chiptune-theme | CC0 |
| Boss Fight Bounce (`Assets/Audio/Music/Boss_Fight_Bounce.mp3`) | Locomule | https://opengameart.org/content/boss-fight-bounce | CC0 (also offered as GPL 3.0) |
| 512 Sound Effects, 8-bit style (`Assets/Audio/SFX`: alarm_warning, car_brake, dryfire, explosion, hit_metal, hit_organic, melee_slash, missile_launch, pickup_loot, pogo_clang, reload, shoot_laser, shoot_plasma) | Juhani Junkala (SubspaceAudio) | https://opengameart.org/content/512-sound-effects-8-bit-style | CC0 |
| 8-bit Platformer SFX (`Assets/Audio/SFX`: dash_whoosh, jump, player_hurt, rock_throw) | MoxieCat | https://opengameart.org/content/8-bit-platformer-sfx-0 | CC0 |
| Interface Sounds (`Assets/Audio/UI`, and `Assets/Audio/Phase1/CampfireLit` from confirmation_003) | Kenney (kenney.nl) | https://opengameart.org/content/interface-sounds | CC0 |
| Chakra Petch font | The Chakra Petch Project Authors | https://github.com/m4rc1e/Chakra-Petch | SIL Open Font License 1.1 |
| Michroma font | The Michroma Project Authors | https://github.com/googlefonts/Michroma-font | SIL Open Font License 1.1 |

### Probable source, please confirm

Matched by file name and contents description only. Whoever downloaded them should check the link.

| Asset | Probable source | Licence |
|---|---|---|
| `Assets/Sprites/Soldier_3` (officers and guards) | CraftPix.net, https://craftpix.net/freebies/free-soldier-sprite-sheets-pixel-art/ | CraftPix free licence, https://craftpix.net/file-licenses/ |
| `Assets/Sprites/City_men_2`, `City_men_3` | CraftPix.net, https://craftpix.net/freebies/city-man-pixel-art-character-sprite-sheets/ | CraftPix free licence |
| `Assets/yo-tu-hills-looping-tune-234072.mp3` | Pixabay, track 234072 | Pixabay Content License |
| `Assets/driken5482-retro-hurt-2-236675.mp3` | driken5482 on Pixabay, sound 236675 | Pixabay Content License |

### Source not recorded yet

No source or licence was found in the project for these. Whoever added them should fill in the details before submission.

- `Assets/Sprites/Phase1/CrashedUFO`
- `Assets/Maps` and `Assets/Sprites/Buildings.png`
- `Assets/Sprites/Elon_Musk_Car`, `ElonMinion.png`, `Elon_Rocket.png`
- Everything in `Assets/Sprites/Phase3` and `Assets/Sprites/UI`
