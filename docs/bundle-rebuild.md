# Rebuilding `vepmod_prefabs`

The bundle is built in Unity 6000.3.17f1 from `../Repo0.5.0`, then `build-dev.ps1` embeds `Ressources/vepmod_prefabs`
in the DLL. An agent builds it itself, with the editor open, through the `unity` CLI (package `com.unity.pipeline`,
installed in that project):

```
unity command script eval "UnityEditor.AssetDatabase.Refresh(); return 0;" --project-path ../Repo0.5.0 --timeout 600
unity command script run --file ../RepoVepMod/tooling/unity/VepModBundle.cs --entry VepModBundle.Check --project-path ../Repo0.5.0
unity command script run --file ../RepoVepMod/tooling/unity/VepModBundle.cs --entry VepModBundle.Build --args '["<repo>/Ressources/vepmod_prefabs"]' --project-path ../Repo0.5.0 --timeout 900
```

`Check` lists, for each asset of the bundle, its missing scripts and its references to nothing; `Build` builds that
bundle alone, as the AssetBundle Browser's Build tab does with `vepmod_prefabs` selected and `Ressources/` as the
output path. A modal dialog of the editor (low disk space…) blocks every command until it is closed in the editor.

- Keep that project on the built-in render pipeline the game uses (Project Settings > Graphics, no render pipeline
  asset): the bundle's shaders are compiled and stripped for the project's pipeline, not the game's.
- Give the AssetBundle to each asset in its `.meta` (`assetBundleName: vepmod_prefabs`), never to its folder: a
  one-bundle build reads the bundle's name on its first asset (`AssetBundleBuildTab.cs:404` in the package cache), and
  an asset that belongs only through its folder carries none, so the build fails with "No AssetBundle has been set for
  this build".
- After the rebuild, `python tooling/bundle-dump.py --bundle Ressources/vepmod_prefabs` lists the new assets.
- A build that wrote nothing logs its error in the editor's log, `%LOCALAPPDATA%/Unity/Editor/Editor.log`.
