# VepMod – Wiki (1.0.5)

> **WARNING – SPOILER CONTENT**  
> This page is intended for players who want to understand in detail how the mod works.  
> **Reading this wiki may spoil the discovery experience** of the Whispral and its effects.  
> If you prefer to discover the mod by yourself, close this page now.

---

## Table of Contents

1. [Overview](#overview)
2. [The Whispral](#the-whispral)
3. [Hallucinations](#hallucinations)
4. [Photo Cameras](#photo-cameras)
5. [Audio System](#audio-system)
6. [Configuration Settings](#configuration-settings)
7. [Effects on the Player](#effects-on-the-player)
8. [FAQ](#faq)
9. [Troubleshooting](#troubleshooting)

---
## Overview

VepMod adds a new enemy called **Whispral** to the game REPO.  
This unique enemy causes hallucinations in the player it attacks, making them see fake copies of their teammates.

The mod records players’ voices during the game and uses them to make hallucinations more convincing.

---

## The Whispral

### Description

The Whispral is an invisible creature that moves through the level searching for players.  
When it detects a player, it approaches and attaches itself to them for a set duration.

### Behavior

1. **Spawn**: The Whispral appears in the level and starts hunting at once, without the quiet start other enemies keep
2. **Idle / Roam**: It prowls around the team, roaming to points 18 to 35 m from the nearest player
3. **Investigate**: It investigates sounds it hears
4. **Notice Player**: It spots and locks onto a player
5. **Go To Player**: It moves toward the detected player
6. **Attached**: It attaches to the player for 240 seconds
7. **Detach**: It detaches and moves away
8. **Leave**: It flees blind for a few seconds, away from the players, then hunts again

The Whispral never leaves the level on its own: it stays however long it goes without meeting anyone. Killed, it comes
back 2 to 3 minutes later. Once every extraction point is done, it joins the chase back to the truck like every enemy.

### Interactions

- The Whispral can be **stunned** by throwing objects at it
- When stunned, it releases the player and all effects end
- If the player is stunned, the Whispral automatically detaches

---

## Hallucinations

### Description

When a Whispral is attached to a player, they see **Hallucinations** — fake copies of their teammates. These Hallucinations:

- Have the same **color** as the player they imitate
- Display the same **name** (nameplate)
- Reproduce realistic **footstep sounds**
- Can **speak** using the imitated player’s voice

### Hallucination States

| State | Description |
|------|-------------|
| **Idle** | Stays still, waiting |
| **Wander** | Walks randomly (chances to switch to Sprint) |
| **Sprint** | Runs randomly (chances to switch to Wander) |
| **CheckMap** | Map-checking animation  |
| **StalkApproach** | Approaches the player (10% chance if distance > 15m) |
| **StalkStare** | Stares at the player for 2 seconds |
| **StalkFlee** | Flees if the player stares too long |

### “Angry Eyes” System

Hallucinations have an animated eyelid system:

- When the player **doesn't look at** a Hallucination, its eyes become “angry”
- If the player looks at the Hallucination, it stops being angry
- When Stalk States are active, the Hallucination keeps the angry emote for 2 seconds before running away once the player sees it.

### Gaze Detection

- The mod detects whether the player is looking at a Hallucination using the **camera dot product**
- Detection threshold: viewing angle < 30 degrees
- Limited detection distance (30 units)

---

## Photo Cameras

Two of the game's valuables are cameras: the manor's old one and the small arctic one. With the mod, both take photos.

### Taking a Photo

1. Grab the Photo Camera and turn its lens towards what you want on the Photo: the Photo shows what the lens faces, not
   what you are looking at
2. Press the **Interact** key (E by default)

Turn the lens towards yourself for a selfie: your own body is on the Photo, cosmetics included. The manor's Photo Camera
gives yellowed black and white Photos, the arctic one gives colour Photos.

The Photo is lit from the lens, so it shows something even in a dark room. Neither the HUD nor the names of the players
are on it. The host needs the mod; without it, the Photo Cameras stay ordinary valuables.

Everyone around sees and hears the flash. The flash of a Photo you ask for is harmless: it knocks nobody down and stuns
no enemy. With the game's photosensitivity setting on, it fades in softly and throws no sparks. The flash of a Photo
Camera damaged by a shock stays the game's own, which knocks down and stuns.

While a Whispral is attached to you, your Photos show what you see: your Hallucinations are on them, the teammates they
hide are not. Take a good look at them.

### Throwing it

A shock that damages the Photo Camera takes a Photo as well, from where it hit. Drop it down the stairs or throw it
across the room: the Photo goes to the last player who held it, up to 3 seconds after they let go. The shock that
destroys the Photo Camera takes a last one.

- It uses the Film and the 3 seconds between two Photos like any other: a Photo Camera that bounces takes a single Photo
- If nobody has held the Photo Camera for 3 seconds, or the Film is empty, it flashes without taking a Photo
- Mind that flash: it is the game's own, which knocks down and stuns everyone close by

### The Film

- A Photo Camera takes 3 Photos and is never refilled; the Photos left show on each Photo (`2/3`)
- 3 seconds must pass between two Photos
- The Film belongs to the Photo Camera, not to you: whoever takes it over gets what is left
- Once it is empty, the Interact key gives a click that only you hear, and no Photo

### Keeping the Photos

- The Photo shows for 4 seconds at the bottom right of your screen; a newer one replaces it
- It is saved as a PNG in the `REPO` folder of your Windows pictures, named after the date and time
- Only the player who pressed the key, or who last held a Photo Camera damaged by a shock, gets it: nobody else sees it
  or receives it
- The mod never deletes a Photo: they stay on your disk, even without the mod, until you delete them yourself

---

## Audio System

### Voice Recording

The mod automatically records player voices during the game:

- Audio files are stored locally in WAV format
- Each player can have up to **20 samples** stored (configurable)
- Samples are shared between clients at regular intervals

### Voice Quality Filter

Before a recording is stored, the mod automatically checks that it contains actual speech.
Recordings that are too short or consist only of background noise are silently discarded.

This filter runs locally on each player's machine and requires no internet connection.
It has no effect on gameplay — it only determines whether a given recording is worth keeping.

If your voice is not being picked up (see [Troubleshooting](#troubleshooting)), the filter
can be disabled in the config.

### Audio Sharing Loop

| Parameter | Min | Max | Default |
|---------|-----|-----|---------|
| Share Min Delay | 10s | 60s | 10s |
| Share Max Delay | 10s | 120s | 30s |
| Samples Per Player | 5 | 20 | 20 |

### Voice Playback

While the Whispral is attached, Hallucinations play voices at regular intervals:

| Parameter | Min | Max | Default |
|---------|-----|-----|---------|
| Voice Min Delay | 6s | 30s | 8s |
| Voice Max Delay | 6s | 30s | 15s |

---

## Configuration Settings

All settings can be modified via the BepInEx configuration file.

### General

| Parameter | Default | Description |
|---------|---------|-------------|
| Volume | 100% | Volume of hallucination voices |

### Audio Sharing

| Parameter | Default | Description |
|---------|---------|-------------|
| Share Min Delay | 10s | Minimum delay between audio sharing |
| Share Max Delay | 30s | Maximum delay between audio sharing |
| Samples Per Player | 20 | Maximum number of samples per player |

### Voice Playback

| Parameter | Default | Description |
|---------|---------|-------------|
| Voice Min Delay | 8s | Minimum delay between voice playback |
| Voice Max Delay | 15s | Maximum delay between voice playback |
| Voice Filter Enabled | false | Enables audio filters on voices |

### Audio Quality

| Parameter | Default | Description |
|---------|---------|-------------|
| Min Duration | 0.3s | Minimum recording duration. Shorter clips are discarded |
| VAD Enabled | true | Enables automatic speech detection to filter out noise recordings. Disable if your voice is not being captured |

---

## Effects on the Player

### Affected Player (Local)

When a Whispral attaches to you:

1. **Teammate Invisibility**: Real players become invisible
    - Their body mesh disappears
    - Their nameplate disappears
    - Their flashlight becomes invisible
    - Their voice chat is muted
    - Their map tool animation becomes invisible

2. **Hallucinations Appearance**: Hallucinations appear instead
    - One Hallucination per invisible player
    - Spawned 5–15m from the affected player
    - Precomputed positions to avoid freezes

3. **Whispers**: Whispering voices close to your head
    - The first one starts as soon as the Whispral attaches, each next one after 8 to 15 s of silence
    - Each comes from another side of your head than the last (left, right, behind, near an ear) and follows your head
    - Only you hear them, one at a time however many Whisprals hold you
    - They fade out within a second once the last Whispral lets go

### Other Players (Unaffected)

Players who are not affected see:
- The **dilated pupils** of the affected player

---
## FAQ

### Q: Do other players see my hallucinations?

No. Hallucinations only exist for the affected player.

### Q: How can I tell if a teammate is a hallucination?

Some clues:
- Strange behavior (stalking, sudden fleeing)
- No response to voice chat

### Q: Does the mod work in solo?

The Photo Cameras do. The Whispral requires multiplayer, as hallucinations copy other players.

### Q: Are the voices really my teammates’ voices?

Yes. The mod records voices during the session and replays them through Hallucinations.

### Q: How do I get rid of the Whispral?

- Throw objects at it to stun it
- Wait for the attachment duration to end (240 s)
- Kill it: it comes back 2 to 3 minutes later
- Stun yourself (pressing Q works)

### Q: Is audio data saved?

Yes. Audio samples are stored locally as WAV files in the game folder and kept between sessions, so hallucinations can speak right away in your next game. Only the most recent samples per player are kept (see Samples Per Player).

---

## Troubleshooting

### My voice is not being recorded by the mod

The mod filters recordings to keep only those containing actual speech. If your microphone
is very quiet, heavily compressed, or you are in a noisy environment, clips may be rejected.

Things to try:

1. **Check your microphone level** — make sure the game can hear you (the in-game voice
   indicator should react when you speak)
2. **Disable VAD Enabled** in `BepInEx/config/com.vep.vepMod.cfg` — this turns off the
   speech filter entirely; all recordings will be kept regardless of content
3. **Lower Min Duration** — if you tend to speak in short bursts, set this to `0.1`

### Hallucinations are not speaking

This is expected if no voice samples have been collected yet. Voices are recorded and shared
progressively during the session. Give it a few minutes of gameplay.

If voices never appear after a long session, check that **VAD Enabled** is not blocking all
your recordings (see above).

---

## Credits

- **Developer**: VieuxPoulpe
- **Dependency**: [REPOLib](https://thunderstore.io/c/repo/p/Zehs/REPOLib/)
- **LostDroid Prefab**: Based on WesleysEnemies