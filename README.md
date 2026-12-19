![SMILE: R.E.P.O.'s cameras now take real photos](thunderstore/Patchnote/banner.jpg)

# VepMod

A multiplayer mod for R.E.P.O. A new monster makes you hallucinate your teammates, and the game's cameras take real
photos.

Players: install it from Thunderstore with your mod manager. Everyone in the lobby needs the same version, host included.
It depends on [REPOLib](https://thunderstore.io/c/repo/p/Zehs/REPOLib/).

## The Whispral

The Whispral is an invisible enemy. When it catches you, your teammates vanish. Instead, you see strange figures that
look just like them: same colours, same names. They wander around. Sometimes they stare at you. And they speak with your
friends' actual voices.

Look at them when they stare: one you never notice can kill you. The host can turn that off with the
`Lethal Hallucinations` option.

## The Photo Cameras

The manor's old camera and the small arctic one now take photos. Hold one, aim its lens and press the Interact key
(E by default): the Photo shows at the bottom right of your screen and is saved in the `REPO` folder of your Windows
pictures. Turn the lens towards yourself for a selfie.

- The manor's camera gives yellowed black and white Photos, the arctic one gives colour Photos.
- Each Photo Camera takes 3 Photos, at least 3 seconds apart, and is never refilled. Once it is empty, the key only
  clicks.
- A shock that damages a Photo Camera takes a Photo too, for whoever held it last: throw it, and you get the picture.
- Only you get your Photos. The mod never deletes them.

## Voice recordings

To make the Hallucinations speak, the mod records short clips of the players' voices from the game's voice chat, shares
them with the other players in the lobby and keeps the latest ones on each player's PC, in the game's
`REPO_Data/AudioFiles` folder. Deleting that folder is safe.

## Documentation

- [Wiki](WIKI.md): the rules and options in detail, spoilers included
- [Changelog](CHANGELOG.md): the technical one; players read [the Thunderstore one](thunderstore/CHANGELOG.md)
- [Architecture](docs/architecture/README.md): the mod's parts and main flows, as C4 diagrams
- [VAD integration](docs/vad-integration.md): voice activity detection, benchmark methodology and results, packaging

## Development

```powershell
npm install                         # installs the git hooks
./build-dev.ps1 -DeployTo <profile> # debug build, copied into a Thunderstore profile
npm run check                       # what the hooks and the CI run
```

[AGENTS.md](AGENTS.md) describes the in-game tests, the git workflow and how to publish a version.
[CODING_STANDARDS.md](CODING_STANDARDS.md) holds the code rules.
