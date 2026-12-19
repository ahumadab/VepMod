# Architecture

`vepmod.c4` models VepMod with [LikeC4](https://likec4.dev); the words follow `GLOSSARY.md`, and each component names
the classes it covers. Change the model with the code it describes: a commit that changes it renders the views below
again into `images/`.

- `npm run architecture` serves the views as an interactive page; the LikeC4 extension for VS Code previews them while
  the model is edited.
- The pre-commit hook renders them with a headless Chromium that each machine installs once:
  `npx playwright install --only-shell chromium`.

The colour of a component says where it runs: blue on every client, brown on the Master, green on one player's client
(the Victim's or the Photographer's). Grey is what VepMod relies on. Only the entry point's links to what it creates are
drawn: the other modules read the options, the Voice Banks and the recorder from it, and every module logs through
VepFramework's logger.

## VepMod in its landscape

![VepMod in its landscape](images/index.jpg)

## Containers

![VepMod: containers](images/containers.jpg)

## Plugin: modules

![Plugin: modules](images/modules.jpg)

### The Whispral and the Haunting

![The Whispral and the Haunting](images/whispralAndHaunting.jpg)

### Hallucination

![Hallucination: components](images/hallucination.jpg)

### Voice

![Voice: components](images/voice.jpg)

### Photography

![Photography: components](images/photography.jpg)

### VepFramework

![VepFramework: components](images/framework.jpg)

## What happens in game

### A Haunting, from the Attachment to its end

![A Haunting, from the Attachment to its end](images/hauntingFlow.jpg)

### Stalking, up to the Lunge and the Victim's death

![Stalking, up to the Lunge and the Victim's death](images/stalkingFlow.jpg)

### A Voice Sample, from the microphone to every client

![A Voice Sample, from the microphone to every client](images/voiceSampleFlow.jpg)

### A Mimic the Master asks for

![A Mimic the Master asks for](images/mimicFlow.jpg)

### A Photo, from the press or the Shock

![A Photo, from the press or the Shock](images/photoFlow.jpg)

## Toolchain

### Checks, in-game tests and releases

![Toolchain: checks, in-game tests and releases](images/toolchain.jpg)

### From the sources to Thunderstore

![Toolchain: from the sources to Thunderstore](images/packaging.jpg)

### A release

![A release](images/releaseFlow.jpg)
