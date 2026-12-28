# Contributing

Thank you for wanting to help. Reports, fixes, translations and measurements on other PCs are all useful, above all with AMD and Intel cards,
cards with 6 to 8 GB, and Linux: none of those could be tested here.

## Reporting a problem

Use the form in [Issues](https://github.com/mauroalvare/astroport-deluxe/issues/new/choose). In the launcher, **Installation > Save a report**
gathers the logs, the settings and what your PC has, without your name or your folders.

Never attach files of the game, and do not ask where to get it.

## Changing something

1. Fork, and make a branch from `main`.
2. Read [Docs/BUILDING.md](Docs/BUILDING.md). For the launcher alone the .NET 8 SDK is enough.
3. Keep each change about one thing, with a test when there is something to test.
4. Everything in the repository is in English: code, comments, commits and guides.
5. Open a pull request that says what changes for the player and how you checked it. If it touches the picture or the speed, say on which PC.

```powershell
dotnet test Tests\AstroHybrid.App.Tests -c Release
dotnet test Tests\AstroHybrid.Linux.Tests -c Release
python Tools\launcher\texts.py
```

### The renderer and the system modules

They are KytyPS5 and AnyPS5 at a fixed commit plus the patches in `Source/kyty-hybrid` and `Source/anyps5`. Work in the clones that
`Tools\windows\build.ps1 -Step sources` leaves, commit there, and export the new commit with `git format-patch` as the next number of the series.
[Source/README.md](Source/README.md) explains it, along with the check that refuses a build from other sources.

### Texts and languages

The code has the English text, and `Launcher/Text/Languages/<code>.json` the other nine. `texts.py` says what is missing or left over. If you speak
one of those languages and something sounds odd, a correction to that file alone is a great first pull request.

### Naming

The programs, the folders and the variables keep the names of AstroHybrid on purpose. They let an AstroHybrid installation be updated to this one
without losing anything, and its changes be brought here. Please do not rename them.

## Bringing changes from the original project

This repository has the whole history of [imnotsharingmyname/pcportastrobot](https://github.com/imnotsharingmyname/pcportastrobot) up to version
1.2.41 (commit `913df04`), with the same commits, so git knows what is already here.

```powershell
git remote add original https://github.com/imnotsharingmyname/pcportastrobot.git
git fetch original --no-tags
git log --oneline main..original/main
git switch -c from-original
git merge original/main
```

`--no-tags` matters: its version tags would be mixed with the ones of this project. When merging:

- **`AstroHybrid.App`**: here it only has the models and the services. The windows of the original were replaced by `Launcher`, so a new option
  there has to be added to `Launcher/Catalog`, with its texts.
- **`Source/kyty-hybrid` and `Source/anyps5`**: two patches can have the same number. Keep both, renumber the new ones after the last of this
  series, apply the whole series to a clean clone and build it.
- **Files that were removed here** (work notes, windows, old scripts) come back as conflicts: leave them out.

To bring only one pull request, `git fetch original pull/<number>/head` and `git cherry-pick`, which keeps its author.

## Licences

By contributing you accept that your change is published under the same terms as the part it belongs to: GPL-2.0 for the patches of KytyPS5 and
AnyPS5. The original project does not have a licence for the rest of its code; see [NOTICE](NOTICE).
