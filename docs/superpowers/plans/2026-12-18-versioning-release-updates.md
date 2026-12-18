# Versioning, Release Pipeline and Automatic Updates Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every build carries a GitVersion number, every merge to `main` that changes code is tagged and released as a Velopack package on this repo's GitHub Releases, Laser Send updates itself on close, and every pull request is scanned by Gitleaks.

**Architecture:** GitVersion and `vpk` run as .NET local tools (`.config/dotnet-tools.json`), so `src/` gains one package only: Velopack, in `src/LaserSend`. The CI gate becomes a reusable workflow that both `ci.yml` and the new `release.yml` call. Version display and the two release constants live in the package-free `MercuryLaser` library so they can be unit tested; the Velopack calls live in one class in the window.

**Tech Stack:** .NET 10, Windows Forms, GitVersion.Tool (TrunkBased/preview1), Velopack + vpk, GitHub Actions (windows-latest, ubuntu-latest), gitleaks-action.

**Spec:** `docs/superpowers/specs/2026-12-17-versioning-release-updates-design.md`

## Global Constraints

- No NuGet packages in `src/MercuryLaser` or `src/MercuryLaser.Cli`. Velopack only in `src/LaserSend`.
- Velopack package ID is exactly `MercuryLaserSend`. Never `LaserSend` (that is `%LocalAppData%\LaserSend`, dad's settings and send history).
- Update source is exactly `https://github.com/erendrake/lightburn-mercury-printer`, no token, `prerelease: false`.
- Local builds report version `0.0.0-dev`. First release is `0.1.0` (`next-version: 0.1.0`).
- Releases only from pushes to `main` that change code; `docs/**`, `**/*.md`, `lightburnTestFiles/**` alone do not release. `concurrency: { group: release, cancel-in-progress: false }`.
- Tag `vX.Y.Z` is pushed only after the package has built.
- Nothing ever sends to the laser (CLAUDE.md hard rule 1). Tests never touch the network.
- Repo code style (`.editorconfig`, CLAUDE.md): one type per file, no `var` unless the type is spelled out, XML doc comments, messages for dad in plain words, no em-dashes.
- Do not commit or push unless Chris asks (CLAUDE.md rule 5). Where a step says "Commit", stage and ask, or commit if Chris has said to for this run.
- Claude cannot write under `.github/`. Tasks 3, 4 and 6 need Chris to allow it for those files, or Claude writes the YAML into the task's report and Chris moves it into place.
- The next decision number is **D63** (the spec says D59; main has since reached D62).

## Review Focus

1. **Update check with no network or GitHub down:** the window starts and works normally, nothing shown, one `activity.log` line. (Task 5, manual check list.)
2. **Window closed while a download is still running:** no update is applied, nothing hangs on close, the next start checks again. (Task 5.)
3. **Running from a build folder or `dotnet run`:** no update check at all, no error. (Task 5.)
4. **`=semver: none` merge or a re-run of a finished release:** the release job stops with a notice and publishes nothing twice. (Task 6, dry-run check.)
5. **InformationalVersion forms the version helper meets:** `0.4.0+abc123`, `0.4.1-PullRequest12.3+sha.abc`, empty, null. (Task 2 tests.)

---

### Task 0: Bring the branch up to date

- [ ] **Step 1:** In the `release-pipeline` worktree, `git rebase origin/main` (main is ahead by PRs #7 and #8). Only the spec and this plan are on the branch; no conflicts expected.
- [ ] **Step 2:** `dotnet test tests/MercuryLaser.Tests` passes (about 1125 tests).

### Task 1: Version numbers from git

**Files:**
- Create: `.config/dotnet-tools.json`, `GitVersion.yml`
- Modify: `Directory.Build.props`

**Interfaces:**
- Produces: `dotnet tool restore` then `dotnet dotnet-gitversion --show-variable SemVer` prints the version; MSBuild property `Version` defaults to `0.0.0-dev`; CI passes `-p:Version=<SemVer> -p:InformationalVersion=<SemVer>+<ShortSha>`.

- [ ] **Step 1:** `dotnet new tool-manifest`, then `dotnet tool install GitVersion.Tool` and `dotnet tool install vpk`, each at the latest stable version (check with Context7). Versions are pinned by the manifest. The `vpk` version must equal the Velopack package version used in Task 5.
- [ ] **Step 2:** `GitVersion.yml`:
  ```yaml
  workflow: TrunkBased/preview1
  next-version: 0.1.0
  ```
- [ ] **Step 3:** In `Directory.Build.props` add `<Version Condition="'$(Version)' == ''">0.0.0-dev</Version>` with a one-line comment: local builds are never mistaken for releases; CI passes the real number.
- [ ] **Step 4: Verify.** `dotnet tool restore && dotnet dotnet-gitversion --show-variable SemVer` prints a `0.1.0` pre-release on this branch (for example `0.1.0-worktree-release-pipeline.1`). The `0.0.0-dev` default is proven by Task 2's `mercury --version` test.
- [ ] **Step 5: Commit** `Version numbers from GitVersion; local builds are 0.0.0-dev`.

### Task 2: Show the version; pin the release constants

**Files:**
- Create: `src/MercuryLaser/AppVersion.cs`, `src/MercuryLaser/ReleaseInfo.cs`
- Modify: `src/MercuryLaser.Cli/Program.cs` (usage text and a `--version` / `version` command), `src/LaserSend/MainForm.cs:148` (title) and `:226` (start line)
- Test: `tests/MercuryLaser.Tests/AppVersionTests.cs`, `tests/MercuryLaser.Tests/ReleaseInfoTests.cs`, `tests/MercuryLaser.Tests/Cli/ProgramTests.cs`

**Interfaces:**
- Produces:
  - `public static class AppVersion { public static string Display(string? informationalVersion); public static string Of(Assembly assembly); }` in namespace `MercuryLaser`. `Of` reads `AssemblyInformationalVersionAttribute` and calls `Display`.
  - `public static class ReleaseInfo { public const string PackageId = "MercuryLaserSend"; public const string RepositoryUrl = "https://github.com/erendrake/lightburn-mercury-printer"; }` in namespace `MercuryLaser`, with a doc comment saying why each must never change (spec, "Where releases live" and the package ID bullet).

- [ ] **Step 1: Failing tests.**
  ```csharp
  [Theory]
  [InlineData("0.4.0+3f2a9c1", "0.4.0")]
  [InlineData("0.4.1-PullRequest12.3+sha.3f2a9c1", "0.4.1-PullRequest12.3")]
  [InlineData("0.0.0-dev", "0.0.0-dev")]
  [InlineData("", "0.0.0-dev")]
  [InlineData(null, "0.0.0-dev")]
  public void Display_drops_the_commit_and_falls_back_to_dev(string? informational, string expected)
      => Assert.Equal(expected, AppVersion.Display(informational));

  [Fact]
  public void Uninstalling_cannot_delete_the_settings_or_send_history()
  {
      // Velopack installs to, and on uninstall deletes, %LocalAppData%\{PackageId}.
      string installRoot = Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ReleaseInfo.PackageId) + Path.DirectorySeparatorChar;
      Assert.Equal("MercuryLaserSend", ReleaseInfo.PackageId);
      Assert.False(SendLog.DefaultFolder.StartsWith(installRoot, StringComparison.OrdinalIgnoreCase));
      Assert.False(LocalState.DefaultPath.StartsWith(installRoot, StringComparison.OrdinalIgnoreCase));
  }
  ```
  Plus `Repository_url_is_this_repo` pinning the URL, and in `ProgramTests`: `Version_prints_the_version` runs `--version`, expects exit 0 and output `mercury 0.0.0-dev` (tests are local builds).
- [ ] **Step 2:** Run `dotnet test tests/MercuryLaser.Tests --filter "AppVersion|ReleaseInfo|Version_prints"`; expect compile failure.
- [ ] **Step 3:** Implement `AppVersion` (cut at the first `+`, trim, empty or null gives `0.0.0-dev`) and `ReleaseInfo`. In the CLI, `mercury --version` and `mercury version` print `mercury <AppVersion.Of(typeof(Program).Assembly)>` and return 0; add to the usage text.
- [ ] **Step 4:** Window: `Text = $"{ApplicationName} {AppVersion.Of(typeof(MainForm).Assembly)}";` and the start line becomes `Laser Send started, version {that}.` (replaces `Application.ProductVersion`, which carries the `+sha`). Message boxes keep `ApplicationName` alone.
- [ ] **Step 5:** Tests pass; `dotnet build lightburn-mercury.slnx -c Release -warnaserror -p:EnableWindowsTargeting=true` clean; `dotnet format lightburn-mercury.slnx --verify-no-changes` (needs `-p:EnableWindowsTargeting=true` on a Mac, see memory "Mac build quirks").
- [ ] **Step 6: Commit** `Show the version in the window title, the activity log and mercury --version`.

### Task 3: Gitleaks on pull requests

**Files:**
- Create: `.gitleaks.toml`
- Modify: `.github/workflows/ci.yml` (new job)

- [ ] **Step 1:** `.gitleaks.toml` (verified locally 2026-12-18: full history passes, a different fake secret is still caught):
  ```toml
  [extend]
  useDefault = true

  [[allowlists]]
  description = "Made-up LightBurn pairing secret and the token the tests expect from it"
  regexTarget = "match"
  regexes = ['''aB3dE7fG9hJ1kL5m''', '''f7c9e5a0d68a985e547b4f8e4e4d8873da8c14694f21655c7b88edb3b8dc01a4''']
  ```
- [ ] **Step 2: Verify locally.** `gitleaks git --log-opts="--all" -v .` reports `no leaks found` (it reads `.gitleaks.toml` from the repo root).
- [ ] **Step 3:** Add job `secrets` to `ci.yml`: `runs-on: ubuntu-latest`, `permissions: contents: read`, `actions/checkout@v7` with `fetch-depth: 0`, then `gitleaks/gitleaks-action` at its latest major, pinned by commit SHA (look it up), `env: GITHUB_TOKEN: ${{ secrets.GITHUB_TOKEN }}`. Comment: personal account, so no `GITLEAKS_LICENSE`.
- [ ] **Step 4: Commit** `Scan every pull request for secrets with Gitleaks`.

### Task 4: The CI gate as a reusable workflow, with the version

**Files:**
- Create: `.github/workflows/gate.yml`
- Modify: `.github/workflows/ci.yml`

**Interfaces:**
- Produces: `gate.yml` with `on: workflow_call`, output `semver` (GitVersion `SemVer`) and `short-sha`. Callers: `uses: ./.github/workflows/gate.yml`.

- [ ] **Step 1:** Move the existing `build-and-test` job from `ci.yml` into `gate.yml` unchanged except: checkout `fetch-depth: 0`; after setup-dotnet, `dotnet tool restore` and a GitVersion step writing `semver` and `short-sha` to `$GITHUB_OUTPUT`; the Build step adds `-p:Version=${{ steps.version.outputs.semver }} -p:InformationalVersion=<semver>+<short-sha>`.
- [ ] **Step 2:** `ci.yml` keeps its triggers and concurrency and becomes: job `gate: uses: ./.github/workflows/gate.yml`, plus Task 3's `secrets` job.
- [ ] **Step 3: Verify** on the pull request: both jobs green; the Build step's log shows the version passed in.
- [ ] **Step 4: Commit** `CI: reusable gate with the GitVersion number`.

### Task 5: Velopack in Laser Send

**Files:**
- Modify: `src/LaserSend/LaserSend.csproj` (`PackageReference Velopack`, same version as `vpk` in Task 1), `src/LaserSend/Program.cs`, `src/LaserSend/MainForm.cs`
- Create: `src/LaserSend/UpdateCheck.cs`

**Interfaces:**
- Consumes: `ReleaseInfo.RepositoryUrl`, `AppVersion` (Task 2), `ActivityLog.Write(string message, string detail = "")`.
- Produces: `internal sealed class UpdateCheck(ActivityLog activity)` with `Task<string?> DownloadNewerAsync()` (returns the new version for display, or null when none, not installed, or failed) and `void ApplyAfterExit()` (does nothing unless a download finished).

- [ ] **Step 1:** `Program.Main`: first line `VelopackApp.Build().Run();`, before `SetHighDpiMode`.
- [ ] **Step 2:** `UpdateCheck`: `UpdateManager` over `new GithubSource(ReleaseInfo.RepositoryUrl, accessToken: null, prerelease: false)`. If `!manager.IsInstalled` return null without logging. Otherwise `CheckForUpdatesAsync`; when not null, `DownloadUpdatesAsync`, keep the `UpdateInfo`, log `Downloaded Laser Send <version>; it will be installed when the window closes.` and return the version. Any exception: log `Could not check for a newer Laser Send.` with the exception's message as detail, return null. `ApplyAfterExit`: if a download finished, `manager.WaitExitThenApplyUpdates(info, restart: false, silent: true)` and log `Installing Laser Send <version> after closing.`
- [ ] **Step 3:** `MainForm`: a new strip `private readonly MessageStrip _updateNote = new(DockStyle.Bottom, MessageStrip.OneLine, hideWhenEmpty: true);` added just above `_status`, so it never replaces a send result. In the `Shown` handler, after the start line, fire `DownloadNewerAsync` without awaiting the open-file path; when it returns a version, show `A newer Laser Send ({version}) is ready. It will be installed when you close this window.` as `MessageKind.Good`. In `FormClosed`, call `ApplyAfterExit()` after the existing disposals. A download still running at close is abandoned (no await on close).
- [ ] **Step 4: Verify** `dotnet build lightburn-mercury.slnx -c Release -warnaserror -p:EnableWindowsTargeting=true` and `dotnet format` clean on the Mac. `dotnet test` still passes. Velopack must not be referenced by any project but LaserSend (`grep -r Velopack src/*/*.csproj`).
- [ ] **Step 5: Manual checks** (Windows, after Task 6's dry run, recorded in `docs/testing.md` as not tried until done): Review Focus 1 to 3.
- [ ] **Step 6: Commit** `Laser Send updates itself from GitHub Releases, on close`.

### Task 6: Release on merge

**Files:**
- Create: `.github/workflows/release.yml`

**Interfaces:**
- Consumes: `gate.yml` outputs `semver`, `short-sha`; `ReleaseInfo.PackageId` (the literal `MercuryLaserSend`, with a comment pointing at `src/MercuryLaser/ReleaseInfo.cs`).

- [ ] **Step 1:** Triggers `push: branches: [main]` with `paths-ignore: ['docs/**', '**/*.md', 'lightburnTestFiles/**']`, and `workflow_dispatch`. Top-level `permissions: contents: read`; `concurrency: { group: release, cancel-in-progress: false }`.
- [ ] **Step 2:** Job `gate: uses: ./.github/workflows/gate.yml`.
- [ ] **Step 3:** Job `release`, `needs: gate`, `runs-on: windows-latest`, `permissions: contents: write`, checkout `fetch-depth: 0`, setup-dotnet 10, `dotnet tool restore`. `VERSION=${{ needs.gate.outputs.semver }}`. Steps in this order, each a step of its own:
  1. **Already released?** Push runs only: `gh release view v$VERSION` succeeds means stop all following steps with a `::notice::` (covers `=semver: none` and re-runs). Use a step output and `if:` on the rest.
  2. **Publish** both projects: `dotnet publish src/LaserSend -c Release -r win-x64 --self-contained -p:Version=$VERSION -p:InformationalVersion=$VERSION+<short-sha> -o publish`, then the same for `src/MercuryLaser.Cli` into `publish`. If the second publish overwrites a file with different content, use `-o publish/cli` instead and note it in setup.md.
  3. **Pack:** `dotnet vpk download github --repoUrl <url> --token ${{ secrets.GITHUB_TOKEN }}` (tolerate "no releases" on the first run), then `dotnet vpk pack --packId MercuryLaserSend --packVersion $VERSION --packDir publish --mainExe LaserSend.exe --icon src/LaserSend/LaserSend.ico --packTitle "Laser Send"`.
  4. **Dry run** (`workflow_dispatch`): upload `Releases/` with `actions/upload-artifact` and end.
  5. **Tag** (push runs): if `v$VERSION` does not exist, `git tag v$VERSION ${{ github.sha }}` and `git push origin v$VERSION`; if it exists on the same commit, continue; on another commit, fail.
  6. **Upload:** `dotnet vpk upload github --repoUrl <url> --token ${{ secrets.GITHUB_TOKEN }} --publish --tag v$VERSION --releaseName "Laser Send $VERSION"`, then `gh release upload v$VERSION lightburn/Mercury.lbzip`.
- [ ] **Step 4: Verify** with a dry run from the Actions tab on the pull request's branch: the artifact holds `MercuryLaserSend-win-Setup.exe` and a full `.nupkg`. Install it on a Windows machine that is not dad's: title shows the version, settings in `%LocalAppData%\LaserSend` untouched, uninstall leaves that folder.
- [ ] **Step 5: Commit** `Release on every merge to main: tag, pack with Velopack, publish`.

### Task 7: Docs

**Files:** `docs/decisions.md`, `docs/setup.md`, `docs/testing.md`, `docs/architecture.md`, `CLAUDE.md`, `README.md`

- [ ] **Step 1: D63** in `decisions.md`: Velopack in LaserSend (the one NuGet exception, and why: per-user install, deltas, update on close); package ID `MercuryLaserSend` and why; releases on this repo, which must stay public and keep its name, or installed copies stop updating silently; merge is release (Chris, 2026-12-17), `+semver:` messages; Gitleaks with the value allowlist.
- [ ] **Step 2:** `setup.md`: replace the publish note in "One-time setup" step 1 and 2 with: install from the latest release's `Setup.exe`, SmartScreen "More info, Run anyway" once, settings carry over; remove "Publish and install on dad's PC" from "Not done yet"; a line in "When dad calls": the version is in the title bar.
- [ ] **Step 3:** `testing.md` status rows, all not tried: install from `Setup.exe`; update arriving and applied on close; settings and send log survive update and uninstall; SmartScreen on update; no network at start.
- [ ] **Step 4:** `architecture.md`: `AppVersion`, `ReleaseInfo`, `UpdateCheck`. `CLAUDE.md`: Layout adds `.config/`, `GitVersion.yml`, `.gitleaks.toml`; Build/test/run adds `mercury --version`, "merging to main releases to dad", `+semver:`, the dry run, `gitleaks git -v .`; hard rule 5 gains "merging is releasing". `README.md`: one paragraph on releases and where `Setup.exe` is.
- [ ] **Step 5: Commit** `Docs: releases, updates and secret scanning (D63)`.

### Task 8: Chris's steps (not code)

1. Merge the `public-cleanup` branch, then make the repo public and turn on secret scanning and push protection.
2. Merge this branch. That merge is `0.1.0`. Install it on dad's PC over remote access.
3. Prove an update end to end before relying on it: merge any small code change (`0.1.1`), open and close Laser Send on a test machine, open again, see `0.1.1`. Mark it in `docs/testing.md`.
