# Versioning, a release pipeline, and automatic updates for Laser Send

Design, 2026-12-17. Status: approved by Chris, 2026-12-18.

## Why

Laser Send has never been installed on dad's PC, and nothing about a build says
which build it is: every assembly is 1.0.0.0, there are no tags, and the only
publishing note is one hand-typed `dotnet publish` line in `docs/setup.md`.
Each round of testing on the real laser produces a small fix to the window
(`history.md` 17), so new copies will need to reach dad's PC often. Chris wants
that to be one deliberate step on his side and no steps on dad's.

## Goals

1. **A version on every build.** Computed from git, shown in the window, written
   into every exe and dll, and in the activity log.
2. **Merging to `main` is the release** (Chris, 2026-12-17). On every merge that
   changes code, GitHub Actions runs the same gate as CI, lets GitVersion pick
   the next version, tags the merge commit `vX.Y.Z`, builds the Windows package,
   and publishes it. Nobody types a version or a tag.
3. **Dad installs once,** from a `Setup.exe`, with no admin prompt, and gets a
   desktop shortcut.
4. **After that, updates arrive by themselves.** Laser Send checks at start,
   downloads in the background, and installs when dad next closes the window.
5. **A dry run:** the same workflow, started by hand, builds the package and keeps
   it as a workflow artifact without publishing anything.
6. **No secret reaches the public repo through a pull request.** Gitleaks checks
   every pull request (Chris, 2026-12-18), alongside GitHub's own secret
   scanning and push protection, which Chris turns on when the repo goes public.

## Non-goals

- A Mac release, and moving the window off Windows Forms (talked over and
  dropped, 2026-12-17). The command line still builds and runs on the Mac from
  source as it does today.
- Code signing. It costs money each year; see "SmartScreen" below.
- Release channels (beta / stable). GitVersion's pre-release numbers make one
  possible later.
- Installing the LightBurn device for dad. `Mercury.lbzip` is attached to each
  release as a loose download, nothing more.

## Anti-goals (would be failures even if it all "works")

- **An update that lands mid-send, or interrupts dad with a question.** Updates
  apply only after the window has closed. No dialog asks about updating.
- **Losing dad's settings or send history.** `%LocalAppData%\LaserSend` holds
  `state.json`, `sent\sends.jsonl`, the last 20 jobs, and `activity.log`. Neither
  an update nor an uninstall may touch that folder.
- **A release that skipped the gate.** A release never publishes unless format,
  the `-warnaserror` build, tests, and the smoke test pass in the same run.
- **Any GitHub token on dad's PC.** The repo is public, so none is needed, and
  none can expire and stop his updates.
- **A release nobody merged.** Only a merge to `main` publishes. Branches, pull
  requests, and hand-pushed tags never do.
- **Two releases racing.** Two quick merges release one after the other, never
  at the same time.

Consequence to be aware of: every merged code change reaches dad the next time
he opens and closes Laser Send. A pull request that should not reach him yet
should not be merged yet, or carries `=semver: none` (see below).

## Constraints

- Hard rule 1 is untouched: nothing in the pipeline sends to the laser.
- Hard rule 2 is untouched: this is the 64-bit PC only.
- `src/` takes no NuGet packages without Chris's OK. Velopack is that OK,
  limited to `src/LaserSend` (see D59 below). `MercuryLaser` and the command line
  stay package-free.
- The repo `erendrake/lightburn-mercury-printer` becomes public (Chris,
  2026-12-17) and holds the releases itself. Checked before deciding: GCC's
  driver zip, Lynn's parameters PDF and the materials library were never
  committed; the docs (including `old-driver.md`) and dad's LAN address are
  in it.
- Under the current Claude Code permissions, Claude cannot write under
  `.github/`. Chris either allows that for this change or moves the workflow
  files into place himself.

## Approaches considered

| | What | Trade-off |
|---|---|---|
| **A. Velopack, releases on this repo's GitHub Releases (chosen)** | `vpk` packs the published app into `Setup.exe` plus full and delta update packages, uploaded to this repo's GitHub Releases. Laser Send reads them with Velopack's `GithubSource`. | One NuGet package in the window. Per-user install, no admin, deltas, update on close. |
| B. ClickOnce | Built into MSBuild, no package. | Driven by Visual Studio publish profiles, awkward from CI, still needs a public URL, warnings unless signed, aging. |
| C. Our own updater | Read a `latest.json`, download a zip, swap files with a helper. | No package, but we would own locked files, half-done updates, and rollback on a PC Chris cannot easily reach. |

The repo was private, and GitHub Releases of a private repo need a token. The
options were: make the repo public (chosen by Chris); keep it private and
publish to a separate public releases-only repo (a second repo and a
cross-repo token secret); or keep it private and put a read-only token on dad's
PC (it would unlock the source, and it expires, silently stopping updates).

For versioning, the alternatives to GitVersion were tag-only (`-p:Version=` from
the tag name, nothing between releases) and Nerdbank.GitVersioning (a NuGet
package in the build). GitVersion runs as a .NET local tool, so it adds nothing
to `src/`, and can choose the next number by itself, which merge-to-release
needs.

For triggering, the alternative to releasing on merge was releasing on a tag
Chris pushes by hand (the first draft). Chris chose merge.

## Design

### Versioning: GitVersion

- `.config/dotnet-tools.json`: a tool manifest with `GitVersion.Tool` and `vpk`
  pinned to exact versions, so local and CI runs agree.
- `GitVersion.yml` at the root: `workflow: TrunkBased/preview1`. On `main` this
  is continuous deployment: every commit has a plain `X.Y.Z`, and each merge
  adds one to the last number (`0.1.0`, `0.1.1`, ...). Pull request builds get
  a `-PullRequestN` label and are never released.
- Bigger steps come from the commit message, following GitVersion's defaults:
  `+semver: minor` (or `feature`) and `+semver: major` (or `breaking`).
  `=semver: none` in a commit inside the pull request keeps the number, which
  means that merge does not release (see the release job). Checked with
  GitVersion 7.0.2: `+semver: none` does not keep it, and neither does putting
  it only in the merge message, because `main` adds its own step.
- `Directory.Build.props`: `Version` defaults to `0.0.0-dev` when nothing passes
  one in, so a local build can never be mistaken for a release. CI runs
  `dotnet dotnet-gitversion` and passes `-p:Version=<SemVer>` (and
  `InformationalVersion=<SemVer>+<short sha>`) to build and publish.
- Every checkout that runs GitVersion uses `fetch-depth: 0`.
- First release: `0.1.0`, set with `next-version: 0.1.0` in `GitVersion.yml`
  because there are no tags yet. Majors stay 0 until the window has sent to the
  real laser.
- The tag is the record of what was released: `v` plus the version, on the
  merge commit, created by the workflow.

### Showing the version

- A small `AppVersion` type in `MercuryLaser` (testable, no packages) reads
  `AssemblyInformationalVersionAttribute` and returns the display form (`0.4.0`,
  `0.4.1-PullRequest12.3`, or `0.0.0-dev`), without the `+sha`.
- The window title becomes `Laser Send 0.4.0`, so dad can read the version to
  Chris over the phone.
- `mercury --version` prints it.
- `ActivityLog` writes one line per start: `Laser Send 0.4.0 started`.

### Workflows

**`ci.yml` (existing)** gains `fetch-depth: 0`, a GitVersion step, and passes the
version to build. Otherwise unchanged. Turning the gate into a reusable workflow
(`on: workflow_call`) lets the release run exactly the same steps without
copying them.

**Secret scanning in `ci.yml` (new job, Chris 2026-12-18).** A `gitleaks` job
on `ubuntu-latest`, beside the Windows job, on `pull_request` and pushes to
`main`:

- `actions/checkout` with `fetch-depth: 0`, then `gitleaks/gitleaks-action`
  (v2 or later, pinned by commit SHA) with `GITHUB_TOKEN`. No `GITLEAKS_LICENSE`:
  the repo belongs to a personal account.
- A failing scan fails the pull request's checks. It is not part of the
  release gate's reusable workflow, because a release runs on code that already
  passed it as a pull request; the builder may include it there too.
- `.gitleaks.toml` at the root extends the default rules (`[extend] useDefault =
  true`) and allowlists exactly the two made-up LightBurn values the tests use
  (the pairing secret `aB3dE7fG9hJ1kL5m` and the 64-character token the tests
  expect from it), by value, not by path. A real secret pasted into a test file
  is still caught. A full-history scan on 2026-12-18 found nothing else.
- Locally: `gitleaks git -v .` (Homebrew `gitleaks`) runs the same rules.

**`release.yml` (new)**, Windows runner:

- Triggers: `push` to `main`, ignoring changes only to `docs/**`, `**/*.md`,
  and `lightburnTestFiles/**` (a docs-only merge does not release); and
  `workflow_dispatch` (dry run: everything except tagging and publishing).
- `concurrency: { group: release, cancel-in-progress: false }`, so merges
  release one at a time and none is dropped.
- Job 1: the CI gate (the reusable workflow), on the merge commit.
- Job 2, after it passes:
  1. GitVersion on the merge commit gives `X.Y.Z`.
  2. If a release `vX.Y.Z` already exists, stop with a notice, not
     an error. That covers `=semver: none` and a re-run of a run that already
     finished.
  3. `dotnet publish src/LaserSend -c Release -r win-x64 --self-contained` and
     `dotnet publish src/MercuryLaser.Cli` with the same settings into the same
     folder, so `mercury.exe` ships beside `LaserSend.exe` for remote
     troubleshooting. If the two self-contained publishes clash in one folder,
     put `mercury` in a `cli\` subfolder instead (the builder's call).
     `pattern.json` comes along as it does today.
  4. `vpk download github` from this repo (the previous release, so
     deltas can be built), then `vpk pack` with `--packId MercuryLaserSend
     --packVersion X.Y.Z --packDir <publish> --mainExe LaserSend.exe --icon
     src/LaserSend/LaserSend.ico --packTitle "Laser Send"`.
  5. Tag the merge commit `vX.Y.Z` in the source repo and push the tag, unless
     it is already there on the same commit (a re-run). Tagging comes after the
     package is built, so a broken build never leaves a tag behind.
  6. `vpk upload github` to this repo with `--publish --tag vX.Y.Z`,
     then attach `lightburn/Mercury.lbzip` to the same release. If the upload
     fails, re-running the job finds the tag on the same commit, GitVersion
     gives the same number, and the upload is tried again.
  Dry run: steps 1, 3 and 4 only, and the `Releases` folder is kept as a
  workflow artifact.
- Tags pushed with the workflow's own `GITHUB_TOKEN` do not start other
  workflows. That is why tagging and releasing are one workflow, and nothing
  else listens for tags.
- Permissions: `contents: write` (push the tag, create the release, upload
  files) with the workflow's own `GITHUB_TOKEN`, for the release job only. No
  secrets to create.

### Where releases live

This repo's GitHub Releases, `https://github.com/erendrake/lightburn-mercury-printer`.
Every installed copy looks for updates only at the address it was built with,
and a failed check is logged, not shown, so renaming or moving the repo, or
making it private again, would leave dad's copy silently stuck until someone
reinstalls it by hand. The address lives in one constant in `UpdateCheck`, and
`docs/decisions.md` says so where someone would think of renaming.

### In Laser Send

- **Package ID `MercuryLaserSend`, not `LaserSend`.** Velopack installs to
  `%LocalAppData%\{packId}` and deletes that whole folder on uninstall, and
  `%LocalAppData%\LaserSend` is where dad's settings and send history live.
  A test pins the package ID string to guard against someone "tidying" it
  back.
- `Program.Main` calls `VelopackApp.Build().Run()` first, as Velopack requires.
- A new `UpdateCheck` class in `src/LaserSend`, the only place that touches
  Velopack:
  - Runs once, in the background, after the window is shown.
  - Does nothing when `UpdateManager.IsInstalled` is false (running from a build
    folder or `dotnet run`).
  - Source: `new GithubSource("https://github.com/erendrake/lightburn-mercury-printer",
    accessToken: null, prerelease: false)`. One request per start is far under
    GitHub's 60 per hour limit for anonymous requests.
  - If there is a newer version: download it, then show one quiet note: "A newer
    Laser Send (0.5.0) is ready. It will be installed when you close this
    window." The note must not replace a send result or an error in the status
    strip (the builder picks which strip).
  - When the window closes with an update downloaded:
    `WaitExitThenApplyUpdates(update, silent: true, restart: false)`. The next
    time dad opens Laser Send it is the new version.
  - Any failure (no network, GitHub down, a bad package) goes to `activity.log`
    with the system's error text after a `|`, as other failures do, and is not
    shown to dad. An old version keeps working.

### Install and support (docs)

- **Dad's one-time install:** run `Setup.exe` from the latest release. Unsigned,
  so Windows SmartScreen says "Windows protected your PC" the first time: More
  info, then Run anyway. Chris can do this step over remote access. Updates are
  applied by Velopack's own `Update.exe` and are expected not to show SmartScreen
  again; verify on the first real update.
- **The settings carry over.** `state.json` was already outside the program
  folder (D38).
- **A bad release:** merge a fix (or a revert); it releases as the next version. Velopack does not go backwards by
  itself, so "roll back" means releasing the old code under a newer number.
- **Version on the phone:** the title bar.

### Docs to update in the same change

- `docs/decisions.md`: **D59**, Velopack in LaserSend (the NuGet exception and
  why), the package ID and why, releases on this repo and why it must stay public and keep its name, update on
  close and silent.
- `docs/setup.md`: replace the "Publish and install" note with the install steps
  above. Remove it from "Not done yet".
- `docs/testing.md`: new rows, all "not tried": install on dad's PC, an update
  arriving, settings surviving an update, SmartScreen behavior.
- `CLAUDE.md`: Build, test, run says that merging to `main` releases, how
  `+semver:` messages change the number, and how to start the dry run. Hard
  rule 5 gains: merging is releasing to dad. Layout gets `.config/` and
  `GitVersion.yml`.
- `README.md`: one paragraph on releases.
- `docs/testing.md` or `CLAUDE.md` "How to check a change": the Gitleaks check
  and the local command.

## Testing

- Unit tests (`MercuryLaser.Tests`): `AppVersion` display forms; the package ID
  constant. No test touches the network or GitHub.
- The pipeline: a dry run via `workflow_dispatch`, then download the artifact and
  install it on a Windows machine that is not dad's.
- The update path, end to end, before dad gets anything: install `v0.1.0`, release
  `v0.1.1`, start the old one, close it, start again, and see `0.1.1` in the
  title and settings intact. Mark it in `docs/testing.md`.

## What Chris has to do (cannot be done from here)

1. Make the repo public (Settings, General, Danger Zone).
2. Allow Claude to write `.github/workflows/*.yml`, or move the files into place.
3. Merge the change that adds the pipeline. That merge is `0.1.0`, the first
   release, so the repo must be public first.

## Left to the builder

- Exact versions of Velopack, `vpk`, and GitVersion (latest stable; check with
  Context7 at the time).
- Whether `mercury` shares the publish folder or gets `cli\`.
- Which strip carries the update note, and its exact wording within the rule
  above.
- How the reusable gate workflow is split out of `ci.yml`.
