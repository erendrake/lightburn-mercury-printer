# Experiments Window Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** An Experiments window in Laser Send that walks dad through 25 guided laser experiments, one build, with numbers Chris can override from `experiments.json`.

**Architecture:** All experiment logic lives in the class library (`src/MercuryLaser/Experiments/`): each experiment is data (titles, steps, text) plus build functions that return a `LaserJob`. New job-format features go into `JobWriter` behind a `JobOptions` record whose defaults reproduce today's bytes. The window (`src/LaserSend/ExperimentsForm.cs`) only shows steps, collects the stamp fields, and sends through a send path shared with the main window. The CLI gets `mercury experiment` for writing `.prn` files.

**Tech Stack:** C# / .NET 10, Windows Forms, xUnit, no NuGet packages in `src/`. Python 3 + Pillow for `tools/render_job.py`.

**Spec:** `docs/superpowers/specs/2026-12-17-experiments-design.md` (approved by Chris 2026-12-17). Driver details: `docs/superpowers/notes/2026-12-17-driver-findings-for-experiments.md` and `docs/superpowers/notes/2026-12-17-more-experiment-ideas.md`. Read all three before starting.

## Global Constraints

- Never send to the laser. Tests talk only to 127.0.0.1 and never to port 19520. No task runs `send`, `--send` or the Send button.
- With `JobOptions` at its defaults, every existing test, `CapturedJobTests` included, passes unchanged. Ordinary LightBurn and XPS jobs are byte for byte the same.
- No NuGet packages in `src/`. The window may use `System.Drawing` (part of Windows Forms) for the stamp text; the library may not.
- Code style per `.editorconfig` and CLAUDE.md: one type per file, folder matches namespace, no `var` unless the right side spells the type, explicit `private`, file-scoped namespaces, `_camelCase` fields, XML doc comments on types.
- No em-dashes anywhere (prose, comments, messages).
- Dad's text (step titles, material, setup, watch-for, if-something-goes-wrong) never contains: `pen`, `DPI`, `raster`, `vector`, `mask`, `RS`, `PPI`, `run-up`, `HP-GL`. Those go in `ForChris`. Dad's text says "fill" and "line" / "outline", never "cut" for line work (spec, "A word on terms"). "Cut" is allowed only for the cutting-through and kerf experiments (9, 10), where pieces really come out.
- Limits: speed at most 90 (percent) by default, power at most 100. Both in `experiments.json` under `limits`.
- Errors dad can cause are `InvalidOperationException` with a plain message; the window shows it as is.
- Experiment jobs sit near the front-left corner of the table unless the experiment is about position: left edge 30 mm from the left, bottom edge 20 mm from the front of the bed in use.
- Job names: `E<n>S<m>` plus one short word, e.g. `E7S2AirOff`. Experiment 21 uses long names on purpose.
- The `.github/` folder is not edited (Chris does CI changes himself).
- Commits: message in Chris's style, no Co-Authored-By trailer. Do not push.
- Mac build: `dotnet` needs the sandbox off; build the window with `-p:EnableWindowsTargeting=true`; temp files in `$TMPDIR`.

## Review Focus

1. **`experiments.json` missing, empty, with comments, or not valid JSON.** Missing means defaults, silently. Comments and trailing commas are allowed (as in `pattern.json`). Invalid JSON gives one plain message in the window and every experiment uses its defaults. Tests in Task 3.
2. **An override that makes a job too big for the table or for 16 settings** (a long `powers` list, a large size). The window shows a plain message for that step and stays usable; it never crashes. Tests in Task 3 (validation) and Task 7 (catalog-wide: an oversized override gives `InvalidOperationException`, not another exception).
3. **Settings that cannot reach the laser** (placeholder queue `PS-XXXXXX-P1`). Send is disabled and the status says "Not ready to send. ... Click Settings." the same as the main window. Test on the shared send runner's readiness check in Task 9.
4. **Stamp fields: empty text, text too big for the oval area, or a font that is not installed.** Empty text is refused with a message. Text too big is refused with a message saying how big it may be. A missing font falls back to the Windows default font and says so. Tests in Task 16 for the library parts (size check); the window parts are listed in Task 16's manual check.
5. **An override DPI other than the six the laser has, or a speed of 0.** Refused with a plain message naming the allowed values. Tests in Task 3.

---

## Stage 1: the window, the override file, experiments 1 to 12

### Task 1: Air per pen, and `JobOptions`

**Files:**
- Create: `src/MercuryLaser/Machine/JobOptions.cs`
- Modify: `src/MercuryLaser/Machine/JobWriter.cs` (constructor, `WriteHeader`)
- Modify: `src/MercuryLaser/Conversion/PenWork.cs` (add `AirWhileEngraving`)
- Modify: `src/MercuryLaser/Conversion/JobBuilder.cs` (`Build`: new optional `options` parameter, air mask from pens)
- Modify: `tests/MercuryLaser.Tests/Support/JobDecoder.cs`, `DecodedJob.cs` (record `RS` value)
- Modify: `docs/job-format.md` (section 3: `RS` meaning from code)
- Test: `tests/MercuryLaser.Tests/Machine/JobOptionsTests.cs`, `tests/MercuryLaser.Tests/Conversion/JobBuilderTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record JobOptions { public int AirMask { get; init; } = 65535; public static readonly JobOptions Default = new(); }` (later tasks add more properties, each defaulting to today's behavior)
  - `public JobWriter(int dpi, string name, IReadOnlyList<PenSetting> pens, JobOptions? options = null)`
  - `PenWork.AirWhileEngraving { get; init; } = true`
  - `JobBuilder.Build(..., DisplayUnits? units = null, JobOptions? options = null)`: if any pen has `AirWhileEngraving == false`, the mask is 65535 with that pen's bit (`1 << (pen - 1)`) cleared; pens past the job's last pen keep their bits. `options.AirMask` is ignored when computed this way; when all pens have air on, `options.AirMask` is used as given.
  - `DecodedJob.AirMask { get; set; }` (int, from `RS`)

- [ ] **Step 1: Write the failing tests**

```csharp
// JobOptionsTests
[Fact] public void Default_options_write_RS65535()      // decode JobWriter output with no options: AirMask == 65535
[Fact] public void Air_mask_is_written_as_given()       // new JobOptions { AirMask = 1 } -> decoded.AirMask == 1; also 0
// JobBuilderTests
[Fact] public void A_pen_without_air_clears_its_bit()   // pens 1,2; pen 2 AirWhileEngraving=false -> AirMask == 65535 & ~2
[Fact] public void All_pens_with_air_give_65535()
```

- [ ] **Step 2: Run them, expect failure**

Run: `dotnet test tests/MercuryLaser.Tests --filter "FullyQualifiedName~JobOptionsTests|FullyQualifiedName~JobBuilderTests"`
Expected: build errors (`JobOptions` not defined).

- [ ] **Step 3: Implement** the interfaces above. `WriteHeader` writes `RS{options.AirMask};`. Decoder: `case "RS"` parses the number into `AirMask`.

- [ ] **Step 4: Run the whole suite**

Run: `dotnet test tests/MercuryLaser.Tests`
Expected: all pass, `CapturedJobTests` included.

- [ ] **Step 5: Update `docs/job-format.md` section 3**: `RS` is the sum of `2^(pen-1)` over pens with "air while engraving" on [code, from the driver's header writer at 0x410c5f]; whether the laser obeys it is open until experiment 7. Add `RS` to the "What differs on purpose" table: ours now follows `PenWork.AirWhileEngraving`, default all on.

- [ ] **Step 6: Commit** `Job writer: air per pen (RS mask), behind JobOptions`

### Task 2: Experiment types and the text rules

**Files:**
- Create in `src/MercuryLaser/Experiments/`: `Experiment.cs`, `ExperimentStep.cs`, `ExperimentGroup.cs`, `ExperimentParameter.cs`, `ParameterUnit.cs`, `ExperimentValues.cs`, `ExperimentContext.cs`, `ExperimentLimits.cs`, `ExperimentLayout.cs`, `ExperimentCatalog.cs`, `DadText.cs`
- Test: `tests/MercuryLaser.Tests/Experiments/ExperimentTypesTests.cs`

**Interfaces:**
- Produces:
  - `public enum ExperimentGroup { Everyday, MeasuringTheMachine, FillSettings, OnlyWhenChrisAsks, Stamps }` with heading text from `public static string Heading(this ExperimentGroup group)` in `ExperimentGroupText.cs` ("Everyday", "Measuring the machine", "Fill settings", "Only when Chris asks", "Stamps").
  - `public enum ParameterUnit { Power, Speed, Millimetres, Dpi, Count, Degrees }`
  - `public sealed record ExperimentParameter(string Name, string Meaning, ParameterUnit Unit, IReadOnlyList<double> Default, double Min, double Max, int MinCount = 1, int MaxCount = 1)`; every value is a list (a single number is a list of one). `MinCount == MaxCount` means an exact count (e.g. three DPIs for three steps).
  - `public sealed record ExperimentLimits(double MaxPower = 100, double MaxSpeed = 90)`
  - `public sealed class ExperimentValues` with `double One(string name)`, `IReadOnlyList<double> List(string name)`, `bool IsOverridden(string name)`, `string Describe()` (e.g. `power 40, speeds 50 / 20 (changed by Chris)`), and `public static ExperimentValues Defaults(Experiment experiment)`.
  - `public sealed record ExperimentContext(LaserSettings Settings, ExperimentValues Values, StampInput? Stamp = null)` (`StampInput` is defined in Task 16; until then declare it now as `public sealed record StampInput(MonoBitmap Standing, double AngleDegrees, double DepthMm, bool Mirror);` in `StampInput.cs`).
  - `public sealed record ExperimentStep(string Title, string Material, IReadOnlyList<string> SetUp, IReadOnlyList<string> WatchFor, Func<ExperimentContext, LaserJob>? Build, IReadOnlyList<string>? IfSomethingGoesWrong = null, string ForChris = "")`. `Build == null` means nothing is sent.
  - `public sealed record Experiment(int Number, ExperimentGroup Group, string Title, string ForChris, bool OnlyWhenChrisAsks, IReadOnlyList<ExperimentParameter> Parameters, IReadOnlyList<ExperimentStep> Steps)` with `public string JobName(int step, string word) => $"E{Number}S{step}{word}"`.
  - `public static class ExperimentLayout` with `public static Point2 FrontLeftMm(LaserSettings settings, double widthMm, double heightMm)` returning the top-left corner in mm (left 30, bottom edge 20 mm from the front of `Math.Min(settings.WorkspaceHeightMm, MercuryMachine.TableYmm)`), and `public static double Px(LaserSettings settings, double mm) => mm * settings.Dpi / 25.4`.
  - `public static class DadText` with `public static IReadOnlyList<string> BannedWords` (the list in Global Constraints) and `public static IEnumerable<string> Problems(Experiment experiment)` (each banned word found in dad's text, by experiment and step; empty `Material`, `SetUp` or `WatchFor` on a step that sends).
  - `public static class ExperimentCatalog` with `public static IReadOnlyList<Experiment> All` and `public static Experiment Get(int number)` (throws `InvalidOperationException("There is no experiment {n}. They are numbered 1 to {max}.")`). Starts empty; Tasks 4 to 6, 12, 14, 15, 16 fill it.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Job_names_are_E_number_S_step_word()          // JobName(2, "AirOff") == "E7S2AirOff" for Number 7
[Fact] public void Front_left_puts_the_bottom_edge_20_mm_from_the_front()
    // default settings, 100 x 50 mm -> (30, 410 - 20 - 50)
[Fact] public void Values_report_defaults_and_overrides()        // One, List, IsOverridden, Describe on a hand-made experiment
[Fact] public void Dad_text_flags_banned_words()                  // a step whose SetUp says "pen 3" -> one problem naming "pen"
[Fact] public void Dad_text_flags_a_sending_step_with_no_watch_for()
[Fact] public void Unknown_experiment_number_gives_a_plain_message()
```

- [ ] **Step 2: Run, expect failure** (`dotnet test tests/MercuryLaser.Tests --filter "FullyQualifiedName~ExperimentTypesTests"`: build errors).
- [ ] **Step 3: Implement** the interfaces. `DadText` matches whole words, case-insensitive.
- [ ] **Step 4: Run, expect pass.**
- [ ] **Step 5: Commit** `Experiments: types, layout and the rules for dad's text`

### Task 3: `experiments.json` overrides and limits

**Files:**
- Create: `src/MercuryLaser/Experiments/ExperimentOverrides.cs`
- Test: `tests/MercuryLaser.Tests/Experiments/ExperimentOverridesTests.cs`

**Interfaces:**
- Consumes: Task 2 types.
- Produces:
  - `public sealed class ExperimentOverrides` with `public const string FileName = "experiments.json"`, `public ExperimentLimits Limits`, `public IReadOnlyList<string> Problems`, `public ExperimentValues ValuesFor(Experiment experiment)`.
  - `public static ExperimentOverrides Load(string? path)`: no path means look for `experiments.json` the way `LaserSettings.Load` looks for `pattern.json` (current folder, then beside the program); missing file gives no overrides and no problems.
  - `public static ExperimentOverrides Parse(string json, IReadOnlyList<Experiment> catalog)`: comments and trailing commas allowed. Never throws for bad content: every problem becomes a line in `Problems` and the affected experiment keeps its defaults (all of its overrides are dropped, not just the bad one).

File shape (from the spec):

```json
{ "limits": { "maxPower": 100, "maxSpeed": 90 },
  "9": { "speeds": [2, 1.5, 1, 0.8], "power": 100 } }
```

A single number may be written bare (`"power": 100`) or as a list.

Checks, each with its own plain message naming the experiment and the name: unknown experiment number; unknown parameter name; not a number or list of numbers; outside the parameter's `Min`/`Max`; `Power` above `Limits.MaxPower`; `Speed` above `Limits.MaxSpeed` or below 0.1; `Dpi` not one of `MercuryMachine.DpiChoices`; a list with fewer than `MinCount` or more than `MaxCount` values ("Experiment 8 needs exactly 3 values for dpis."); invalid JSON (one problem: "experiments.json could not be read: ... Every experiment uses its own numbers.").

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void No_file_means_defaults_and_no_problems()
[Fact] public void Comments_and_trailing_commas_are_allowed()
[Fact] public void A_valid_override_changes_the_value_and_is_marked()
[Fact] public void A_bare_number_counts_as_a_list_of_one()
[Fact] public void Speed_above_the_limit_is_refused_and_the_experiment_keeps_its_defaults()   // speed 95, default limits
[Fact] public void Raising_the_speed_limit_allows_it()                                          // limits.maxSpeed 100, speed 95
[Fact] public void A_dpi_the_laser_lacks_is_refused_naming_the_six()                            // 400
[Fact] public void Speed_zero_is_refused()
[Fact] public void A_list_of_the_wrong_length_is_refused()
[Fact] public void Unknown_experiment_and_unknown_name_are_each_reported()
[Fact] public void Invalid_json_gives_one_problem_and_defaults_everywhere()
```

Use a hand-made two-experiment catalog in the test so it does not depend on Tasks 4 to 6.

- [ ] **Step 2: Run, expect failure.**
- [ ] **Step 3: Implement** with `System.Text.Json` `JsonDocument` (options as in `LaserSettings.Parse`).
- [ ] **Step 4: Run, expect pass.**
- [ ] **Step 5: Commit** `Experiments: experiments.json overrides and limits`

### Task 4: Experiments 1 to 3 (Everyday)

**Files:**
- Create: `src/MercuryLaser/Experiments/Catalog/MaterialSettingsExperiment.cs` (1), `FaintestMarkExperiment.cs` (2), `ShowWhereExperiment.cs` (3), one static class each with `public static Experiment Create()`
- Modify: `src/MercuryLaser/Experiments/ExperimentCatalog.cs` (add them)
- Modify: `src/MercuryLaser/Calibration/TestPattern.cs` only if needed to build from explicit grids instead of `LaserSettings` (add an overload `Build(LaserSettings settings, GridSpec fill, GridSpec outline, CutoutSpec cutout, Point2 originMm, string name)`; the existing `Build(LaserSettings)` calls it with today's values, so `TestPatternTests` stay green)
- Test: `tests/MercuryLaser.Tests/Experiments/EverydayExperimentsTests.cs`

**Interfaces:**
- Consumes: Task 2 types; `TestPattern`; `JobBuilder.Build`.
- Produces: catalog entries 1, 2, 3.

Content (numbers are parameters with these defaults):
- **1 Find settings for a new material.** Parameters `fillPowers` [20, 40, 60], `fillSpeeds` [50, 30], `outlinePowers` [10, 20, 40], `outlineSpeeds` [5, 15], `borderPower` [100], `borderSpeed` [2]. Fill squares + outline squares + 1 border, at most 16 settings in total: an override that exceeds this gives `InvalidOperationException("That makes {n} squares, and the laser holds 16 settings in one job, one of them for the border. Use fewer powers or speeds.")` from the build. Placed front-left. One step.
- **2 The faintest mark.** Parameters `powers` [1..15], `speed` [50]. 15 fill squares 10 mm, in one row, label by position (square 1 = left). Steps: cardboard, then wood (two steps, same job, different `Material`).
- **3 Show me where it will go.** Parameters `power` [0], `speed` [30], `widthMm` [100], `heightMm` [60]. One pen at power 0 tracing a rectangle (line work only). Step 1 text: "If the faintest-mark test (experiment 2) left no mark at the lowest square, put this straight on your material. If it did mark, use a sheet of paper first." Step 2: on the material.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Experiment_1_has_fill_and_outline_squares_and_a_border()     // decode: rows on pens 1..6, cuts on 7..12, border pen 13
[Fact] public void Experiment_1_refuses_more_than_16_settings()                   // override fillPowers to 10 values -> InvalidOperationException
[Fact] public void Experiment_2_is_15_fill_squares_powers_1_to_15()              // decoded.Pens[0..14] power 1..15
[Fact] public void Experiment_3_is_line_work_at_power_0_only()                    // no rows; one pen; Pens[0].PowerPercent == 0
```

- [ ] **Step 2: Run, expect failure.**
- [ ] **Step 3: Implement.** Build jobs through `JobBuilder.Build` with `PenWork` (fills as `FillRegion` rectangles, outlines as closed point lists, in page pixels via `ExperimentLayout.Px`), so the picture comes with the job.
- [ ] **Step 4: Run, expect pass.**
- [ ] **Step 5: Commit** `Experiments 1 to 3: material settings, faintest mark, show where`

### Task 5: Experiments 4 to 7

**Files:**
- Create in `src/MercuryLaser/Experiments/Catalog/`: `OutlinePowerExperiment.cs` (4), `MeasuringSheetExperiment.cs` (5), `PassesExperiment.cs` (6), `AirExperiment.cs` (7)
- Modify: `ExperimentCatalog.cs`
- Test: `tests/MercuryLaser.Tests/Experiments/MeasuringExperimentsTests.cs`

**Interfaces:** Consumes Task 1 (`PenWork.AirWhileEngraving`, `JobOptions.AirMask`) and Task 2.

Content:
- **4 Does each outline get its own power?** `powers` [10, 25, 40, 55, 70], `speed` [10], `squareMm` [20]. Step 1: outlines only (no fill). Step 2: the same outlines after a 5 mm fill mark on an extra pen (power 30, speed 50). `ForChris` names both unknowns (line-only start sequence; per-pen line power).
- **5 Measuring sheet.** `power` [30], `speed` [10]. One job: crosses (two 10 mm lines) centered 10 mm in from each corner of `MercuryMachine.TableXmm` x `TableYmm` (not the Settings size); a 500 mm line along the front-left strip with 5 mm ticks every 100 mm; a 100 mm circle (polygon of 360 points) and a 100 mm square. Steps 2 to 5 send nothing: measure crosses from the left and front edges; ticks with a tape; the circle across and down; the square's diagonals (expected 141.4 mm each). If the Settings bed is smaller than the table, the build refuses with the `JobBuilder` message, and the step's `IfSomethingGoesWrong` says to tell Chris.
- **6 Passes.** `power` [30], `speed` [50], `passes` [1, 2, 3]. Three 20 mm fill squares.
- **7 Air.** `power` [30], `speed` [50]. Step 1 no send (compressor on and up to pressure; find the gauge or a hand on the compressor). Step 2: three fill squares, `AirMask = 0`. Step 3: the same, `65535`. Step 4: two squares on pens 1 and 2, pen 2 `AirWhileEngraving = false` (mask `65535 & ~2`; the spec's `RS1` single-pen example becomes "pen 1 on, pen 2 off" because unused pens keep their bits). Step 5: cardboard, power 15, speed 10: an outline with mask 0, then a separate job with 65535; `WatchFor` says both should look the same; setup says skip if steps 2 and 3 looked the same. Watch-for lines per the spec (gauge needle, compressor kicking on, smoke sideways, brown stain).

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Experiment_4_step_1_has_no_fill_and_step_2_fills_first()     // step1: Rows empty, no "ESC%A"; step2: first row before first cut
[Fact] public void Experiment_4_lines_rise_in_power_left_to_right()
[Fact] public void Experiment_5_crosses_sit_10_mm_in_from_the_table_corners()   // cross centers in machine px at 500 DPI
[Fact] public void Experiment_5_measuring_steps_send_nothing()
[Fact] public void Experiment_6_repeats_rows_for_passes()                        // square 3 has 3x the rows of square 1
[Theory][InlineData(2, 0)][InlineData(3, 65535)][InlineData(4, 65533)]
public void Experiment_7_air_masks(int step, int mask)
[Fact] public void Experiment_7_step_1_sends_nothing()
```

- [ ] **Step 2: Run, expect failure.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run, expect pass.**
- [ ] **Step 5: Commit** `Experiments 4 to 7: outline power, measuring sheet, passes, air`

### Task 6: Experiments 8 to 12

**Files:**
- Create in `src/MercuryLaser/Experiments/Catalog/`: `ResolutionExperiment.cs` (8), `CuttingThroughExperiment.cs` (9), `CutWidthExperiment.cs` (10), `SameSpotTwiceExperiment.cs` (11), `CornersExperiment.cs` (12)
- Modify: `ExperimentCatalog.cs`
- Test: `tests/MercuryLaser.Tests/Experiments/MeasuringExperiments2Tests.cs`

Content:
- **8 How fine can it engrave?** `dpis` [250, 500, 1000], `power` [30], `speed` [50]. One step per DPI, each built with `settings.WithDpi(dpi)`: a 15 mm fill square and five pairs of 15 mm fill bars with gaps 0.4, 0.3, 0.2, 0.1, 0.05 mm. Watch for: the smallest gap still showing two lines; time each job. `dpis` has `MinCount = MaxCount = 3`, one per step.
- **9 Cutting through.** `speeds` [3, 2, 1.5, 1, 0.8], `power` [100], `squareMm` [25]. Outlined squares. Material 1/8 inch plywood.
- **10 How wide is the cut?** `power` [100], `speed` [1.5]. A 50 mm square piece cut from inside a 70 mm square (so the hole is the 50 mm outline's other side). Watch-for: measure the piece and the hole with calipers; the difference over two is the cut width.
- **11 Same spot twice.** `power` [20], `speed` [10]. A 30 mm square and a cross. Step 1 send; step 2 the same job again; its setup says: "The window will ask whether you meant to send the same job again. Click Yes."
- **12 Corners.** `power` [30], `speed` [10]. A five-point star 60 mm across as 10 points, and beside it the same star with every edge split into 1 mm pieces (pen 2). Step 1: panel power ramp off. Step 2: on. The setup line for the panel menu reads `"On the laser's panel: (Chris will tell you the menu steps)"` until Chris fills it in; put the text in one constant `CornersExperiment.PanelRampSteps` so it is one edit.

- [ ] **Step 1: Write the failing tests**

```csharp
[Theory][InlineData(1, 250)][InlineData(2, 500)][InlineData(3, 1000)]
public void Experiment_8_steps_run_at_their_dpi(int step, int dpi)   // decoded "ESC*t{dpi}R"
[Fact] public void Experiment_9_speeds_fall_left_to_right_at_full_power()
[Fact] public void Experiment_10_cuts_the_inner_square_before_the_outer()
[Fact] public void Experiment_11_both_steps_send_the_same_bytes()
[Fact] public void Experiment_12_second_star_has_many_short_lines()   // pen 2 segment count > 100, pen 1 == 10
```

- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement.** - [ ] **Step 4: Run, expect pass.**
- [ ] **Step 5: Commit** `Experiments 8 to 12: resolution, cutting through, cut width, same spot, corners`

### Task 7: Catalog-wide checks

**Files:**
- Test: `tests/MercuryLaser.Tests/Experiments/CatalogTests.cs`

Tests that run over `ExperimentCatalog.All` and so grow automatically as later tasks add experiments:

```csharp
[Fact] public void Numbers_run_1_to_n_without_gaps()
[Fact] public void Every_sending_step_builds_with_default_settings_and_values()
[Fact] public void Every_job_decodes()                                   // JobDecoder.Decode does not throw
[Fact] public void Every_job_stays_within_the_default_limits()          // every decoded pen: SpeedTenths <= 900, PowerPercent <= 100
[Fact] public void Every_job_uses_at_most_16_settings()                 // except experiment 20 (skip by number with a comment)
[Fact] public void Every_job_name_starts_with_E_number_S_step()         // except experiment 21
[Fact] public void Dad_text_has_no_problems()                           // DadText.Problems is empty for every experiment
[Fact] public void Every_parameter_default_is_within_its_own_range()
[Fact] public void Too_big_an_override_fails_with_a_plain_message()     // experiment 9 squareMm 500 -> InvalidOperationException
```

Jobs that need a `StampInput` (experiment 25) get `StampArtwork.Default` (Task 16) once it exists; until then the catalog has no 25.

- [ ] **Step 1: Write the tests.** - [ ] **Step 2: Run** (`--filter FullyQualifiedName~CatalogTests`), expect pass for 1 to 12; fix any experiment that fails, not the test.
- [ ] **Step 3: Commit** `Experiments: checks across the whole catalog`

### Task 8: `mercury experiment`

**Files:**
- Modify: `src/MercuryLaser.Cli/Program.cs` (usage text, `case "experiment"`)
- Test: `tests/MercuryLaser.Tests/Cli/ProgramTests.cs`

Behavior:
- `mercury experiment list [--config pattern.json]`: one line per experiment (`12. Corners  [Measuring the machine]`), then each parameter with its current value, marked if overridden, then any override problems.
- `mercury experiment <n> [<step>] [--config pattern.json] [-o file.prn]`: writes the step's job (default step: every sending step, one file each) as `E<n>S<m>.prn` in the current folder, prints the job report and `ForChris`. A step that sends nothing prints "Step m sends nothing." Never sends: `--send` with `experiment` prints "Experiments are sent from the Experiments window, not from here." and returns 2.
- `experiments.json` is read with `ExperimentOverrides.Load(null)`.
- Stamp (25): uses `StampArtwork.Default` (Task 16) since the command line has no fonts.

- [ ] **Step 1: Write the failing tests** (in a temp folder, as existing `ProgramTests` do): `Experiment_list_prints_every_experiment`, `Experiment_writes_one_prn_per_sending_step`, `Experiment_with_send_is_refused_and_sends_nothing` (exit code 2, no network), `Unknown_experiment_number_exits_1_with_the_plain_message`.
- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement.** - [ ] **Step 4: Run, expect pass.**
- [ ] **Step 5: Smoke:** `dotnet run --project src/MercuryLaser.Cli -- experiment 7` in `$TMPDIR`, then `python tools/render_job.py E7S2.prn E7S2.png` (file names as written). Expected summary line contains `bad 0`.
- [ ] **Step 6: Commit** `Command line: mercury experiment`

### Task 9: Shared send path

**Files:**
- Create: `src/LaserSend/JobSendRunner.cs`
- Modify: `src/LaserSend/MainForm.cs` (`SendAsync` uses it; behavior unchanged)
- Create: `src/MercuryLaser/Sending/SendReadiness.cs` (the testable part)
- Test: `tests/MercuryLaser.Tests/Sending/SendReadinessTests.cs`

**Interfaces:**
- Produces:
  - `public static class SendReadiness { public static string? NotReadyStatus(LaserSettings settings); }` returns `$"Not ready to send. {JobSender.WhyNotReady(settings)} Click Settings."` or null. The main window switches to it for its own status text (same words as today).
  - `internal sealed class JobSendRunner(SendLog sendLog, ActivityLog activity)` with `public async Task<bool> SendAsync(LaserSettings settings, LaserJob job, string logName, Action<string, MessageKind> showStatus)`: everything `MainForm.SendAsync` does from building the target string through the `finally` block, except enabling and disabling the main window's own buttons, which stays with each caller. Returns true when sent. `logName` replaces the file path in `SendLog.Record` and the activity line (`"Experiment 7, step 2"`).
  - Repeat-send question stays with the caller (main window: `SendConcerns.For(...)`; experiments window: `SendConcerns.For(null, false, logName, sendLog.SentJustNow(...))`).

- [ ] **Step 1: Write the failing tests:** `Placeholder_queue_is_not_ready_with_the_settings_hint`, `Configured_settings_are_ready`.
- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement**, then move the send body into `JobSendRunner` and call it from `MainForm.SendAsync`.
- [ ] **Step 4: Run tests and build the window:** `dotnet test tests/MercuryLaser.Tests` (all pass) and `dotnet build src/LaserSend -c Release -warnaserror -p:EnableWindowsTargeting=true` (0 warnings).
- [ ] **Step 5: Commit** `Laser Send: share the send path between windows`

### Task 10: The Experiments window

**Files:**
- Create: `src/LaserSend/ExperimentsForm.cs`
- Modify: `src/LaserSend/MainForm.cs` (an `Experiments...` button after `_settings` in the bar; opens the form modally; disabled while sending)

Layout and behavior from the spec's sketch: dropdown with group headings (headings not selectable; experiments with `OnlyWhenChrisAsks` show "(only when Chris asks)" after the title); big "EXPERIMENT n - STEP m OF k" line (`Theme.SendFont`); step title; "You need:"; "Set up" numbered; "Then click Send, and press Start on the laser."; "What you should see" numbered; "If something goes wrong" when present; a small "For Chris:" line with `ForChris` and `values.Describe()`; a `JobPictureView` on the right showing the step's `job.Picture` (hidden for no-send steps); Back / Send step m to laser / Next along the bottom, and a `MessageStrip` status line. Override problems show in a `MessageStrip` at the top (Warning). Build errors for a step show as the status (Error) with Send disabled. Send is disabled with `SendReadiness.NotReadyStatus` when not ready. The settings are `LaserSettings.Load(null)` plus `LocalState.ApplyTo`, as the main window does. Theme colors follow `Theme` and `OnSystemColorsChanged`.

The stamp fields are added in Task 16.

- [ ] **Step 1: Build:** `dotnet build src/LaserSend -c Release -warnaserror -p:EnableWindowsTargeting=true`. Expected: 0 warnings, 0 errors.
- [ ] **Step 2: Format:** `dotnet format lightburn-mercury.slnx --verify-no-changes -p:EnableWindowsTargeting=true`. Expected: no changes.
- [ ] **Step 3: Commit** `Laser Send: the Experiments window`

Not seen running until Chris runs it on Windows; say so in the docs (Task 17).

---

## Stage 2: fill settings, experiments 13 to 17

### Task 11: Row forms in `JobWriter`

**Files:**
- Modify: `src/MercuryLaser/Machine/JobOptions.cs`, `JobWriter.cs` (`EngraveBitmap`), `MercuryMachine.cs` (padding with a scale)
- Modify: `tests/MercuryLaser.Tests/Support/JobDecoder.cs`, `tools/render_job.py`
- Modify: `docs/job-format.md` (new section "Experimental forms", one row per option with its marker)
- Test: `tests/MercuryLaser.Tests/Machine/JobOptionsTests.cs`

**Interfaces:**
- Produces, added to `JobOptions` (defaults reproduce today):
  - `public bool OneDirection { get; init; }`: every row left to right; after each row's `PR<w>,0;` the return is the combined move `PR-<w>,<rowStep>;` (laser off). The decoder must accept `PR<negative>,<n>` straight after a row's move as a travel move, not a row move.
  - `public int RowStep { get; init; } = 1`: 1, 2 or 4. The bitmap's rows 0, step, 2*step... are sent; moves between them go down `step` rows. Anything else: `ArgumentException`.
  - `public bool BottomUp { get; init; }`: rows sent from the last to the first, moves `PR0,-n` between them. [guess]
  - `public double RunUpScale { get; init; } = 1.0`: padding bytes = `Math.Max(1, (int)Math.Round(MercuryMachine.RasterPadBytes(...) * scale))`. 0.25 to 1.0.
- The decoder keeps rejecting anything else (a row not followed by a horizontal `PR`).
- `render_job.py`: the same three move forms; summary still counts `bad`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Defaults_write_the_same_bytes_as_before()        // a fixed bitmap, options null vs Default: equal arrays
[Fact] public void One_direction_rows_all_run_left_to_right()      // every DecodedRow.LeftToRight
[Theory][InlineData(2)][InlineData(4)] public void Row_step_skips_rows(int step)   // decoded row Ys differ by step; burned count = rows/step
[Fact] public void Bottom_up_sends_the_last_row_first_and_the_picture_is_the_same()  // BurnedPixels equal to top-down
[Theory][InlineData(0.5)][InlineData(0.25)] public void Run_up_scale_shrinks_the_padding(double scale)
[Fact] public void Row_step_3_is_refused()
```

- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement** (writer, decoder, `render_job.py`).
- [ ] **Step 4: Run all tests**, expect pass including `CapturedJobTests`; render one job per option with `render_job.py`, each `bad 0`.
- [ ] **Step 5: Update `docs/job-format.md`.** - [ ] **Step 6: Commit** `Job writer: row forms for the fill experiments, behind JobOptions`

### Task 12: Experiments 13 to 17

**Files:**
- Create: `src/MercuryLaser/Geometry/Hatch.cs` with `public static List<List<Point2>> Lines(IReadOnlyList<Point2> square, double angleDegrees, double spacing)`: parallel lines at the angle, `spacing` apart, clipped to the convex polygon, alternating direction so the head zigzags.
- Create in `src/MercuryLaser/Experiments/Catalog/`: `RowDirectionExperiment.cs` (13), `AngledFillExperiment.cs` (14), `RunUpExperiment.cs` (15), `RowSpacingExperiment.cs` (16), `BottomUpExperiment.cs` (17)
- Test: `tests/MercuryLaser.Tests/Geometry/HatchTests.cs`, `tests/MercuryLaser.Tests/Experiments/FillSettingsExperimentsTests.cs`

**Interfaces:** Consumes Task 11 options. These experiments call `JobBuilder.Build(..., options: ...)`; 14 uses ordinary line work (`PenWork.Cuts`).

Content:
- **13** `speeds` [90, 70, 50], `power` [25]. Three 40 x 3 mm bars per direction; step 1 both ways (default), step 2 one way. Dad times each.
- **14** `power` [25], `speed` [50], `spacingMm` [0.1]. 20 mm squares: ordinary fill; lines at 0, 45, 90 degrees; cross-hatch (0 and 90). `ForChris` notes these are line work.
- **15** `speed` [90], `power` [25], `scales` [1, 0.75, 0.5, 0.25] (exactly 4). One square per job, since the option is per job, so four steps.
- **16** `power` [30], `speed` [50], `steps` [1, 2, 4] (exactly 3; each must be 1, 2 or 4, refused otherwise). Three steps, one job each.
- **17** `power` [30], `speed` [50]. Step 1 top-down, step 2 bottom-up, same 25 mm square with an "L" shaped notch so a mirror would show.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Hatch_at_0_degrees_is_horizontal_lines_spacing_apart()
[Fact] public void Hatch_at_45_degrees_stays_inside_the_square()
[Fact] public void Experiment_13_step_2_rows_all_run_left_to_right()
[Fact] public void Experiment_14_angled_squares_are_line_work_only()
[Fact] public void Experiment_15_has_four_steps_with_shrinking_padding()
[Fact] public void Experiment_16_step_3_sends_a_quarter_of_the_rows()
[Fact] public void Experiment_17_both_steps_burn_the_same_pixels()
```

- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement.** - [ ] **Step 4: Run all tests**, expect pass (Task 7's catalog tests now cover 13 to 17).
- [ ] **Step 5: Commit** `Experiments 13 to 17: fill direction, angle, run-up, row spacing, bottom-up`

---

## Stage 3: only when Chris asks, experiments 18 to 24

### Task 13: Probe forms in `JobWriter`

**Files:**
- Create: `src/MercuryLaser/Machine/ShapeProbe.cs`: `public enum ShapeProbe { Circle, ArcAbsolute, ArcRelative, RectangleAbsolute, RectangleRelative, Wedge, BezierAbsolute, BezierRelative }`
- Modify: `JobOptions.cs`, `JobWriter.cs`, `JobDecoder.cs`, `DecodedJob.cs`, `tools/render_job.py`, `docs/job-format.md`
- Test: `tests/MercuryLaser.Tests/Machine/JobProbeTests.cs`

**Interfaces:**
- `JobOptions.RelativeStart { get; init; }` (bool): only for line-only jobs; the start is `PU;PR<x>,<y>;SP<pen>;ESC%E;SP<pen>;PR;` with x, y relative to the head and no machine X offset; `Finish` must then be called with `parkAtPageX: null` (otherwise `InvalidOperationException`); a relative-start job with fill work throws `InvalidOperationException`.
- `JobOptions.ExtraHeaderPens` (`IReadOnlyList<PenSetting>`, default empty): pairs written after the 16, for the 17th-pen test. `JobWriter` accepts `SP17` only when one extra pen exists.
- `public void RedefinePens(IReadOnlyList<PenSetting> pairs)` on `JobWriter`: writes `PU;` then the `VS;FS;` pairs, in the line part of the job only. One pair or 16.
- `public void Probe(ShapeProbe probe, int pen, PixelPoint at, int sizePx)`: moves there (`PR;PU`), selects the pen, writes exactly one of: `PD;CI<r>;`, `PD;AA<cx>,<cy>,90;`, `PD;AR<r>,0,90;`, `EA<x>,<y>;`, `ER<w>,<h>;`, `PD;EW<r>,0,90;`, `PD;BZ...;` / `PD;BR...;` (a quarter circle as one cubic, control points from the standard 0.5523 constant), then `PU;`. After a probe the head position is unknown to us, so the writer moves back with an absolute `PA` to `at` before the next command. [guess, every form]
- Decoder: knows `CI`, `AA`, `AR`, `EA`, `ER`, `EW`, `BZ`, `BR` as probes (recorded in `DecodedJob.Probes` as text), `VS`/`FS` after the header (recorded in `DecodedJob.Redefinitions`), more than 16 header pairs, and a first move of `PR` after `PU`. `render_job.py` draws probes as a marker and lists them under "experimental" in the summary, not as `bad`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Relative_start_begins_with_a_relative_move_and_has_no_park()
[Fact] public void Relative_start_with_fill_work_is_refused()
[Fact] public void Relative_start_with_a_park_is_refused()
[Fact] public void Seventeen_header_pairs_decode_and_SP17_is_allowed()
[Theory][InlineData(1)][InlineData(16)] public void Redefining_pens_mid_job_writes_that_many_pairs(int count)
[Theory][MemberData(nameof(AllProbes))] public void Every_probe_decodes_as_a_probe(ShapeProbe probe)
[Fact] public void A_probe_is_followed_by_an_absolute_move_back()
```

- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement.** - [ ] **Step 4: Run all tests**, expect pass.
- [ ] **Step 5: `docs/job-format.md`**: add each form to "Experimental forms", marked [code] (relative start) or [guess] (the rest), all [not run].
- [ ] **Step 6: Commit** `Job writer: probe forms for the only-when-Chris-asks experiments`

### Task 14: Experiments 18 to 22 and 24

**Files:**
- Create in `src/MercuryLaser/Experiments/Catalog/`: `RelativeStartExperiment.cs` (18), `PenChangeExperiment.cs` (19), `SeventeenthPenExperiment.cs` (20), `MemoryExperiment.cs` (21), `ShapesExperiment.cs` (22), `LargeJobExperiment.cs` (24)
- Test: `tests/MercuryLaser.Tests/Experiments/ChrisAsksExperimentsTests.cs`

These experiments build with `JobWriter` directly and make their own `JobPicture` (outlines in mm on the table; for 18 the picture shows the square 30 mm in from the home corner with the caption in `ForChris` that it really lands relative to the head). All have `OnlyWhenChrisAsks = true`; each first step's setup starts with "Only do this when Chris asks you to."

Content:
- **18** `power` [20], `speed` [10]. Line-only, relative start, 20 mm square 30 mm right and 30 mm in front of the head, no park. Setup: pencil cross at least 60 mm in from every edge; move the head with the panel arrows until the red dot is on the cross. Catalog test exception: checked for size (fits in 60 x 60 mm from the start) instead of the table.
- **19** `lowPower` [10], `highPower` [90], `speed` [10]. Step 1: square A on pen 1 (low), one pair redefining pen 1 high, square B on pen 1. Step 2: square A, a block of 16 with pen 2 high, square C on pen 2.
- **20** `lowPower` [10], `highPower` [90], `speed` [10]. 16 pens low plus a 17th high; square on pen 17, then on pen 1. Catalog test exception for the 16-setting check.
- **21** `power` [10], `speed` [20]. Step 1: a small square job named `E21S1ABCDEFGHIJKLMNOPQRSTUVWXYZ`. Step 2: a small cross job named `E21S2 Mixed Case Name`. Setup: send both without pressing Start. Steps 3 and 4 send nothing: what the panel lists and shows; run each from the panel, the square twice. Catalog test exception for the name check.
- **22** `power` [15], `speed` [10], `sizeMm` [20]. One step per `ShapeProbe` value (8 steps): a 20 mm control square, the probe, and the same shape as short lines beside it. `IfSomethingGoesWrong`: "If the panel shows an error or the head stops, switch the laser off and on, tell Chris, then go to the next step."
- **24** `widthMm` [100], `heightMm` [400], `dpi` [1000]. Power 0 (`FS0`), speed 90. A bitmap of alternating `0xAA` / `0x55` bytes so nothing compresses; at the defaults the job is about 20 MB. Build lazily (only when the step is shown or sent). The catalog test overrides `heightMm` to 10 to keep the suite fast; a separate test checks the default size estimate is over 16 MB without building the job.

- [ ] **Step 1: Write the failing tests**, one per experiment, asserting the decoded feature (relative first move; redefinition counts; 17 pairs; job names; probe kinds in order with the control square first; `FS0` and byte pattern on a small override).
- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement.** - [ ] **Step 4: Run all tests**, expect pass.
- [ ] **Step 5: Commit** `Experiments 18 to 22 and 24: head start, pen changes, 17th pen, memory, shapes, large job`

### Task 15: 3D rows and experiment 23

**Files:**
- Create: `src/MercuryLaser/Geometry/GrayBitmap.cs` (`public sealed class GrayBitmap(int width, int height)` with `byte this[int x, int y]` get/set and `ReadOnlySpan<byte> Row(int y)`)
- Modify: `JobWriter.cs` (`public void EngraveGray(int pen, int left, int top, GrayBitmap bitmap)`), `JobDecoder.cs`, `tools/render_job.py`, `docs/job-format.md`
- Create: `src/MercuryLaser/Experiments/Catalog/GrayRampExperiment.cs` (23)
- Test: `tests/MercuryLaser.Tests/Machine/GrayRowTests.cs`, add to `ChrisAsksExperimentsTests.cs`

**Interfaces:**
- `EngraveGray`: like `EngraveBitmap`, but the raster start writes `ESC%D;` instead of `ESC%A;`, each row is one byte per pixel run-length coded with the same `ESC*b<n>W` framing (length = pixel count, padding in pixels = padding bytes x 8, no multiple-of-8 rule), and the move after a row is the pixel count. A job may not mix `EngraveBitmap` and `EngraveGray` (`InvalidOperationException`). All [guess] per the notes' open points.
- Gray levels: `public static byte GrayLevel(int step, int penPower)` in `MercuryMachine`: `ShoulderTable[step] * ((penPower * 199 + 50) / 100) / 100` with `ShoulderTable = [0, 6, 13, 19, 26, 33, 39, 46, 53, 59, 66, 73, 79, 86, 93, 100]`.
- Decoder: after `ESC%D` rows are gray (`DecodedRow` gets `bool Gray`); `render_job.py` draws gray rows in gray.
- **23** `power` [50], `speed` [20]. Ten 5 x 20 mm bands at byte levels 0, 11, 22, ... 99 (or `GrayLevel` steps 0, 2, 3, ... 15 for pen FS50, builder's choice, recorded in `ForChris`). `OnlyWhenChrisAsks`; setup's first line says to wait for Chris's capture from the old PC.

- [ ] **Step 1: Write the failing tests:** `Gray_rows_start_with_ESC_percent_D`, `Gray_rows_decode_to_the_same_levels`, `Mixing_gray_and_black_and_white_is_refused`, `Gray_level_at_FS50_tops_out_at_100`, `Experiment_23_has_ten_rising_bands`.
- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement.** - [ ] **Step 4: Run all tests**; render experiment 23 with `render_job.py`, `bad 0`.
- [ ] **Step 5: Commit** `Job writer: 3D mode gray rows (guessed form); experiment 23`

---

## Stage 4: the stamp test

### Task 16: Experiment 25 and its window fields

**Files:**
- Create: `src/MercuryLaser/Experiments/StampArtwork.cs` (`public static MonoBitmap Default(int dpi)`: a block letter "T" drawn from rectangles inside an oval ring, about 60 x 40 mm, for the CLI and tests), `src/MercuryLaser/Experiments/StampShoulder.cs`
- Create: `src/MercuryLaser/Experiments/Catalog/StampExperiment.cs` (25)
- Create: `src/LaserSend/StampFields.cs` (the panel of fields) and `src/LaserSend/StampDrawing.cs` (text and oval with `System.Drawing` into a `MonoBitmap`)
- Modify: `src/LaserSend/ExperimentsForm.cs` (show `StampFields` for experiment 25)
- Test: `tests/MercuryLaser.Tests/Experiments/StampTests.cs`

**Interfaces:**
- `StampInput` (from Task 2): `Standing` is the black and white picture at the job DPI where set pixels stand (text and oval ring); `AngleDegrees`, `DepthMm`, `Mirror`.
- `public static class StampShoulder { public static GrayBitmap Burn(MonoBitmap standing, double angleDegrees, double depthMm, int dpi, int penPower); public static int WidthPx(double angleDegrees, double depthMm, int dpi); }`: for each background pixel, its distance to the nearest standing pixel (a two-pass chamfer distance transform is enough); within `WidthPx` the step rises from 0 to 15 linearly with distance; beyond, step 15; standing pixels step 0. Level from `MercuryMachine.GrayLevel`. `WidthPx = round(depthMm / tan(angle) * dpi / 25.4)`, at least 1. Mirror flips left to right before burning.
- **25** `power` [50], `speed` [20], `marginMm` [5], `ringMm` [3]. Step 1: plain fill of the background (`EngraveBitmap` of the inverted picture), no slope. Step 2: `EngraveGray` of `StampShoulder.Burn(...)`, with the experiment 23 warning in setup. Both refuse a picture bigger than 200 x 150 mm with `InvalidOperationException("The stamp would be {w} x {h} mm. Make the text shorter or smaller; it may be up to 200 x 150 mm.")`. Empty text is refused by the window before building: "Type the text for the stamp."
- Window fields (`StampFields`): Text (TextBox, default "TEST"), Font (ComboBox of `FontFamily.Families` names, default `SystemFonts.DefaultFont`), Angle (ComboBox 30, 45, 60; default 45), Depth (ComboBox 0.5, 1, 1.5, 2 mm; default 1), "Mirror for a stamp" (CheckBox, off). Changing any field rebuilds the step's job and picture. `StampDrawing.Draw(string text, string fontName, int dpi, double marginMm, double ringMm) -> MonoBitmap`: text sized to 15 mm cap height, oval = ellipse `marginMm` outside the text bounds, ring `ringMm` wide. A font name not installed falls back to the default font and the status says "That font is not on this PC, so the standard one is used."

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Shoulder_width_at_45_degrees_and_1_mm_is_1_mm_of_pixels()     // 500 DPI -> 20 px
[Fact] public void Standing_pixels_are_not_burned()
[Fact] public void Burn_rises_across_the_shoulder_and_is_full_beyond_it()
[Fact] public void Mirror_flips_left_to_right()
[Fact] public void Step_1_fills_the_background_in_black_and_white()
[Fact] public void Step_2_is_gray_rows()
[Fact] public void A_stamp_over_200_by_150_mm_is_refused_with_its_size()
```

- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement** library parts, then window parts.
- [ ] **Step 4: Run all tests; build the window** (`-warnaserror -p:EnableWindowsTargeting=true`, 0 warnings); `dotnet format --verify-no-changes`.
- [ ] **Step 5: Manual check list for Chris on Windows** (goes into `docs/testing.md` in Task 17): empty text refused; long text refused with its size; missing font falls back with the note; mirror tick flips the picture; changing angle or depth changes the picture.
- [ ] **Step 6: Commit** `Experiment 25: stamp test with text, font, angle and depth`

---

### Task 17: Docs and the full gate

**Files:**
- Modify: `docs/decisions.md` (D62; D59 to D61 went to main, and the picture-engraving work on `worktree-bitmap-engraving-handoff` takes a later decision number. Check the number is still free when this lands: the Experiments window, approach A with overrides, the 90% speed limit, dad's text rules)
- Modify: `docs/testing.md` (section "Experiments": a table of experiment number, what it answers, which status row it will update; the window row: compiled, not seen running; Task 16's manual list)
- Modify: `docs/architecture.md` (new types: `Experiments/`, `JobOptions`, `ShapeProbe`, `GrayBitmap`, `Hatch`, `SendReadiness`, `JobSendRunner`, `ExperimentsForm`, `StampFields`, `StampDrawing`)
- Modify: `docs/setup.md` (dad: "When Chris asks you to run an experiment"; Chris: where `experiments.json` goes, with the example from the spec)
- Modify: `docs/job-format.md` (check every experimental form from Tasks 11, 13, 15 is listed with its marker)
- Modify: `CLAUDE.md` "Current state" paragraph and `docs/README.md` test count

- [ ] **Step 1: Write the docs.**
- [ ] **Step 2: Full gate:**
  - `dotnet format lightburn-mercury.slnx --verify-no-changes -p:EnableWindowsTargeting=true`: no changes
  - `dotnet build lightburn-mercury.slnx -c Release -warnaserror -p:EnableWindowsTargeting=true`: 0 warnings
  - `dotnet test tests/MercuryLaser.Tests`: all pass; note the count
  - In `$TMPDIR`: `mercury make`, `mercury convert lightburnTestFiles/SimpleShaleTestFile.lbrn2`, and `mercury experiment <n>` for every n; `python tools/render_job.py` on every `.prn`: every summary `bad 0`
- [ ] **Step 3: Commit** `Docs: the experiments window`

---

## Stage 5: pictures (Chris, 2026-12-17: at the end of this build)

### Task 18: Picture experiments

**Precondition:** the picture-engraving work (branch `worktree-bitmap-engraving-handoff`: `Imaging/GrayImage`, `Imaging/PngDecoder`, `Imaging/ImageRasterizer`, `DitherMethod`, `Conversion/PlacedImage`, `PenWork.Images`) is merged into `main`. If it is not, stop before this task and report; do not copy code from that branch.

**Files:**
- Merge `main` into this branch (`git merge main`), resolving conflicts in favor of both sides' intent.
- Create: `src/MercuryLaser/Experiments/Catalog/PictureDotsExperiment.cs` (26)
- Modify: `ResolutionExperiment.cs` (8), `RowDirectionExperiment.cs` (13)
- Test: `tests/MercuryLaser.Tests/Experiments/PictureExperimentsTests.cs`

Content (from `docs/superpowers/notes/2026-12-17-picture-engraving-for-experiments.md`):
- **26 A picture as dots.** Group `FillSettings`. `power` [40], `speed` [50]. A gray ramp (10 steps, white to black) plus a simple face made in code, about 40 x 30 mm, four times side by side, one pen each, dithered Stucki, Jarvis, Atkinson, Ordered, at 250 DPI. Step 2: `method` parameter (default Stucki; 0 to 3 index into those four) at 500 DPI.
- **8** gains a 50 x 10 mm Stucki ramp (10 steps) in each DPI job. Watch for: the first step that looks fully dark.
- **13** gains a 15 x 15 mm mid-gray (128) Stucki patch beside the bars in both steps. Watch for: faint double image or vertical streaks in the both-ways patch.

- [ ] **Step 1: Write the failing tests:** `Experiment_26_has_four_patches_on_four_pens_at_250`, `Experiment_26_step_2_runs_at_500`, `Experiment_8_jobs_include_a_ramp`, `Experiment_13_jobs_include_a_gray_patch`.
- [ ] **Step 2: Run, expect failure.** - [ ] **Step 3: Implement.** - [ ] **Step 4: Run all tests; render 26 with `render_job.py ... 1`, `bad 0`.**
- [ ] **Step 5: Docs:** add 26 and the additions to `docs/testing.md`'s experiments table and the spec's catalog.
- [ ] **Step 6: Commit** `Experiments: pictures as dots (26), ramps in 8 and 13`
