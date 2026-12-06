<div align="center">

<img src="docs/icon.png" width="96" alt="Claude Skill Manager icon" />

# Claude Skill Manager

**A free desktop app to browse, install, update and remove Claude skills, with no terminal needed.**

Windows · macOS · Linux

[![CI](https://github.com/rishigchauhan/claude-skill-manager/actions/workflows/ci.yml/badge.svg)](https://github.com/rishigchauhan/claude-skill-manager/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/rishigchauhan/claude-skill-manager?label=download)](https://github.com/rishigchauhan/claude-skill-manager/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)

<img src="docs/screenshots/installed.png" alt="Installed skills, with update badges" width="860" />

</div>

---

## ⬇️ Download and run (2 minutes)

1. Go to the **[latest release](https://github.com/rishigchauhan/claude-skill-manager/releases/latest)**.
2. Download the file for your computer: `win-x64.zip` for Windows, `osx-arm64.zip` for a Mac with an Apple chip, `osx-x64.zip` for an Intel Mac, `linux-x64.tar.gz` for Linux.
3. Unzip it and double-click **ClaudeSkillManager** (on Mac: **Claude Skill Manager**).

Nothing else to install. See [Download](#download) below if Windows or macOS shows a warning the first time.

## Why

[Skills](https://code.claude.com/docs/en/skills) are folders with a `SKILL.md` file that teach Claude how to do a job your way. They're great, but sharing them means copying folders around by hand, and nobody knows which copy is the latest.

Claude Skill Manager handles that for you:

- 📚 **Browse** skills from a folder on your PC (like a shared team library) or from any GitHub repo
- ⬇️ **Install** with one click into `~/.claude/skills`, so Claude Code uses them in every project
- 🔄 **Update**: see which skills changed at the source and update one or all of them
- ✏️ **Spot local edits**: skills you changed yourself are marked *Edited locally* and never overwritten by "Update all"
- 🗑️ **Remove safely**: removed skills go to a backup folder, not the bin, so you can get them back
- 📦 **Export ZIP for the Claude app**: one click makes the ZIP the Claude app's *Upload a skill* button expects
- 📊 **Export to CSV**: get your skill list in Excel, with a *Done* column for ticking things off
- ⚠️ **Checks each skill**: warns about a missing `name` or `description`, names the Claude app may reject, and more

## Download

Grab the file for your computer from the **[latest release](https://github.com/rishigchauhan/claude-skill-manager/releases/latest)**. You don't need to install .NET or anything else.

| Your computer | File | How to start it |
|---|---|---|
| Windows (most PCs) | `ClaudeSkillManager-x.y.z-win-x64.zip` | Unzip it and double-click `ClaudeSkillManager.exe` |
| Windows on ARM | `ClaudeSkillManager-x.y.z-win-arm64.zip` | Same as above |
| Mac with Apple chip (M1 or later) | `ClaudeSkillManager-x.y.z-osx-arm64.zip` | Unzip it and move **Claude Skill Manager** to Applications |
| Mac with Intel chip | `ClaudeSkillManager-x.y.z-osx-x64.zip` | Same as above |
| Linux | `ClaudeSkillManager-x.y.z-linux-x64.tar.gz` | Extract it and run `./ClaudeSkillManager` |

> **First launch warnings.** The app isn't code-signed yet, so your computer may warn you once.
> - **Windows:** if SmartScreen says *"Windows protected your PC"*, click **More info**, then **Run anyway**.
> - **macOS:** right-click the app and choose **Open**, then **Open** again. If macOS says the app is damaged, run `xattr -cr "/Applications/Claude Skill Manager.app"` in Terminal once.
>
> Every release lists SHA-256 checksums in `SHA256SUMS.txt` if you want to check your download.

## How to use it

1. **Open the app.** It starts with two sources: the official [anthropics/skills](https://github.com/anthropics/skills) repo and the [skills in this repo](skills).
2. **Add your own sources** under *Sources and settings*: click **Add folder...** to pick a skills folder on your PC, or paste a GitHub repo such as `owner/repo` or `https://github.com/owner/repo/tree/main/skills`.
3. **Browse** shows every skill it found. Search, read the `SKILL.md`, then click **Install**.
4. **Installed** shows what you have. Click **Refresh and check updates** now and then, and **Update all** when updates show up.
5. **Want it in the Claude app too?** Select a skill, click **Export ZIP for Claude app**, then upload the ZIP in Claude at **Customize > Skills > + > Upload a skill**.

<table>
<tr>
<td><img src="docs/screenshots/browse.png" alt="Browse tab" /></td>
<td><img src="docs/screenshots/sources.png" alt="Sources and settings tab" /></td>
</tr>
</table>

### Share a skills library with friends

Keep your skills in one folder, with one sub-folder per skill and as many category folders as you like:

```
my-skills/
├── development/
│   ├── code-review/SKILL.md
│   └── dotnet-testing/SKILL.md
└── writing/
    └── release-notes/SKILL.md
```

Then either share the folder (a USB stick, OneDrive, Google Drive and so on) and have friends add it with **Add folder...**, or push it to a GitHub repo and have them add `your-name/my-skills`. When you improve a skill, their app shows **Update available**.

## Skills in this repo

This repo also ships ready-made skills in the [`skills/`](skills) folder. To get them, add `rishigchauhan/claude-skill-manager/skills` as a source under *Sources and settings*.

| Skill | What it does |
|---|---|
| [faceless-ai-explainer-video](skills/faceless-ai-explainer-video/SKILL.md) | Daily faceless Reels/Shorts that explain one new AI topic in simple Hindi/Hinglish with desi village analogies, using free tools only. Say "aaj ka video" to start. |

## Where skills go

| | Location | Notes |
|---|---|---|
| **Claude Code** (default) | `~/.claude/skills/<skill-name>/SKILL.md` | On Windows that's `C:\Users\<you>\.claude\skills`. Loaded in all your projects. |
| **One project only** | `<project>/.claude/skills/<skill-name>/SKILL.md` | Pick this folder under *Sources and settings > Install folder*. |
| **Claude app** (web and desktop) | Uploaded as a ZIP | The app has no local skills folder, so use **Export ZIP for Claude app**. |

These paths come from the [Claude Code skills docs](https://code.claude.com/docs/en/skills) and the [Claude help article on skills](https://support.claude.com/en/articles/12512180-use-skills-in-claude), checked in December 2026. Tell us in an issue if they change.

The app keeps its own settings, download cache and removed-skill backups in:

- Windows: `%APPDATA%\ClaudeSkillManager`
- macOS and Linux: `~/.config/ClaudeSkillManager`

## FAQ

**Is this made by Anthropic?**
No. It's an independent open-source project and isn't affiliated with or endorsed by Anthropic. "Claude" is a trademark of Anthropic.

**Is it safe?**
The app only copies folders and downloads public GitHub repos. It never runs a skill's scripts and never sends your data anywhere. Skills themselves can tell Claude to run code, though, so **only install skills from people you trust** and read the `SKILL.md` first (the app shows it).

**Can I use private GitHub repos, or I'm hitting GitHub's rate limit?**
Set a `GITHUB_TOKEN` environment variable with a [personal access token](https://github.com/settings/tokens) that can read the repo, then restart the app. The app never saves the token.

**What does "Edited locally" mean?**
You (or something else) changed the installed copy after the app installed it. *Update all* skips these skills so your changes are safe. To take the source version anyway, select the skill and click **Replace my changes with source**. Your old copy is backed up first.

**What does "Manual" mean?**
The skill is in your skills folder but wasn't installed by this app, so it doesn't know where updates come from. Install it again from a source to start tracking it.

**I removed a skill by mistake.**
Click **Open removed-skill backups** under *Sources and settings* and copy the folder back into your skills folder.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/rishigchauhan/claude-skill-manager.git
cd claude-skill-manager
dotnet run --project src/SkillManager.App      # start the app
dotnet test                                    # run the tests
build/publish.sh 0.1.0                         # build downloads for every platform into ./artifacts
```

Project layout:

```
src/SkillManager.Core     Skill parsing, sources, install/update/remove, ZIP export (no UI, fully tested)
src/SkillManager.App      Avalonia desktop app (MVVM with CommunityToolkit.Mvvm)
tests/                    xUnit tests for the core
tools/Screenshot          Renders the README screenshots off-screen
build/                    Publish script and macOS app bundle files
```

### Make a release

Either push a version tag:

```bash
git tag v0.2.0
git push origin v0.2.0
```

or on GitHub go to **Releases > Draft a new release**, type a new tag such as `v0.2.0`, and click **Publish release**. Either way, GitHub Actions builds every download and attaches them to the release in a few minutes.

## Roadmap

- [ ] Command-line companion (`csm install owner/repo/skill`) built on the same core
- [ ] Skill templates: create a new skill from inside the app
- [ ] Windows installer and code signing
- [ ] A shared index of community skill repos
- [ ] Install from Claude Code plugin marketplaces

Ideas and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE). Skills you install keep their own licenses, which the app shows next to each skill when the skill states one.

If this saves you time, please ⭐ the repo so others can find it.
