# Contributing

Thanks for helping! Bug reports, ideas and pull requests are all welcome.

## Report a bug or ask for a feature

Open an [issue](https://github.com/rishigchauhan/claude-skill-manager/issues). For bugs, please include your OS, the app version (shown in the window title), and the steps to reproduce.

## Send a pull request

1. Fork the repo and create a branch.
2. Make your change. Put logic in `src/SkillManager.Core` with a test in `tests/` where you can, and keep the UI in `src/SkillManager.App` thin.
3. Run `dotnet test` and make sure it passes.
4. If you changed the UI, run `dotnet run --project tools/Screenshot -- docs/screenshots` to refresh the README screenshots.
5. Open the pull request and describe what changed and why.

## Ground rules

- Never delete user files outright. Back them up to the removed-skills folder instead.
- Don't add telemetry or send user data anywhere.
- Keep the wording in the app plain and friendly.
