# VepMod

A new enemy that makes you hallucinate your teammates.

## The Whispral

When it catches you, your teammates vanish. Instead, you see strange figures that look just like them - same colors,
same names.
They wander around. Sometimes they stare at you. And they speak with your friends' actual voices.

## The Photo Cameras

The manor's old camera and the small arctic one now take photos. Hold one, aim its lens and press the Interact key
(E by default): the Photo shows at the bottom right of your screen and is saved in the `REPO` folder of your Windows
pictures. Turn the lens towards yourself for a selfie. The manor's camera gives yellowed black and white Photos, the
arctic one gives colour Photos. Only you get the Photo. Each Photo Camera takes 3 Photos, at least 3 seconds apart, and
is never refilled: once it is empty, the key only clicks. The mod never deletes a Photo: they stay on your disk until
you delete them yourself.

A shock that damages a Photo Camera takes a Photo too, for whoever held it last: throw it, and you get the picture.

## Features

- Hallucinations mimic your teammates
- Uses real voice recordings from your lobby
- They stalk and watch you
- Full multiplayer support
- The game's two cameras take real photos, alone or with friends

## Requirements

- [REPOLib](https://thunderstore.io/c/repo/p/Zehs/REPOLib/)

## Developer Documentation

- [Architecture](docs/architecture/README.md) — the mod's parts and main flows, as C4 diagrams
- [VAD Integration](docs/vad-integration.md) — voice activity detection: benchmark methodology and results, fail-open, packaging