## Architecture

`docs/architecture/vepmod.c4` (LikeC4) maps the mod: its modules, the classes of each component, the client each one
runs on, its RPCs and main flows. Read it to find where a behaviour lives; change it in the commit that adds, removes or
moves a class, an RPC or a tooling script. `docs/architecture/README.md` shows its views.

## Game reference

REPO game source, v0.5.0 (decompiled, read-only): `../Repo0.5.0/Assets/REPO/Game/Scripts/Assembly-CSharp/`, with Photon's beside it in `PhotonUnityNetworking/` and `PhotonRealtime/`. Read it before using, patching or imitating a game or Photon class (`PlayerAvatar`, `SemiFunc`, `EnemyParent`, a PUN callback…), and before stating how the game behaves in a question, ticket, spec or comment. The mod compiles against the `R.E.P.O.GameLibs.Steam` NuGet package, publicized: a private game member reads and calls directly. That package stops at 0.4.4: a game method whose signature changed in 0.5.0, even by an optional parameter, compiles to its 0.4.4 signature and throws `MissingMethodException` in game, so check a call's signature against this copy.

Game behaviours already traced, with their lines: `docs/game/` (an enemy's spawn and despawn timers, a `Sound` and who owns its volume, a player's death and revive). Read the note on the class you touch before its source.

Asset bundle sources (prefabs, animator controllers, readable YAML): `../Repo0.5.0/Assets/VepMod/`. Read them before deciding whether a bundle references a class, field or clip. A script or clip GUID resolves through the `.meta` files under `../Repo0.5.0/Assets/`. The bundles that ship, built from older sources, sit in `Ressources/`: `VepMod.repobundle` (REPOLib) holds the Whispral, `vepmod_prefabs` (embedded in the DLL) the Hallucination. Read them before stating a serialized value (a duration, a range) or what the game plays today: `python tooling/bundle-dump.py [--bundle <file>]` lists a bundle's assets, `--script <Script>` prints that script's fields on every object holding it, references by name (setup: `pip install -r tooling/requirements.txt`).

Adding an asset to `vepmod_prefabs` (a sound, a prefab), or rendering an Altered look on the Hallucination without the
game: `docs/bundle-rebuild.md`.

Game prefabs (readable YAML): `../Repo0.5.0/Assets/REPO/Game/Resources/` (`PlayerAvatar.prefab`, `Player Death Head.prefab`…). Read them before deciding where a game object's renderers, lights, audio sources or `Sound` sources live. `node tooling/prefab-tree.mjs <file.prefab>` prints the hierarchy with each object's components; `--transforms` adds its scale and height above the root (an eye height, a scaled anchor); `--refs <Script>` names the object each of that script's fields points to (`PlayerEyes.targetIdle → Eye Target Idle`).

Unity's modules as the game ships them (`UnityEngine.*Module.dll`): `../Repo0.5.0/AssetRipperOutput/AuxiliaryFiles/GameAssemblies/`. Read them before relying on an attribute or a base class of a Unity type (`[RequireComponent]` on `AudioLowPassFilter`).

## In-game tests

The tester confirms what the game shows; only the BepInEx logs show the state behind it (a Hallucination on the floor
but off the NavMesh), and you read them after the test to confirm each acceptance criterion. So before asking for an
in-game test, map every acceptance criterion to the action that triggers it and the `Debug` line that proves it, with
the data behind it. An action the tester cannot trigger at will (a command the Master
sends, a state reached only by chance, a bound) gets a key on its domain's page in `src/Dev/` (`HallucinationDevPage`, `WhispralDevPage`…), which lists it in the
HUD (`WriteHud`); `DevTools` shows one page at a time, PageUp / PageDown or the left / right arrows
switching them.
A criterion that depends on a mod option: read its value in the profile's `BepInEx/config/com.vep.vepMod.cfg` (the
plugin's GUID; other VepMod `.cfg` files there are stale), and the plan names the value each test needs, which the
tester switches in game through REPOConfig. Then deploy the build
(`./build-dev.ps1 -DeployTo <profile>`) and name the commit that went, so the tester runs what you ask about. Before
handing it over, `./tooling/launch-game.ps1 -Profile <profile> [-Instances 2]` starts the game and checks each instance
reaches the main menu with VepMod loaded (non-zero exit otherwise), and `-Close` stops the instances it started. It runs
`REPO.exe` as a process: started from a Windows shortcut (`.lnk`), the game freezes at `Using Windows.Gaming.Input`,
unmodded too. Work with criteria seen in game is handed back with that deploy and the test plan, in the same reply.
After the test, `node tooling/test-log.mjs [--grep <regex>] [--exclude <regex>] [--feature <name>] [--all]` prints VepMod's lines and the game's errors from every
instance's log of that test, one section per level, with its local player and Master. It leaves out the Hallucination
body's pose line and the footstep line unless `--all` is given; `--feature photo|haunting|voice` keeps that feature's
lines (`--help` lists their sources). A Photo lands in
`%USERPROFILE%/Pictures/REPO/<date time>.png`, named by the `Photo saved` line: open it, cropped and enlarged if needed,
to see what the tester saw.

## Coding standards

Before writing, changing or reviewing code, or a ticket's desired behaviour, read `CODING_STANDARDS.md` (module shape,
lifecycle, network contract, comments).

Run `npm run check` before handing work back: it runs what the git hooks and CI run, and `npm run format` fixes the
formatting it reports. The hooks are installed by
`npm install`, so a fresh clone or worktree has none until then.

## Git workflow

Gitflow, with `develop` as the default branch:

- Work on `<type>/<slug>` branched from `develop`, where `<type>` is the Conventional Commits type of the work (`feat`,
  `fix`, `refactor`, `docs`, `chore`…), and open the PR against `develop` once `/mattpocock-skills:code-review develop`
  has reviewed the branch.
- `release/<version>` and `hotfix/<slug>` merge into `main`, then back into `develop`.

The Thunderstore page has its own files, in `thunderstore/`: `README.md`, `CHANGELOG.md` and the manifest's description
are written for players and promotional; that `README.md` tells them that their voices are recorded. The root `README.md`
and `CHANGELOG.md` are GitHub's. The Altered look is a secret: no page for players, `WIKI.md` included, states it, hints
at it or links to the root `CHANGELOG.md`, which may name it; "surprises" is the most they say.

To publish a version, first write its `## <version>` section in `thunderstore/CHANGELOG.md`, merged into `develop` or
committed on the hotfix branch (`release:start` refuses without it), and bring the "New in" section of
`thunderstore/README.md` up to date; `npm run preview:thunderstore` shows that page as Thunderstore renders it. Then run
`npm run release:start [version]` from an up-to-date `develop` (or a `hotfix/<slug>` cut from `main`): it commits the
version bump and the `CHANGELOG.md` on `release/<version>` and opens its PR against `main`. Merge that PR with a merge
commit, never a squash, then run `npm run release:finish` from an up-to-date `main`: it builds
`dist/VieuxPoulpe-VepMod-<version>.zip`, tags the version and merges `main` back into `develop`. Uploading the zip to
Thunderstore stays manual. Both take `--dry-run`.

## Agent skills

### Issue tracker

Issues are tracked in GitHub Issues (ahumadab/VepMod) via the `gh` CLI. Before starting or finishing a ticket, or running
`gh` on an issue, read `docs/agents/issue-tracker.md`: it moves the ticket across the project board.

### Triage labels

Default canonical labels: needs-triage, needs-info, ready-for-agent, ready-for-human, wontfix. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.
