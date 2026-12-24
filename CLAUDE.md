# StrengthPlanner — CLAUDE.md

A web system that plans strength training mesocycles and auto-regulates load from logged
sets. The user guide `HowToUseApp.md` and the notes in `docs/` describe what the application
does and why; when they and the code disagree, fix whichever is wrong.

## Architecture

Clean / onion architecture. Dependencies point inward: `API → Infrastructure → Application → Domain`.
`Domain` has no project references.

```
src/StrengthPlanner.Domain          entities, enums, algorithms (pure, unit-tested core)
src/StrengthPlanner.Application     use-case interfaces, DTOs, workout templates, exceptions
src/StrengthPlanner.Infrastructure  EF Core, Identity, JWT, service implementations, seeding
src/StrengthPlanner.API             controllers, DI, Program.cs
tests/StrengthPlanner.Tests         xUnit tests for the domain algorithms
strength-planner-web                Angular 22 standalone SPA
```

Rules that follow from this layering:

- Algorithms go in `Domain/Algorithms` and must stay free of EF Core and DTOs.
- Services live in `Infrastructure`, their interfaces in `Application/Interfaces`.
- Controllers derive from `AuthorizedControllerBase` and call `GetUserId()`; never
  trust a user id coming from the request body or query string.
- Every query in a service must be scoped by `userId` — this is a single-user-per-account app.

## Commands

```bash
dotnet build
dotnet test
dotnet run --project src/StrengthPlanner.API
```

```bash
npm --prefix strength-planner-web run build
```

Angular dev server: start it through the `web` configuration in `.claude/launch.json`
(preview tooling), never with a bare `npm start` in a background shell.

EF Core migrations use the **local** tool pinned in `.config/dotnet-tools.json` (10.0.16),
not a globally installed `dotnet-ef`:

```bash
dotnet tool restore
dotnet dotnet-ef migrations add <Name> --project src/StrengthPlanner.Infrastructure --startup-project src/StrengthPlanner.API
dotnet dotnet-ef database update --project src/StrengthPlanner.Infrastructure --startup-project src/StrengthPlanner.API
```

## Environment

- .NET SDK 10.0.x (pinned by `global.json`), Node ≥ 22, PostgreSQL 18 running locally.
- Local dev connection string and JWT key live in **user-secrets** for
  `StrengthPlanner.API` — not in `appsettings.json`, and never committed.
- Frontend stores the access JWT under `strength-planner.token` and the refresh token under
  `strength-planner.refresh-token`.
- Dev DB: `Host=localhost;Port=5432;Database=strengthplanner`.

## Language conventions

- **User-facing UI text: Serbian** (Latin script), matching the existing screens
  ("Trening", "Analitika", "Profil").
- **Code, identifiers, XML doc comments: English.**
- Short inline comments explaining *why* a training rule works the way it does may be
  in Serbian, as in the existing entity classes — keep whichever the surrounding file uses.
- **Commit messages and PR text: English.**

## Code style

- C#: file-scoped namespaces, `sealed` for algorithm classes, primary-constructor-free
  explicit constructors with `private readonly` fields, XML `<summary>` on public members
  that encode a training rule, and named lambda parameters (`exercise => exercise.Id`,
  not `x => x.Id`).
- Training constants belong in `Domain/Algorithms/TrainingConstants.cs`; do not inline
  magic numbers for weight steps, correction caps or deload factors.
- Angular: standalone components, signals, `inject()`, new control flow (`@if` / `@for`),
  templates in separate `.html` files. Follow the existing `features/<area>/<name>.ts` layout.
- Prefer extending the domain algorithm and unit-testing it over putting training logic
  inside a controller or an Angular component.

## Verification policy (required before every commit)

The user's standing requirement — do not commit on a red result:

1. `dotnet build` — must succeed.
2. `dotnet test` — the full suite must pass.
3. `npm --prefix strength-planner-web run build` — production build must succeed.
4. **Run the real app end-to-end** for anything user-visible: start the API and the
   Angular dev server, log in, click through the new feature in the browser, and
   capture a screenshot as proof. Manual browser verification is expected, not optional.

Add xUnit tests in `tests/StrengthPlanner.Tests` for every new or changed domain
algorithm — the algorithmic core is the part of the application that is unit-tested.

## Git workflow

- **Branches:** `feature/<kebab-case-english-name>`, branched off `main`.
  Example: `feature/failed-reps-logging`, `feature/macrocycles`.
- **One feature per branch, one PR per feature.**
- **Commits:** English, summary line plus a body explaining what changed and why.
  **No `Co-Authored-By: Claude` trailer and no "Generated with Claude Code" footer** —
  the history should read as hand-written.
- **Pull requests:** push the branch, open the PR with `gh pr create`, then have the
  change reviewed by a review agent, fix whatever the review turns up, and merge the PR
  at the end. Do not leave PRs hanging.
- Never commit directly to `main`.
- Migrations are created **and applied to the local dev database** so features can be
  tested against real data.

## Documentation of work

For each implemented feature, write a plain markdown summary file under `docs/features/`
describing what was implemented and why. These are review notes for the user,
not formal prose — no need for academic style.

## Scope note

The rounds of work below are all merged to `main`. Every branch got its own PR, an agent code review, fixes for what the review turned up, and a
plain-language write-up in `docs/features/`. (This line used to carry a count, and it went out of date more than once - a count in prose goes stale
the moment it is written, which is why the rounds below are a list and not a number.)

**Round 1 — five "future improvements" from the original project plan:**

| Branch | PR |
|---|---|
| `chore/claude-md` (this file) | #1 |
| `feature/per-exercise-weight-step` | #2 |
| `feature/failed-reps-logging` | #3, rebuilt as #7 |
| `feature/adaptive-volume-landmarks` | #4 |
| `feature/auto-deload` | #5 |
| `feature/macrocycles` | #6 |

**Round 2 — derived from *Džepni priručnik o programiranju treninga*.** The full analysis
with an outcome per item is in [`docs/analiza-prirucnika.md`](docs/analiza-prirucnika.md).

| Branch | Handbook items | PR |
|---|---|---|
| `feature/stimulative-volume` | 1 (proximity-weighted volume), 2 (MAV) | #8 |
| `feature/experience-level` | 4 (level drives programming) | #9 |
| `feature/more-templates` | 8 (movement coverage, solved with templates) | #10 |
| `feature/periodization-models` | 3 (week-by-week periodization) | #11 |

Handbook items 5, 6, 7, 9 and 10 were **skipped by the user's decision**, not on cost —
the reasons are recorded next to each item in the analysis.

**Round 3 — security review of the whole application.** Findings, evidence and what is
still open are in [`docs/security.md`](docs/security.md); deployment steps in
[`docs/deployment-security.md`](docs/deployment-security.md).

| Branch | What it fixed | PR |
|---|---|---|
| `fix/session-data-leak` | Cached lifts of the previous account survived a logout | #12 |
| `fix/account-security` | Password policy, rate limiting, enumeration, password change with token revocation | #13 |
| `fix/deployment-hardening` | Security headers, non-root containers, least-privilege DB role, dependencies | #14 |

The review found **no IDOR and no SQL injection** — cross-user access was tested against the
running API, not just read.

**Round 4 — second security pass, against a 20-item checklist.** Everything is folded into
[`docs/security.md`](docs/security.md), which now answers each of the twenty items and says
plainly which three are not "done" and why.

| Branch | What it fixed | PR |
|---|---|---|
| `fix/row-level-security` | Row ownership enforced in the data layer, not only in each query | #16 |
| `fix/request-validation` | Enum tampering, unbounded email/password, SQL built in the DB init script | #17 |
| `fix/transport-and-abuse` | API security headers, working TLS, PBKDF2 iterations, bot protection | #18 |
| `chore/supply-chain` | Dev-dependency advisories, CI, gitleaks, purged backup branches | #19 |

TLS is no longer an item the repo cannot fix: `docker-compose.tls.yml` ships it, though it
has not been executed here because Docker was unavailable.

Three measurements in that round contradicted the expectation behind the change, and each is
recorded next to the fix rather than quietly dropped: the HTTPS redirect that redirected
nothing, the 500,000-character password that cost 130 ms rather than exhausting a core, and
the query filter that had to be switched off to prove it was doing the work.

**Round 5 — the set count finally aims at the volume target.** Write-up in
[`docs/features/weekly-volume-set-targets.md`](docs/features/weekly-volume-set-targets.md).

| Branch | What it added | PR |
|---|---|---|
| `feature/weekly-volume-set-targets` | Sets per exercise chosen so the week lands on each muscle's MAV, and re-balanced for the week's remaining sessions whenever one is completed | #37 |

MAV had existed since round 2 and was never read by the planner: every exercise got the same
set count from the experience level, so weekly volume per muscle was whatever the template
happened to add up to. `TargetSets` was not rendered on any screen either.

Three measurements from that round are recorded next to the change rather than dropped: the
greedy search piled the whole correction onto the week's first day until distance from the
prescription was made to cost something; the first attribution of *why* a proposal moved
looked at the state before balancing, where the pressure that caused the move does not exist
yet; and balancing cancelled an auto-deload created in the same request, because
`DeloadService` leaves `IsDeload` in the change tracker while the allocator asks the
database — the deload week came back carrying four sets per exercise instead of two.

That last one is the reason `SessionService.CompleteAsync` saves before it rebalances. The
ordering is load-bearing and commented as such.

**Round 6 — a list of fixes the user filed after using the app on a phone.** Every layout
bug on that list was invisible on a desktop.

| Branch | What it fixed | PR |
|---|---|---|
| `fix/mobile-layout-and-copy` | Nav bar wrapping to two rows and covering content, week picker breaking after week 4, plan title filling half the screen, unreadable block dropdowns; copy changes and em dashes | #39 |
| `fix/profile-fields` | Sex was free text, so registration wrote `male` and the profile offered `M` and never matched; now an enum. `TrainingDaysPerWeek` removed entirely | #40 → #42 |
| `feature/custom-workout-templates` | User-built templates: own days, exercises, sets and rep ranges, with periodization, deload and MAV rebalancing still applied on top | #41 |

Round 6 was reviewed as a **stack** — each PR opened on top of the previous one so all three
were reviewable before the first merged. That cost one mistake worth remembering: GitHub does
**not** retarget a stacked PR when its base merges while the base branch still exists, so
merging #40 put it back into `fix/mobile-layout-and-copy` instead of `main`. #42 landed the
same commits on `main`. Either delete the base branch on merge, or retarget the child to
`main` first (`gh pr edit <n> --base main`), which is what #41 did.

The set-count decision worth remembering: a custom template's numbers are the **week-1
prescription and the anchor**, not the final answer. `Periodization.ForWeek` already took the
base as a parameter, so custom templates needed no new algorithm — but the auto-deload path
did, because it recovered the base from the goal. `ExercisePlan.BaseRepRangeMin/Max` exist
because the rep shift cannot be inverted: `ForWeek` clamps, so two different bases produce
the same week.

**Round 7 — a second phone-use list, this one about navigation rather than layout.**

| Branch | What it changed | PR |
|---|---|---|
| `fix/template-editor-layout` | Sets/reps row: "Ponavljanja od" wrapped while its neighbours did not, so the three inputs sat at different heights | #44 |
| `chore/templates-in-profile` | "Moji šabloni" moved out of the mesocycle wizard and into Profil | #45 |
| `feature/macrocycle-first` | Training is created only through the plan; `/mesocycle` removed, deleting moved to plan level | #46 |
| `feature/macrocycle-block-preview` | Tap a block to see what is in it; removed the duplicate "Idi na trening" | #47 |

Stacking worked this round: children were retargeted with `gh pr edit <n> --base main`
before each merge, so nothing landed on the wrong base.

The finding that shaped round 7: **the two creation paths were never two things.**
`POST /api/mesocycles` built a macrocycle with a single block and returned its mesocycle, so
every mesocycle already belonged to a plan. Removing the second screen changed no data model
— it removed a second face on the same operation.

That duplication was also the reported "delete does not work". Deleting a mesocycle left its
block empty, and `EnsureCurrentBlockAsync` — which runs on **every read** of the plan — reads
an empty first block as "never generated" and regenerates it. Deletion and self-repair were
fighting, and self-repair won. The fix was not to weaken the repair but to remove the only
way to orphan a block: `POST`/`DELETE` on `/api/mesocycles` are gone, and deletion happens at
plan level, where `DeleteAsync` removes the blocks' mesocycles **explicitly** because the
block→mesocycle FK is `SetNull`. `PlanDeletionTests` pins that reasoning at the EF model
level, so flipping the FK later fails loudly instead of silently orphaning rows.

One regression had to be repaired in the same PR: the mesocycle screen was the only place
that showed a template's days, exercises and warnings, so the block wizard had to learn to
show them.

**Round 8 — a third phone-use list, this one about registration and the profile.** The
reference screenshots came from HEVY; the structure was taken, the dark palette was not,
because a theme is a decision about every screen.

| Branch | What it changed | PR |
|---|---|---|
| `feature/registration-wizard` | Registration became eight screens, one question each; `HeightCm` and `DisplayName` added | #49 |
| `feature/profile-identity` | Name and picture on the profile, all editing moved to `/profile/edit` | #50 |
| `feature/profile-dashboard` | Profile became a view with a dashboard; `/settings`, `/exercises`, account deletion | #51 |

Sequential, not stacked — each merged before the next branched, so the round-6 retargeting
trap could not recur.

Decisions worth keeping:

- **The account is created after the last question**, in one request. Abandoning the flow
  leaves nothing behind. The cost is that a taken email only surfaces at the end, which is
  why that step is second.
- **The 1RM step lives on `/onboarding`, not inside `/register`.** It needs a token, and
  while it was a `@switch` case a page refresh dropped an authenticated user back to
  question one. `REGISTRATION_STEP_COUNT` is shared because two routes draw one progress bar.
- **A picture's type is decided from its bytes**, never from `Content-Type` or the file
  name — that type is handed to every browser that opens the profile. SVG is deliberately
  refused: it is an image that carries script.
- **`PUT /api/auth/profile` replaces the profile wholesale**, so a client that omits a field
  erases it. That bit once, in the same PR that introduced the fields.
  `ProfileReplacementTests` now asserts by reflection that every writable `Profile` property
  is carried by `UpdateProfileDto`, with a named exclusion list.
- **Account deletion order follows the foreign keys**: templates, then the account, then the
  user's own exercises — in one transaction. `UserWorkoutTemplate` and
  `Exercise.CreatedByUserId` carry a bare `Guid` with no FK to the account, so no cascade
  reaches them. `AccountDeletionTests` walks the model and demands every owner-carrying
  entity be cascaded or named in the by-hand list.

Four measurements from this round are recorded next to the code rather than dropped:

`canContinue` was a `computed()` over `form.controls.*.valid`. `computed` tracks signals and
`AbstractControl.valid` is not one, so it evaluated once against the empty form and stayed
false — the wizard's first pass stopped on question one with a dead button. No form test
would catch it. The same construct later guarded account deletion, and this time it was
tested.

A clamped `MeasureInput` displayed the value the model had rejected, because Angular does
not rewrite `[value]` when the signal has not changed. The identical defect was already
documented in `profile-home.ts` for the weight-step select — and reintroduced anyway. Both
now write the value back by hand, and both have a test that goes red without it.

The `/onboarding` screen overflowed a phone by 21px, and **had done so since it existed** —
the exercise `<select>` wants the width of its longest option, and `min-width: 0` permits
shrinking without changing the min-content contribution a grid parent asks for.
`grid-template-columns: minmax(0, 1fr)` is the fix.

The deletion confirmation word was compared with `CurrentCultureIgnoreCase`, and it ends in
`I`. On a Turkish-culture host the account would have been undeletable, with a message
telling the user to type what they had just typed. Nothing pins the culture anywhere in the
project. A test now asserts the old comparison genuinely fails under `tr-TR`, so the reason
for `OrdinalIgnoreCase` is measured rather than asserted.

One misdiagnosis is recorded too, because it nearly landed: `/profile/edit` opened the
workout screen and I blamed route prefix-matching, reordered the routes and commented that
as measured. It was not. A stuck dev server was failing to compile a stylesheet that did
not exist yet, so the lazy import rejected and the router fell to the catch-all. The order
was restored, then changed again on its own merits with an honest comment.

**Round 21 — before and after publishing (PRs #130 to #162).** Not a round of one theme, so the table is in
[`docs/features/README.md`](docs/features/README.md) under "Pred objavljivanje" and "Posle objavljivanja".
In short: container deployment hardening (#133), CI and dependencies (#134), nightly encrypted backup with a
tested restore (#136), 30-day rotating refresh sessions (#135), privacy notice, consent and local fonts (#137),
email confirmation and password reset (#138, #154, #156), production logging (#139), photo metadata removal
(#140), data export (#141), PostgreSQL 18 (#143), four server errors (#144 to #147: a template edit, two pending weeks, concurrent training changes, a concurrent template save), logging of expected refusals (#148), .NET 10 and nginx 1.30
(#150), the Hetzner guide (#149, #151, #152) and a note that the repository was private at the time (#153). Two things worth keeping: the **live server runs without
backups by the owner's decision** (`docker-compose.backup.yml` is not in `COMPOSE_FILE`; the privacy notice
follows the server, #155), and the app has been **live at the owner's domain since 1 December 2026**. What is
still open is kept in `docs/security.md`, "Šta ostaje otvoreno", and nowhere else.

The audit after publishing (#157 to #162) closed what the reviews had left open: documents brought in line with the
live deployment (#157), requests in flight cancelled at logout (#158), the account lock taken by plan and template
creation and deletion, by erasing an account and by the repair of a block on read (#159, #161), and wrong passwords
counted per (account, address) instead of locking the whole account (#162). Two lessons worth keeping from it: a new
lock must be taken in the same order everywhere (erasing an account deleted templates and then asked for the account
row, the opposite of the new template delete: found by review, not by a test), and a flaky CI test that "never fails
locally" got a transcript of the fake server before any fix (#160), which showed the stall was the client reading a
greeting that had been sent.

**Do not commit a document that lists unfixed weaknesses of the live app.** This repository
is public again since 24 December 2026 (it was private from 29 November until then). Pull request
text, review comments and Actions logs are as public as the files, so the same rule holds for them.
Security notes describe what is closed and how it is verified; anything still open
is stated at a level useful to the owner, not to an attacker.

Round 8 also added `shared/styles/_form-shell.scss` and
`shared/components/subscreen-header`. Both exist because the same duplication appeared
twice: card and field rules copied across profile screens, then the sub-screen header
copied across the three screens that use those rules. When a third screen wants a block,
move it — an `@use` reaching into another feature's folder hides that the rules are no
longer that feature's.

**Round 9 — an audit of the training logic itself, against the handbook and the original specification.**
The user asked for every inconsistency in how sets are entered, volume is counted and load
is raised. Eight of them touch the load the lifter is handed — seven in the arithmetic, one
in what the guide advises about judging RIR — and that is section A, the part that was
built. Analysis and outcomes per finding are in each write-up.

| Branch | What it fixed | PR |
|---|---|---|
| `fix/load-progression` | Reaching the top of the rep range could hold or *lower* the load while the summary showed an arrow up; a set below the range with reserve raised it | #60 |
| `fix/progression-reference-and-summary` | Progression started from the **average** of the session's weights, a skipped exercise carried full load into a deload, and the arrow did not describe the number beside it | #61 |
| `fix/e1rm-reliability` | A set far from failure produced an e1RM, and one inflated estimate stayed the block's starting load for eight weeks | #62 |
| `feature/bodyweight-load` | A pull-up was logged as 0 kg, so its e1RM was 0, its tonnage 0, and progression offered one step more (1 kg, its equipment's) on a set that was never loaded | #63 |

Sequential, each merged before the next branched.

The finding that shaped the round: **the regression test for the load rule passed by
accident.** `ComputeNext_DoesNotDriveWeightDown_...` used 100 kg, and 100 kg happens to sit
inside the band (~42–125 kg on a 2.5 kg step) where the old formula's `-3% + step` cancels
out. At 160 kg the same rule *lowered* the weight eight sessions in a row while reporting a
rise. One number chosen for a test decided whether a whole rule was believed to work, so it
was replaced by a grid `[Theory]` plus property tests over steps × weights × ranges ×
target RIR, with the old formula kept as an oracle for everywhere the change was not
intended. Measured by restoring the old rule surgically on the current tree: the load
formula alone fails **28** of 500 tests, and reverting the effective-RIR rule and the arrow
with it fails **42**. (This line claimed 34 until the entry was fact-checked; that number is
in no run anyone can reproduce. A count of failing tests is a measurement like any other and
has to be taken, not remembered.)

Decisions worth keeping:

- **The range reset pays the RIR shortfall.** Coming back to the bottom of the range is
  worth `max - min` reps, so a top-of-range session steps up whenever
  `deviation + (max - min) >= 0` — by Epley exactly the condition under which the next
  prescription can be lifted at the used load. Only a narrow week with a large target RIR
  (11–12 at RIR 2) fails it, and there the load holds. Reaching the top never lowers it.
- **The reference load is the heaviest lifted, not the average.** A lighter set counts
  toward it only if it went to failure: failing at 90 kg means failing at least as early at
  100. A lighter set that kept reserve says nothing about the heavier one.
- **Rounding must not reverse the correction.** The step is how finely a load can be
  expressed; the sign of the correction is the decision. At 107 kg on a 10 kg step a -1%
  correction gives 105.93, which the old code rounded *up* to 110 — the load rose after a
  session that asked for less. (`ComputeNext_DoesNotLetRoundingReverseTheCorrection` uses
  exactly that case. The example first written here, 102 kg on a 2.5 kg step, does not
  reverse at all: 100.98 rounds to 100.)
- **A set far from failure is not evidence of a maximum.** `CanEstimateFrom` is one
  predicate (load > 0, reps ≤ 12, RIR ≤ 3) shared by the summary, the fatigue score and the
  baseline; 100 kg × 12 at RIR 5 "reads" 157 kg where the same set to failure reads 140.
- **Body mass is load.** Every rule works on `added + body`, and the result converts back to
  what goes on the belt — rounded in *added* space, because the step exists on the belt and
  not on the body.

Seven measurements from this round contradicted the expectation behind the change, and each
is recorded next to the code rather than dropped:

1. The 100 kg test above.
2. **The rebound after a deload, which nobody had reported.** A week following a deload
   progressed from the deload's 90%, so the load came back below what had been earned. It
   exists whenever fatigue pulls a deload forward and releases the planned one. Found by a
   completeness critic on the design, not by use.
3. **The migration's backfill had to be abandoned.** The plan was to write `mass × share`
   into every existing set. Counting first showed that not one bodyweight set was logged at
   0 kg — all 119 carried 38–77 kg, the number the lifter typed for the whole movement — so
   the backfill would have counted the same body twice and pushed a pull-up estimate from
   ~90 kg to ~200. Only plans of sessions that had not started were converted.
4. **A set read `0 kg` when logged and `TM × 12` after a reload.** `SetLog → SetLogDto` was
   built by hand in three services and the new column reached two of them; an object
   initializer need not be complete, so it compiled and typechecked. The fix deleted the
   third place: `SetLogMapper.ToDto` is the only path now. Nothing but the running app could
   have found it.
5. **A test was green for a wrong implementation.** Every `AddedTarget` case carried a body
   portion that was itself a multiple of the step — 80 kg against 2.5 kg, since 80 = 32 × 2.5,
   or no portion at all — and for such a portion, rounding the total and rounding the added
   load are *identically equal*. Flipping the implementation kept the whole suite green (489
   tests as it then stood, mid-branch). The cases now use portions that are not multiples of
   the step (51.2 at 1 kg, 68 at 2.5), and the property grid asserts the proposal is always
   on the grid; the flipped version now fails 5 of 500.
6. **`UndoDeload` invented load at the floor** — a regression introduced by the same branch
   that made it portion-aware. A deload target of zero is where the clamp engaged, so the
   load it came from is gone; dividing by 0.90 anyway "restored" `80 / 0.9 - 80 = 8.888…`,
   floored to the step as `TM + 8 kg`, prescribed to a lifter who does pull-ups with nothing
   added. A clamp is not invertible, and understating is the safe direction here.
7. **The write-up's headline measurement used a step the exercise does not have.** It said a
   pull-up goes from 13 kg to 17.5; a pull-up steps by 1 kg (`EquipmentWeightStep` for
   "Bodyweight"), so the real numbers are 12 → 16. The test reached 17.5 only because it
   passed the step by hand — a test that supplies a constant the app derives will happily
   describe an app that does not exist.

One process note, because it cost two green runs: **a review agent proved a point by editing
the working tree and did not put it back.** It flipped `AddedTarget` to total-space rounding
to measure that the suite stayed green, reported that correctly, and left the edit on disk;
the next two `dotnet test` runs were against its version. Check `git status` after a review
agent has run, before believing a result.

**Round 10 — the same audit, section B: what a week prescribes.** Periodization, deload
and volume — six findings, all four branches merged.

| Branch | What it fixed | PR |
|---|---|---|
| `fix/rep-window-and-fixed-reps` | The volume phase of a hypertrophy block came out as a two-rep window (11-12), and a custom template that prescribed exactly 5 reps was planned as 5-6 | #65 |
| `fix/deload-intensity` | A deload dropped the load to 90% and kept the goal RIR, so by effort it was a normal working set | #66 |
| `fix/isolation-rep-range` | A strength block prescribed 3-6 reps (3-4 in the intensity week) for lateral raises, flyes and curls — five exercises in six for an advanced lifter | #67 |
| `fix/weekly-volume-target` | Balancing aimed every week at MAV, so the set wave existed in the prescription and not in the proposal; a strength block aimed at hypertrophy MAV | #68 |

Sequential, each merged before the next branched. 500 → 550 tests on the server, 136 → 139
on the client.

The finding that shaped the round: **two defects were covering for each other.** The Epley
cap narrowed a week's rep window instead of moving it, and that narrowing was the only
thing that told two weeks of the inverse block apart. Restoring the old clamp alone fails 6
of 510 tests, removing the set that a swallowed shift now returns fails 3, and doing both
fails **7, not 9**. The two single reverts fail 8 cases between them, so exactly one case
passes when both defects are present, and it is the test demanding that every training week
have its own prescription — a degenerate two-rep window was how the model looked like it
used a week it did not use.

Decisions worth keeping:

- **The two rep bounds are clamped for different reasons, so they behave differently.**
  Twelve is a *measurement* limit — above it Epley reads nothing — so a window that would
  cross it slides back and keeps its width. Three is a *training* decision — below it the
  block is not what it says it is — so there the window really does narrow, and strength
  weeks lean on RIR for the rest of the intensity.
- **What the cap swallows comes back as a set.** A volume phase means more work; when reps
  cannot carry it, sets do. Only hypertrophy ranges reach the cap, so strength blocks are
  unchanged.
- **A fixed rep target is a prescription.** 5x5 is a program, not a carelessly entered
  range, and the width of a range may now be zero.
- **A deload rests the effort too.** Ten percent of load is worth about three effective reps
  by Epley, so the deload target RIR is the goal's plus two: with a 1RM of 130 kg the deload
  sits at 90 kg, where RIR 1 is reached at the twelfth rep.
- **The range follows the exercise, the reserve follows the block.** Three lateral raises are
  not a test of force production. Keeping one target RIR per block is also what lets the
  deload and the released-week restore work from a single number instead of a second stored
  anchor per exercise.
- **A volume target that cannot move is not a target.** The weekly target is MAV scaled by
  how far periodization moved the prescription, clamped to [MEV, MRV], and a strength block
  aims halfway between MEV and MAV — derived from the limits the lifter already learns
  rather than from a new multiplier. A flat block gives a ratio of one, so it still aims at
  MAV exactly and nothing about an existing flat block moves.
- **The base week is read, not derived.** Every model has a week with no shift, and no
  version of `Periodization` has ever moved it, so both the deload and the volume target
  read the block's base from it rather than inverting a shift out of a stored number.

Seven measurements from this round contradicted the expectation behind the change:

1. The 6 / 3 / 7 failure counts above.
2. **The first version of the isolation fix passed every test and changed nothing in the
   app.** The generator computed one prescription per week and handed it to every exercise
   of a built-in template, so the new range reached the anchor columns and never the week:
   Cable Fly stood at 6-9 with an anchor of 8-12. Same shape as `SetLogDto` in round 9 —
   right rule, green tests, untouched application, because the tests checked the rule and
   not whether anything called it. Only the end-to-end run found it.
3. **A stale build sent that diagnosis down the wrong path first.** `git checkout --` after
   a revert experiment restores the source, not the binaries, so the live check was being
   served by the reverted code. Rebuild before believing a live result taken right after an
   experiment — the sibling of round 9's lesson about a review agent leaving an edit behind.
4. **Inverting the set shift misreads rows an older rule wrote.** Adding the cap bonus made
   `BaseSetsFrom` subtract a set that was never added. Measured on the dev database: 440
   plan rows sit in a week that now carries the bonus, 392 of them predate it, and 168 of
   those carry a rep window of 11-15 — reps this code cannot produce. Twelve blocks, and 188 of
   those rows sit in a block that is still active — one of which already has a deload in
   week 2, which can only be an auto-deload, since a planned one is always the last week. A migration was
   considered and rejected: the anchors come from several rule versions, and a week freed
   after an auto-deload carries another week's phase, so no query can tell which rule wrote
   which row. Reading the base week fixes old and new data alike and was shorter than the
   migration would have been.
5. **The same inversion cannot undo the minimum-set clamp either** — not a new defect, but
   the same fix shortened its reach. A base of 2 and a base of 3 both prescribe 2 sets in a
   week that removes one, so a two-set custom template used to get a "deload" of two sets,
   which is no deload at all.
6. **Raising the deload RIR turned a harmless fallback into a wrong one.**
   `goal?.TargetRir ?? plan.TargetRir` read the same number either way while a deload kept
   the goal RIR; from #66 on, the plan of a planned deload carries the deload RIR, so
   restoring that week would have prescribed a training week two reserves light. The goal is
   now required, and a missing mesocycle row returns null instead of assuming a flat block.
7. **Both landmark clamps fire in normal use, and that is visible in the numbers.** A
   hypertrophy volume week aims at MRV (22 sets of chest against a prescription of 24) and a
   strength intensity week floors at MEV (10 against a computed 9.75). Which also moves what
   the landmark learning hears: a strength block's weeks now sit lower, so MAV mostly stops
   learning from them while the intensity week, resting on MEV, starts saying something
   about MEV. Recorded in `adaptive-volume-landmarks.md`; whether RIR is the right signal
   for volume limits at all is a section C finding and was not built.

One number in this round's own write-ups had to be corrected the same way round 9's were:
`rep-window-and-fixed-reps.md` said the suite went "503 → 514", and 503 is a mid-branch
count no commit carries. The round started at 500.

Still unbuilt at the time: **section C** (how volume limits and the fatigue score read RIR)
— built in round 11 — and **section D** (code against guide). Section E and
the suggestions list are untouched.

**Round 11 — the same audit, section C: how the signals are read.** What counts as fatigue,
and what the volume limits learn from — three findings, three branches, all merged.

| Branch | What it fixed | PR |
|---|---|---|
| `fix/independent-fatigue-signals` | A week in which every set went to failure filled two of the four fatigue signals from one fact and crossed the deload threshold by itself; the volume limits kept a second, different definition of the same signal | #70 |
| `fix/comparable-strength-change` | The strength term compared the week's best estimate against the previous week's best, with no test of whether the two sets were comparable | #71 |
| `fix/volume-limits-learn-from-strength` | MEV and MAV moved on how the sets felt against their target RIR — a statement about load, which progression already corrects — so one cause moved two dials | #72 |

Sequential, each merged before the next branched. 550 → 578 tests on the server, 139 on the
client (unchanged).

The finding that shaped the round: **a test asserted the rule the code was breaking, and
passed.** `FatigueEvaluator`'s documentation states that no single signal may trigger a
deload, and `ShouldDeload_IsFalse_WhenOnlyOneSignalIsMaxedOut` carries the row
`[InlineData(0, 1, 0, 0)]` — failure share at 1.0, everything else zero, asserting no
deload. It passed because the test set `allSetsFailed: false` alongside a share of 1.0, and
**the service never produces that pair**: it derives the flag from the same count as the
share. The rule was asserted and violated at the same time, on an input that cannot occur.
The same species as the 100 kg regression test in round 9, and the reason both rounds now
check what a green test is actually standing on.

Decisions worth keeping:

- **A fact belongs to one signal.** "Every set went to failure" is the failure share, and
  only that. It used to also push the RIR signal to its worst value, and 0.35 + 0.25 is
  exactly the threshold. Measured as a cliff too: twenty failed sets scored 0.60 and
  nineteen failed sets plus **one** completed set scored 0.25.
- **Like is compared with like.** A strength change is read only between sets at the same
  effective reps, within one. Where in the prescribed range a lifter lands is part of the
  prescription, and comparing the top of one week with the floor of the next measures the
  plan, not the lifter.
- **RIR is a statement about load; adaptation is the statement about stimulus.** The
  recovery ceiling keeps RIR, failures and a real decline. The target and the minimum read
  the strength trend and nothing else, because that is the only evidence that a volume was
  worth doing.
- **The minimum rule was backwards.** A week at MEV that produced progress means the
  minimum effective dose is *lower* than it was thought to be, not higher.
- **Silence is not a flat week.** A week with nothing comparable to measure against moves
  neither the target nor the minimum. Below one percent — less than a single 2.5 kg step on
  a 100 kg lift — a week is flat, which is a measurement; no comparable pair at all is not.

Six measurements from this round contradicted the expectation behind the change:

1. The safeguard test above, green on an unreachable input.
2. **C17 was half refuted and half worse than reported.** The audit blamed the rep window
   moving between weeks. Measured, that case corrects itself: a changed prescription
   re-derives its load from the week's own fresh estimate (105 kg became 117.5, not 110),
   the two readings land 0.8% apart, and the fatigue score is identical either way. The
   artefact lives in the **flat** block — the default — where the load carries forward with
   a step: the same compliant week reads 154.1 against 143.0 on the main lifts, a 7.2% drop,
   3.5% averaged over the week, and **0.174** of the score out of a week in which nothing
   went wrong.
3. **A number of my own had to be corrected mid-branch.** My first probe reported a 9.3%
   collapse for that case; it derived both weeks' loads from a fixed 140 kg maximum, which
   no path in the app does. It described a lifter whose estimate never updates.
4. **Removing the double count changed the volume limits too, and by a measurable amount.**
   Their thresholds were calibrated against the old all-sets reading. A week of ten sets —
   eight on plan, two taken to failure five reps below the floor — used to read −1.2 and
   drop MRV; it now reads 0, the failure share is 0.2 against a threshold of 0.25, and the
   ceiling holds.
5. **The loop between load and volume was real and is now measured.** A week at MAV whose
   sets were two RIR easier than planned raised MAV from 16 to 17 *and* pushed the load from
   100 kg to 107.5 kg, from the same sets. Live, the new rules give: no comparison → nothing
   moves; strength flat at the target → 16 → 17; strength up → held at 17.
6. **"A flat week raises the target" brakes itself.** The target is judged only when the week
   sat at 90% of it or above, so a steady sixteen-set week lifts it from 16 to 18 and stops
   — the drift clamp is never reached.

One thing this round deliberately did **not** do, recorded because it is a direction rather
than a defect: all three changes make the system less willing to move things on its own. The
auto-deload now needs two real signals in every case, and the limits hold whenever the
strength signal is missing — available in about two thirds of weeks that have a previous
one, measured over the development database. If that proves too slow, the levers are the
0.60 threshold, the one-percent strength threshold and `MaxWeeklyStep`; the thing not to do
is put RIR back into a question about stimulus.

Still unbuilt at the time: **section D** (code against guide) — built in
round 12 — and section E (the exercise model), plus the suggestions list.

**Round 12 — the same audit, section D: where the code and the guide say different
things.** Six findings, six branches, all merged.

| Branch | What it fixed | PR |
|---|---|---|
| `fix/level-locked-to-block` | Changing the experience level mid-block rewrote a block that was already prescribed: the chest target moved from 16 sets to 19 and the deload threshold from 0.60 to 0.50 | #74 |
| `feature/skip-workout` | One workout the lifter would never do held the week open forever — never scored, never teaching the limits, and blocking the plan's next block | #75 |
| `fix/workout-card-targets` | "Nema 1RM za ovu vežbu" was shown for exercises whose maximum was on file; the rep target was computed and never displayed | #76 |
| `feature/one-rep-max-entry` | A test set the system estimates from was specified and did not exist; and a record could not be deleted | #77 |
| `fix/plan-creation-preconditions` | A new plan silently retired the current one, and an exercise with no maximum silently waited to be typed by feel | #78 |
| `docs/guide-accuracy` | Four claims in the guide and one code comment that had fallen behind | #79 |

Sequential, each merged before the next branched. 578 → 613 tests on the server, 139 → 144
on the client.

The finding that shaped the round: **section D is where the test suite cannot reach, and
that is why these six were still here after sections A, B and C were done.** Reverting the
experience-level fix — restoring the very defect that moves a running block's volume target
— leaves the whole suite green, **0 of 613**. (Re-measured on the merged round rather than
carried over: the branch measured 0 of 581, which is a count no commit on `main` carries.)
The rule lives in a service query, and the project has no service-level harness; the domain
tests check that scaling a landmark band works, never who was asked for the level. Section A was arithmetic and section C was signal weighting, both
of which live in the domain and fail loudly; section D lives between layers — in a query, in
a screen's copy, in a markdown file — where nothing was watching. Every branch in this round
therefore leans on a live measurement taken in both directions, with a rebuild and an API
restart between them.

The one exception is the guide, and it was worth building: `GuideTemplateTableTests` reads
`HowToUseApp.md`, demands every catalogue template appear in it, and demands that no number
other than the right one stands next to "ugrađenih" — otherwise the guide could contradict
itself and stay green. It fails 2 of 2 on the old text.

Decisions worth keeping:

- **A decision that is read back belongs on the row it describes.** `Mesocycle` already
  stored `PeriodizationModel` and `SetAllocation` for exactly that reason, and the
  experience level — read after every completed week by the landmarks and the deload
  threshold — was missing from the same list.
- **A skipped workout is an answer, not a debt.** A week is over when nothing is pending;
  it teaches the volume limits only when every session was actually completed. A week with
  a hole did less than it prescribed, so it says nothing about how much volume the lifter
  needs — the same rule the strength signal follows.
- **A load suggestion is computed on read, not written.** It then always starts from the
  freshest maximum, and no speculative number lands in a week the lifter has not reached.
  The screen says which of the two a target is, because a number derived from a maximum is
  not the same claim as one derived from sets that were lifted.
- **A field that returns its own input is not a result.** `NextTargetReps` was `repRangeMin`
  at all three sites that produced it, and three tests asserted exactly that.
- **A test set is an estimate, not a statement.** It is stored as `Estimated`, so it
  competes with the app's own estimates instead of overruling them the way a typed maximum
  does — and it passes the same `CanEstimateFrom` guard, or this screen would be the way
  back in for what round 9 removed.
- **Where the app differs from its original design on purpose, it must say so.** A new plan retires
  the current one (round 7's decision, and it stays), but it now names the plan and asks.

Seven measurements from this round contradicted the expectation behind the change:

1. The 0-of-613 revert above.
2. **The migration's zero would have relabelled most of the database.** `Mesocycle` gained
   `ExperienceLevel`, and EF's generated `defaultValue: 0` is `Beginner`. Measured before
   writing it: 151 of the 160 blocks in the development database would have become a
   beginner's — 19 advanced ones losing the 1.2 band, and 132 intermediate ones left with
   **no deload threshold at all**, since a beginner has none. Backfilled from the profile
   instead, which is exactly what every existing block had been computed from; after the
   migration the distribution is 9 / 132 / 19 and no row disagrees with its own profile.
3. **A model test cannot see whether a column has a database default.** EF's
   `GetDefaultValue()` returns the CLR zero for a value-typed property either way —
   `SetAllocation` and `PeriodizationModel` report the same and have none. The assertion
   claiming the column has no default was testing something the model does not express.
4. **Skipping does not move sets, but the next completed session does.** Measured in one
   week: skipping the leg day changed nothing (27/30/30/24 held), and completing the next
   session raised the other leg day from **24 to 30** sets. Not a new rule — the existing
   allocator aiming the week at its target, with the skipped day no longer a destination.
   Written into the guide rather than quietly allowed.
5. **The missing-maximum notice listed exercises that have one.** Its first version read
   `targetWeightKg == null` and named **eighteen** exercises, two of them with a maximum on
   file — because a stored target is empty whenever the block has not picked the maximum up,
   for instance when it was entered after generation. The question is whether an answer
   exists, and that lives in the records: sixteen.
6. **The screen and the plan disagreed again, this time because of my own change.** Saving
   a test set wrote the new estimate into the client cache as the current value. Which
   record is current is decided over all records, so after a 60 kg x 3 set the screen showed
   **66 kg** while the plan started from **121** — finding D19 reintroduced on the client.
   Both mutations now reload, and a vitest spec pins it.
7. **A skipped session still accepted sets, and `start` on one returned 200 and did
   nothing.** Two holes the skip feature itself opened: `EnsureSessionIsEditable` refused
   only completed sessions, and `StartAsync` checked for completed while changing the status
   only when planned, so `Skipped` fell between them. Both answer 409 now.

One process slip, recorded because the rule broken was already written down:
`git checkout -- HowToUseApp.md` during a revert experiment discarded that branch's
uncommitted guide edits. The workflow is commit first, then experiment — the same lesson as
round 10, on a different file.

Two things this round names rather than fixes:

- **Three component stylesheets now sit over the 6 kB `anyComponentStyle` warning.**
  Measured by building round 11's stylesheets against this tree: **one** was over then,
  `workout-session.scss` at 7.73 kB. This round pushed it to 7.98 against a hard 8 kB, and
  added two more just past the line (`one-rep-max-setup.scss` 6.01, `plan-home.scss` 6.29).
  The next change to the workout screen has to start by thinning that file, or raise the
  budget deliberately.
- **Starting a new block still does not require the current mesocycle to be finished or deleted.**
  Requiring history to be deleted before starting a block is not a good rule, and is not the
  one that was chosen.

Still unbuilt at the time: **section E** (the exercise model) — built in round 13 — plus the
suggestions list.

**Round 13 — the same audit, section E: the exercise model.** Which muscle an exercise
actually trains, where it sits in a template, and what the weight field means. Five findings,
three branches, all merged.

| Branch | What it fixed | PR |
|---|---|---|
| `fix/muscle-contributions` | Pressing filled the shoulder budget and squatting the hamstring budget, so balancing cut sets from the exercises that build those muscles | #81 |
| `fix/template-placement` | The only back isolation in one template sat on a leg day; in another the upper-body exercise there turned out to be necessary | #82 |
| `fix/dumbbell-and-zero-load` | Nothing said a dumbbell weight is one dumbbell, and 0 kg on a loaded lift dropped the exercise out of every calculation | #83 |

Sequential, each merged before the next branched. 613 tests on the server (unchanged), 144 →
150 on the client.

The finding that shaped the round: **the catalogue already contained both answers and used
the wrong one.** `Push-up` and `Bench Press` are the same movement pattern and only one
credited `Shoulders`; `Split Squat` and `Bulgarian Split Squat` are the same pattern and only
one credited `Hamstrings`. So neither correction rested on my judgement about training — the
model disagreed with itself, and the inconsistent half was in both cases the one feeding a
budget that direct work has to fit into. Section E was about beliefs encoded as data, and the
data was its own best witness.

Decisions worth keeping:

- **A helping share belongs to the muscle that grows from the work, not the one that
  participates.** The front delt does grow from pressing — but "Shoulders" is an aggregate
  whose target is spent on the side and rear delt, which pressing does not train. The
  hamstring in a squat works isometrically and does not grow from it. Hip hinges that do
  shorten keep their share.
- **The aggregate groups stay, and are now said out loud.** Splitting "Shoulders" and "Back"
  into heads is the real fix, but it needs per-head MEV/MAV/MRV values, a migration of every
  user's learned limits and rework of analytics. The handbook the seeds came from gives only
  a range, so new numbers would be a decision about the model rather than a correction of a
  defect — the owner's call, not mine. The volume screen now states the aggregation and what
  to do when a group sits in the band while one part of it lags.
- **A third leg day has session time but no leg volume.** Measured, not assumed, and it means
  an upper-body isolation there is correct rather than careless.
- **A convention that lives only in a constant has not been stated.** The 2 kg dumbbell step
  *was* the decision that the logged weight is one dumbbell; it was never written anywhere a
  lifter reads.
- **Equipment decides what zero means, not the bodyweight share.** Plank carries `Bodyweight`
  equipment with a share of 0, so a rule keyed on the share would have warned on every plank
  set.

Seven measurements from this round contradicted the expectation behind the change:

1. **Removing the press credit exposed a gap the model had been hiding.** An existing test
   caught it: Upper/Lower at the intermediate level fell to **4 shoulder sets against MEV 8**,
   because session composition takes isolations in order and `Rear Delt Fly` sat last in
   "Upper B", never reached. The template cleared MEV only through pressing. Moving the rear
   delt ahead of the arm work restores 8 — from two exercises that train the shoulder rather
   than one plus two presses.
2. **Section E's placement finding is half wrong.** Both obvious fixes fail: dropping the
   exercise leaves an advanced session at **4 of a required 5**, and replacing it with leg
   work reads **quads 16.5 against MRV 16** on the beginner scale. The slot has to hold an
   upper-body isolation. Only `Legs Specialization` had a genuine defect — its one back
   isolation was on a leg day — and without it that template reads **back 8 against MEV 10**,
   so it was load-bearing where it stood.
3. **No migration was needed, and that was checked rather than assumed.**
   `ReconcileSystemExercisesAsync` aligns system exercises with the catalogue on every start.
   Verified against the running database: before the restart it held
   `Bench Press → Shoulders 0.50`, after it did not, and `Overhead Press` still had
   `Shoulders 1.00`.
4. **Round 12's stylesheet warning came true in the very next change to that screen.** Adding
   two notes pushed `workout-session.scss` to 8.05 kB and **broke the build** against the hard
   8 kB budget. The recommendation was carried out rather than deferred again: four blocks
   sizing `mat-icon` identically became one, and the file is now **7.93 kB** — below where the
   branch started.
5. **The first draft of the zero warning was false on most of the screen.** It said "prazna
   šipka je oko 20 kg" on a cable fly and a lateral raise, which have no bar.
6. **A 643px overflow that was not there.** Measuring layout right after changing the
   emulated viewport reports the previous layout: the page had not reflowed. After a reload
   the same page measures 0. Reload before believing a layout measurement, the same shape as
   round 10's lesson about rebuilding before believing a live one.
7. **This round added no server tests, and that is the honest outcome.** The existing suite
   already covered the changes and twice decided them: it found the Upper/Lower shoulder gap
   and it rejected both naive fixes to the template placement. Writing a test to assert what
   `ExerciseCatalogTests` and `WorkoutTemplateCatalogTests` already assert would have added
   coverage that was not missing.

Still unbuilt from the same audit: only the **suggestions list**. Sections A through E are
done.

**Round 14 — section F: training science.** Periodization, exercises and progression against
the handbook and newer literature. Ten branches, nine of them findings of the
audit and one a copy fix.

| Branch | What it fixed | PR |
|---|---|---|
| `fix/load-step-absorption` | A light dumbbell stepped 8 → 10 kg (+25%) after 3 × 12, leaving 3-4 reps of an 8-12 range; corrections and deloads of light loads rounded back to the same weight | #85 |
| `fix/session-spacing` | Legs Specialization put legs on three days in a row; Full Body (4 days) put squat then RDL on consecutive days | #86 |
| `fix/session-volume-ceiling` | Balancing looked only at the week, so the Push day of Push/Pull/Legs carried 16-18 sets of chest; one muscle now gets at most ~11 in a session (Remmert et al. 2025) | #87 |
| `fix/ui-copy` | The 0 kg warning mentioned an empty bar on cables and dumbbells; seven strings without diacritics | #88 |
| `fix/strength-block-composition` | An advanced lifter got one compound per strength session, lunges carried 3-6, and balancing cut the bench before the flyes (373 times) | #89 |
| `fix/periodization-shapes` | The linear model lowered sets through the block; "inverse for strength" had no support; linear is now proposed for every block | #90 |
| `feature/rep-ranges-by-role` | Isolations carried 8-12 in both blocks, so a light dumbbell could not take a step; now 10-20, with strength compared at the same load above 12 reps | #91 |
| `fix/experience-volume-consistency` | The advanced level had the highest volume landmarks and the fewest sets (3), below MEV in 153 of 240 muscle-weeks; now 4 | #92 |
| `fix/beginner-deload` | A beginner's flat block spent a quarter of its time deloading, though the handbook says beginners need not think about it | #93 |
| `fix/landmark-signal-noise` | One weekly strength reading is mostly noise, so MAV and MRV of a progressing lifter slid to the floor; now the mean of two comparable weeks decides, at 2.5% (the "both must agree" rule of #94 was replaced in #97) | #94, #97 |

613 → 814 tests on the server, 150 → 192 on the client.

The finding that shaped the round: **the tests that should have caught the light-load defect
were locking it in.** The property grids of round 9 already contained light weights, and
asserted the old rule there (8 → 10 kg, 20 → 25 kg on a machine) — a grid that encodes the
current behaviour as the oracle protects whatever that behaviour is. The same shape appeared
twice more: catalogue tests summed the *prescription*, so what the lifter receives after
balancing was never seen by a test until `TemplateWeekSimulation` (#87); and a client test for
the inherited periodization model passed on the old code because the mock happened to hold the
model the old suggestion gave a strength block (#90).

Decisions worth keeping:

- **A step has to fit what the set can do.** Returning from the top of the range to its floor
  pays for a step only where Epley says so; below that, a step comes when every set's capacity
  absorbs it, and goes to the next weight the rack has.
- **Weekly volume is performed one session at a time.** The per-session ceiling is 11, not
  the handbook's 8: as a hard ceiling, 8 removed 3,884.5 sets of weekly volume across the
  built-in weeks where 11 removes 985.5.
- **Strength is specific to the lift.** A strength block keeps at least two compounds per
  session and its main lifts stay on the prescription; volume is adjusted around them.
- **The handbook is the default, the literature decides only where it is clearly on the
  other side (decision D1).** That moved linear over inverse, and it kept the beginner's
  deload only out of the flat block.
- **One noisy reading must not move a limit.** The limits read the mean of two consecutive
  comparable readings against 2.5%, and the first decision comes in the third week of a block.
  (#94 first required both readings to cross 1%; #97 replaced that, see round 16.)

Measurements from this round that contradicted the expectation, each recorded in its note:
the second auto-deload that made the old code answer `400` on completing week 5 (#90, found
only live);
the generator splice that no test sees, 0 of 808 when reverted (#93, the same shape as
round 12); and the noise in #94, modelled from the literature (Halperin et al. 2022, Grgic
et al. 2020) because the development database holds no long real history.

**Round 15 — a review after round 14.** Five findings (G1-G5) reported to the owner, who
decided: G1 is built, G2 is measured first, G3 and G4 become comment and guide only, G5 (rest
intervals) stays out of scope.

| Commits | What it changed | PR |
|---|---|---|
| `Read the RIR correction off the Epley curve` + docs | The correction was a flat 3% per RIR point for every prescription; by Epley one rep is 2.7% for 3-6, 2.4% for 8-12, 2.2% for an isolation at 10-20, so an easy isolation was corrected about 40% more than its reps justify | #95 |
| `Count a strength drop toward fatigue only when two weeks agree` + docs | One weak day lowered both the RIR signal and the strength reading, so "two signals agree" was one cause counted twice: a progressing lifter got a false deload in 12.5% of six-week blocks at MAV, 53% at MRV; now 0.3% and 3% | #95 |
| `Say where the volume rules are estimates rather than measurements` | The stimulative-volume step and the MEV/MAV/MRV values are the handbook's estimates; the comment and the guide now say so. No rule changed | #95 |

814 → 838 tests on the server, 192 on the client (unchanged).

All three sit on one branch, `fix/landmark-signal-noise-cda1md`: the session that built them
was allowed to push only that branch, and GitHub then refused the push (403) and the merge of
#94 alike. They are sequential commits, not a stack.

Decisions worth keeping:

- **The rate is the prescription's, not the session's.** With the session's own reps the
  correction is exact for that session, but 10 reps at RIR 3 got less than 9 reps at RIR 3,
  which broke the round-9 property that more reps never propose a lighter load. The middle of
  the range halves the worst error of either end.
- **A rule triggered by the arithmetic of another rule changes when that rule does.** The
  step down for a correction that rounding erases fired at the -10% cap, which at 3% meant a
  shortfall of 3.33 reps. With the Epley rate #85's own case (5/4/4 at RIR 1) stopped
  reaching the cap. The trigger is now stated as what #85 meant: a session below the range
  floor and at least three reps harder than its target.
- **Independence is a property to check, not to assume.** The fatigue score's safeguard
  holds only if its signals have separate causes, and a lifter who keeps the rep goal turns
  a weak day into both a RIR shortfall and a strength drop. Measured under both extremes of
  lifter behaviour; the rule is chosen to be right under the worse one.
- **A rate measured on a model is not a rate in the app.** The first G2 numbers (20% → 0.5%,
  73% → 6%) came from five weeks with a reading in each. No block has that: a six-week block
  lets the score act after weeks 2-4, a flat block only after week 2. The committed script
  (`docs/simulations/fatigue_signal_noise.py`) measures by block shape, and the cost is said
  out loud: a real 3%/week decline at MRV is caught in 55% of six-week blocks instead of 98%,
  and in a four-week flat block the strength term can no longer pull a deload at all.

Measurements from this round that contradicted the expectation:

1. **A test passed by accident again.** `ComputeNext_ReachesSameCapDownwardAsUpward` stayed
   green after the rate changed: 8 reps at RIR 5 now give +9.76%, and 109.76 kg rounds to
   exactly the 110 the test asserted as the cap. It now uses a 0.25 kg step.
2. **A claim of my own was half true, and review caught it.** "The upward cap is no longer
   reachable from the screen" holds for 8-12 (four points above target are 9.8%), not for a
   week of 6-10 or 3-5 at RIR 1 (10.3% and 11.4%). It went into the guide and the note first.
   The commit message of the docs commit still says it.
3. **The first rate broke a property, not an example:** 12 of 814 failed with the session's
   reps, 10 with the middle of the range, and every one was read before being changed.
4. Reverts on the committed tree: rate alone 17 of 828, trigger alone 5 of 828; fatigue
   confirmation 4 of 835; the review's below-the-floor condition 3 of 838.
5. Live in both directions, the old code from a separate worktree: bench 110 → 107.5 kg,
   pushdown 55 → 52.5 kg, lateral raise held at 10 kg → down to 8; a week 6% weaker scored
   0.60 and pulled a deload, now 0.35, and 0.60 only after the second weak week.
6. **The trigger in reps fired inside the range,** found in review: with a target of RIR 3
   (the early weeks of a strength block) 15 reps at RIR 0 are three short, and a 10 kg
   dumbbell went to 8 and back. The oracle hid it because its exclusion was the same
   threshold as the engine. The step down now also needs the session below the floor; live,
   8 kg before and 10 kg after.
7. **Review of G2 found the write-up overstating the change,** not the code: the flat-block
   consequence was in the note's own live table and never said; the round-11 measurement
   "repeated all-failure week scores 0.65" went stale (0.40 now, deload a week later); and the
   guide said an all-failure week deloads with a strength drop *or* volume at MRV, which was
   false before this round too (0.50 and 0.40; only both give 0.65).

**G6 was built and then refuted by measurement, before a PR.** Review of G2 noted that the
advanced threshold (0.50) is reached by RIR (0.35) plus volume at MRV (0.15), so G6 measured
the volume signal from the week's prescription instead of from MRV alone. It worked live
(0.375 → 0.35). But its justification, "65% of blocks falsely deloaded", assumed a week at
exactly MRV, and across every built-in training week an advanced *proposal* (sets after
balancing, which caps at MRV) never reaches MRV (at most 0.98); the raw prescription does, up
to 1.20, but never reaches the lifter. At the shares the proposal really reaches, it traded
about 3-4 points fewer false deloads for 10-28 points fewer real declines caught, so it was dropped and the reasoning kept
at the end of `fatigue-signal-noise.md`. The second time in one round a model's rate was
taken for the app's.

Process notes from this round, because the environment differed from the usual one: the
container had .NET SDK 8.0.131 (from Ubuntu) where `global.json` pins 8.0.422 with
`latestFeature`, so `global.json` was overridden locally and kept out of every commit with
`git update-index --skip-worktree`; the Angular CLI refused Node 22.22.0 and ran on 22.23.3;
PostgreSQL was 16, not 18. None of it is in the history.

**Round 16 — closing the round-14 audit.** The open findings of section F (F8, F13,
F15-F19) and one found along the way (follow-template on a built-in template). Six branches,
all merged; every branch that changed code has a revert measurement, and every branch a live
check at 375 px.

| Branch | What it fixed | PR |
|---|---|---|
| `fix/landmark-rule-by-block` | #94's rule decided about three times a year in a flat block and let a stalled lifter drift down; the limits now read the mean of two readings at 2.5% | #97 |
| `fix/estimate-edges` | A 100 kg × 1 test set to failure was estimated at 103.3 kg; the rep cap had no stated reason | #98 |
| `feature/stale-maximum-notice` | A block silently started from a maximum older than the 56-day window | #99 |
| `fix/muscle-contributions-2` | The deadlift filled the back budget instead of the glutes, and Hip Thrust the hamstrings | #100 |
| `fix/allocation-follow-template` | "Prati moj šablon" on a built-in template prescribed weeks above MRV while the screen said only "may stay below the target" | #101 |
| `docs/round-14-closure` | "No stimulus below MEV" on screen, the fatigue weights not called a heuristic | #102 |

838 → 860 tests on the server (843 after #97), 192 → 204 on the client.

The finding that shaped the round: **in four branches out of six the first version was
measured against the wrong thing.** The noise rule of #94 was measured on 52 consecutive
readings, which no block has. The stale-maximum notice was checked by looking at the notice,
while the loads it warns about did not move. The row credit to Shoulders was checked against
MEV, not against what balancing does to the lateral raise. The follow-template copy was
checked for built-in templates and was false for the custom ones it was written for. Each time
the review found it by measuring the thing the lifter receives.

Decisions worth keeping:

- **A ratio stays on the curve.** One rep to failure is the maximum itself, but a strength
  change compares two points on the Epley curve, so `StrengthChange` reads
  `ImpliedOneRepMax`. Otherwise 100 × 2 then 100 × 1 reads -6.25% instead of about -3.1%.
- **A notice must describe the plan, not the records.** The stale-maximum notice lists an
  exercise only while it waits in a session and has not been completed on that day of the
  block. Completing a session rewrites the same exercise for the same day next week (the next
  plan is found by `DayLabel`), from the sets lifted.
- **A new record changes the maximum, not loads already stored.** Week-1 targets are written
  at generation and nothing rewrites them; the copy says so instead of promising it.
- **A helping share needs high tension in the work, not only shortening.** The deadlift is
  glute-primary, keeps Back 0.5 for the erectors and Hamstrings 0.5 because knee and hip
  extend together.
- **An aggregate group cannot take a share from an exercise that trains only one of its
  heads.** Crediting rows to Shoulders cut the lateral raise from 4433 to 4138 sets across
  the built-in weeks, the round-13 pressing defect again, so it was dropped. Splitting the
  groups into heads stays the owner's call.
- **"Follow my template" exists for the lifter's own template.** `SetAllocationRule` balances
  a built-in template always, at creation and at generation, and writes the corrected value
  back to the block. Already generated blocks are not rewritten (round 12).

Measurements from this round that contradicted the expectation, each recorded in its note:

1. **#94's numbers described a model, not the app.** Re-measured in the block structure the
   app has (a reading only from week 2, none in a deload, a fresh start each block), the
   "both must agree" rule decided about 3 times a year in a flat block and 6 in a linear one,
   a stalled lifter's target fell instead of rising, and a real decline was caught weakly.
   The simulation (`docs/simulations/landmark_signal_noise.py`) is a port of `Adjust`, checked
   against the C# implementation before its numbers were used.
2. **The single-rep rule leaked into a ratio.** Found by review of #98, not by a test.
3. **The stale-maximum test set removed the warning and left the stale loads.** Found by
   review of #99. The first fix keyed the notice by exercise, which would have hidden Upper
   B's bench once Upper A was done; keyed by day and exercise, a revert fails 1 of 201.
4. **The row credit fixed nothing and broke the guide's PPL table.** Without it the table
   is exact again and the session-ceiling test is back to `main`'s exceptions. The branch
   moved weeks below MEV from 498 to 491, but the deadlift change opened a new gap: Full Body back in
   an advanced strength block is 11 against MEV 12. The Hip Thrust change fails 0 tests when
   reverted; its effect is measured instead (Leg Curl +387 sets).
5. **A number carried over from #92 was stale.** The MRV counts for following a built-in
   template were 68 / 305 / 244; re-measured after the contribution changes, 67 / 284 / 223,
   0 in a flat block.

Two process notes: screenshots of the browser pane at 375 px cropped the right edge of the
page while the layout measured no overflow, so layout is measured, not eyeballed; and a bash
heredoc holding a Python script with Serbian quotes failed to parse twice, so longer scripts
went to a scratch file first.

**Round 17 — a review after round 16, and what it opened.** A whole-app review against the
guide, the training documentation and the literature produced a plan in steps. The owner chose:
the plan in order, plus three items: re-checking old blocks that follow a built-in template
(closed by measurement: the three such active blocks in the development database are all flat,
and a flat block never exceeds MRV, #101), splitting the aggregate shoulder (#109), and three
additions (#110-#112). Undulating periodization stayed out. Ten branches, all merged.

| Branch | What it changed | PR |
|---|---|---|
| `docs/guide-accuracy-2` | Four guide sentences and two code comments that no longer described the app; a preprint cited as a paper | #103 |
| `test/service-harness` | A real `AppDbContext` over in-memory SQLite, so a rule that lives in a service can fail a test | #104 |
| `fix/full-body-strength-back` | Back 11 against MEV 12 for an advanced strength block on Full Body; raised to 12.5, then #109 took it back to 11.5 in three weeks, and biceps 9.5 against 10 stays recorded | #105 |
| `feature/recompute-pending-targets` | A new or deleted maximum record now recomputes the stored week-one loads of sessions with no logged set | #106 |
| `chore/workout-session-styles` | `workout-session.scss` from 7.93 to 7.48 kB of a hard 8 (7.61 after #111) | #107 |
| `refactor/step-absorption-from-server` | The card's rep target off the step grid disagreed with progression (9 kg: 16 reps where progression steps at 12); one case file now tests the server and the client copy | #108 |
| `feature/shoulder-heads` | "Shoulders" split into front, side and rear delt with RP's ranges; a second lateral raise in seven templates (a second and third in Full Body) | #109 |
| `feature/calibration-set` | In the last training week the first set of each session's first lift goes to failure, for intermediate and advanced lifters, where such a set can be read | #110 |
| `feature/exercise-substitution` | An exercise can be swapped for the rest of the block | #111 |
| `feature/lengthened-variants` | Seated leg curl in every template (Maeo et al. 2021); incline curl in the catalogue only | #112 |

860 → 930 tests on the server, 204 → 213 on the client.

The finding that shaped the round: **an aggregate hides exactly what it aggregates.** With
"Shoulders" as one group, the target was filled by the overhead press and rear-delt work while
the side delt, whose only direct work is the lateral raise, got 6-9 sets a week. Split into heads with the
old templates, the side delt sat below MEV in 486 week-muscle pairs against 58 for the
aggregate; with the added lateral raises, 70. The same blindness then hit my own
probe: it counted only muscles a week trains, so the abs and calves the new lateral raises
pushed out entirely were invisible. Counting an untrained muscle as zero sets, the whole body
is flat (1451 → 1454): the change moves volume to the side delt and abs and calves pay for it,
by the rule the templates already had. `OnlyAbsAndCalves_AreEverLeftWithoutASet` now pins that
list.

Decisions worth keeping:

- **MEV may be zero, and then it means "no direct work needed".** RP's MEV range for the front
  and rear delt starts at zero because pressing and rowing already stimulate them, and the model
  deliberately does not credit those sets to the heads. A zero stays zero through level
  scaling and learning, and such a muscle lowers MRV only from a week near its target.
- **A calibration is read, not trusted more.** It applies to intermediate and advanced lifters,
  on a session's first lift if it is a compound that suits low reps, and only where a set to
  failure can be read (`RepRangeMax + TargetRir` at most 12), is stored as an ordinary estimate, and does not
  override the others: the last training week is the block's most fatigued. One helper
  (`CalibrationSets`) names the calibration sets, and the volume limits and the fatigue score
  leave them out of the failure share and the strength comparison (the strength exclusion is
  not test-covered: reverting it fails 0).
- **A swap changes the exercise and nothing else,** so only an exercise the block would
  prescribe the same is offered: the same primary muscles, the same type, and for a compound
  the same `SuitsLowReps`. Past, started and skipped sessions keep theirs (except the session
  the swap is made from, while its exercise has no sets), and a deload reads a
  swapped slot's base sets by its order in the base week.
- **The literature moves a template only where it is clearly on the other side (D1).** The
  seated leg curl has a direct within-subject comparison; the incline curl's only one found
  regional differences, so it stays out of the templates.

Measurements from this round that contradicted the expectation, each recorded in its note:

1. The 486 / 58 / 70 and 1451 / 1454 above; the second came from review of #109, not from me.
2. **MEV 0 broke a rule that assumed a minimum.** The MRV-lowering branch asks whether the week
   trained at least MEV; at zero that is always true, and three hard front-delt sets lowered MRV
   from 10 to 5 in five weeks. Found by review of #109.
3. **The first calibration would have crashed the workout screen for every session.** `Include`
   from week to block and back to its weeks is a cycle EF rejects in a no-tracking query. The
   service test written for the flag caught it, before the live check.
4. **Two queries could not run on the harness at all.** `SelectMany` over an exercise's muscles
   translates to APPLY, which SQLite lacks; the volume limits and the weekly target resolver
   were rewritten as equivalent joins. A harness only covers what it can execute.
5. **"A higher calibration becomes the next start" was false** whenever it stands more than 5%
   above the next best estimate (with at least three estimates on file): the baseline's outlier rule sets it aside. Written into the
   guide, the screen and the domain comment first; corrected after review of #110.
6. **The inverse hypertrophy block does not end at RIR 0.** `Periodization.MinRir` is 1, so it
   ends at 8-12 at RIR 1 and cannot be calibrated, like the flat block. My expectation; a test
   found it.
7. **Rules keyed on (day, exercise) did not survive the exercise changing.** After a swap the
   deload could not find the slot's base sets and fell back to the derivation rounds 10 and 14
   had replaced; found by review of #111.
8. **#108's first version tested the card against a function progression never calls.**
   `RepsToEarnStep` had no production caller; progression measures the climb to the next weight
   on the rack, and off the step grid the two disagreed. Found by review of #108.

Process notes:

- **A revert measurement can silently measure nothing.** With the API preview running, the DLL
  was locked, `dotnet test` failed to build, and five "measurements" printed no test results
  at all. Stop the API before building, and read the build line before believing a count.
- **Two reviews hit the usage limit mid-run** and were resumed rather than restarted; a third
  ran for two hours on experiments until asked to report. Give a review agent a time to report
  in.
- **Many files are CRLF and some carry a BOM;** exact-string edits from a script failed until the
  script normalised line endings and wrote them back as found.

**Round 18 — the history becomes something that can be corrected and looked at.** A review of the app
for daily use; the plan for rounds 18 to 20 is in
[`docs/plan-runde-18-20.md`](docs/plan-runde-18-20.md) (#116), with the open decisions answered in it.

| Change | PR |
|---|---|
| `SessionService.CompleteAsync` split into named steps, no change in behaviour | #117 |
| A finished workout can be corrected while nothing has been built on its sets | #118 |
| A training history across every plan and block | #119 |
| Tonnage and sets by calendar week across every plan and block | #120 |

Sequential, each merged before the next branched. 930 → 1378 tests on the server, 213 → 258 on the
client.

The finding that shaped the round: **the method to be split had no test that called it.** Nothing
in the suite ran `SessionService.CompleteAsync`, so the first thing written was five tests that
record what it does, run against the *original* service from `main` in a temporary worktree, and
only then against the split one. The correction in #118 reuses the same steps that complete a
workout, and undoes exactly what they wrote.

Decisions worth keeping:

- **A correction is possible while the next workout of the same day is still planned.** After that its
  load was computed from these sets (started) or the week was closed without it (skipped). The last
  workout of a block has no next workout to hand its target to, so there the window is open only while
  the next block has not been generated, because generating it spends the estimates.
- **Old workouts are corrected as history only.** Workouts finished before the change (425 in the
  development database) have no completion time and no link to their estimate, so editing them changes
  the record and what reads it, and recomputes nothing. The owner chose this.
- **The volume limits keep what each week moved them by** (`VolumeLandmarkChange`), because
  `UserVolumeLandmark` holds only the current value. Undoing a week is exact for the last counted
  week and always lands on an *allowed* band for earlier ones, not necessarily the same numbers.
- **The history is by calendar week, not week of the block.** Blocks are 4 or 6 weeks and do not start
  on the same day, so "week 3" of two blocks cannot be put side by side. A set belongs to the week it
  was lifted in.
- **A date that is not known is not shown as one.** `HistoryDate` takes the last set or the
  completion time, whichever came first (until #188 completion won, and a workout finished the next day was
  dated a day late), then the date the plan gave the workout, then the week of the block, and the last two
  are marked `dateKnown: false`.

Measurements: a skipped workout showed up *in the future* in the live history, because the date derived
from the plan was later than today; a test written for the page-size overflow passed for the old logic
(a page of 100 million overflows into a positive int, and only about 42.9 million overflows negative);
and the muscle picker on the analytics screen showed "Tonaža" while the rows showed sets of a muscle,
the `[value]` trap that `profile-home.ts` already documents, once more.

**Round 19 — the app on a phone in the gym.** Five branches, each merged before the next, ending with
the one that touches every screen.

| Change | PR |
|---|---|
| Local HTTPS so a phone can reach the dev server (a CA kept outside the repository, a proxy instead of TLS on the API) | #121 |
| Installable: manifest, icons, and the screen stays on while a workout is in progress | #122 |
| Rest timer, plate calculator and warm-up suggestion on the workout screen | #123 |
| Notes on a workout and on an exercise | #124 |
| Dark theme, with a switch on the settings screen | #125 |

Server 1378 → 1413, client 258 → 425.

The finding that shaped the round: **the shape from rounds 9 and 12 came back on the client.** The wake
lock service had ten tests and the screen that is supposed to ask for it had none, so deleting the `effect` that
does so left the whole suite green; review found it, the service ended with eighteen tests after that pass,
and `workout-session.spec.ts` now exists.
The dark theme went further: it worked in the dev server and **not in a production build behind the CSP**,
because Angular inlines only the light tokens as critical CSS and loads the rest through
`<link media="print" onload=...>`, which `script-src 'self'` blocks. A read-only review found it and it was then reproduced by serving the
production build with the CSP header copied from `security-headers.conf` (nginx itself was not run: Docker was
unavailable); `inlineCritical` is off in the production build for that reason.

Decisions worth keeping:

- **No service worker.** There is no offline use, and a worker that caches nothing would only risk an old
  version staying on the phone. Whether Chrome offers "Install" without one was not checked on a device.
- **The wake lock is released after 15 minutes without a touch.** Nothing ends a workout by itself, and a
  phone put down on the last set would otherwise stay lit until the battery died.
- **The aids are computed on the client.** Plates and warm-up are display only, so no rule on the server
  reads them and there is no second copy to keep in agreement; when something on the server starts to
  depend on them, they move to `Domain/Algorithms`. The rest timer counts by wall clock, because a phone
  between sets is exactly where a browser slows `setInterval`.
- **A note on an exercise belongs to the exercise, not to the plan**, so it is shown at every workout of
  that exercise and a swap only changes which note is read. A note is not training data and goes through
  no part of the workout lifecycle.
- **Colours are tokens named for their role, not for their colour** (`--color-on-accent`, not "white"),
  because the same text sits on a light background in one theme and a dark one in the other. The light
  theme was measured unchanged: 3356 elements on eleven screens, 0 differences.

Measurements: the contrast table measured the wrong pair for a badge and two buttons and was green, and the
real screen read 1.49:1 in the dark theme; `--color-above` and `--color-optimal` had never existed, so every component using them
had always fallen back to its bright default; and the chart tooltip was light text on a background that is
light in dark mode. All three were found by measuring the rendered screen, not by the table.

**Round 20 — the training model.** From least decision to most, each item measured first.

| Change | PR |
|---|---|
| Add and remove an exercise in a running block | #126 |
| The lifter's own answer about fatigue as a fifth signal of the fatigue score | #127 |
| The back split into lats and upper back | #128 |
| Maintenance as a third goal | #129 |

Server 1413 → 1824 (96 of those are existing cases that now also run for the third goal), client 425 → 466.

The finding that shaped the round: **in every branch the review found something the author's own
measurements had walked past.** A late-added exercise was skipped when a planned deload was released
(restore found no base sets for it); the guide, the note and a code comment all said the reserve and a
confirmed answer cannot reach the advanced deload threshold alone, and they can; and the migration that
splits the back deleted the weekly `VolumeLandmarkChange` rows by cascade, so a workout corrected afterwards
would have been counted a second time; and a maintenance block built from a custom template still prescribed
a set to failure, because the calibration rule read the rep range and not the goal, while the guide said it
never does. In three of the four (#126, #128, #129) the code was right where it had been measured and wrong at a
place nobody had pointed at; in #127 the code was right and the claims about it (guide, note, a comment,
a test) were wrong.

Decisions worth keeping:

- **The prescription of an exercise is one function** (`ExercisePrescriptions.For`), used by the generator
  and by "add exercise", so the two cannot drift. Adding is refused in a block that had a fatigue deload,
  where the weeks no longer follow the block's schedule.
- **A reason for a refusal cannot depend on the error text**, because production sends none
  (`ProblemDetails.Detail` equals `Title`); it travels as data or is mapped from the status.
- **A subjective answer counts only when the previous week confirms it**, at weight 0.20 (the score now
  goes to 1.20). Without confirmation about 20-44% of blocks of a lifter who is progressing at MRV were deloaded
  falsely in the simulation (up to 50% at weight 0.25, which was not built); with it about 5%. "Independent signals" is an assumption about the lifter
  there, not a property of the signal, and the simulation parameters for the answer are assumptions
  because the app had never collected it.
- **The back is two heads, not three.** Lats and upper back, MRV 15 each (RP: about 30 at four back
  sessions, half each); MEV 5 and MAV 9 are half of the old group and have no source. The spinal
  erectors are not a head because no landmark exists for them. The learned landmarks are translated, not
  copied: each head takes its own seed plus half of the old drift, rounded up.
- **Maintenance holds the load, aims at MEV and learns nothing.** 6-10 at three in reserve is the same
  bar as a hypertrophy block (by Epley reps plus reserve is 9 to 13 in both), the top of the range does
  not raise the load, and a week at MEV would otherwise lower MRV on tiredness that is not about training
  and lower MEV on strength that is only recovering. It never prescribes a calibration set to failure,
  whatever the range. The block is always flat and a maintenance plan repeats the block.

Measurements that contradicted the expectation:

1. **Adding the third goal broke only three tests**, all recorded lists over growth-block weeks; the other
   96 cases that enumerate the goal passed unchanged, which is how the audit of "every rule that reads the
   goal" was partly done. The recorded lists describe growth blocks and are limited to them.
2. **Two reverts left the suite green** (the progression flag when resuming after a deload, the
   generator's own model rule): the rule is applied at a second place that no test reaches. Both got
   tests, and one client revert showed a line to be redundant, so it was removed instead.
3. **The migration's rounding was described wrongly in its own note.** `ROUND(5 + drift / 2.0)` rounds half
   up, so only −1 goes to zero and every odd drift comes back one step higher on `Down`; the review
   caught the sentence and the cascade, and both were checked on a *copy* of the development database
   with synthetic rows, not on the development database itself.
4. **A late-added exercise has no row in the base week**, which the deload reads; the base sets come from
   the level when nothing else is known.
5. **A test of mine claimed the advanced threshold was the same as the intermediate one**, and the guide,
   the note and a code comment repeated it. The reserve and a confirmed answer reach 0.50 by themselves.

**Round 22 — signing out when idle, and the test report (PRs #173 to #205).** The owner's complaint from the phone (the app
opened signed in, on the last screen, days later) and a written test report of the live app. The table is in
[`docs/features/README.md`](docs/features/README.md) under "Posle objavljivanja". Left out by the owner's decision: undo for a
deleted set, rest-timer changes, a cap on session length, a manual deload, and reordering exercises during a workout.

| Part | PRs |
|---|---|
| Packages 10.0.16 and Dependabot for security updates only | #173 |
| Sign-out after one hour without use, on the phone; the server ends a login after four hours without a refresh (this replaces the 30 days of round 21) | #174 |
| Data accuracy: number fields, false personal records, a mistaken start, plan date and load bounds, exercise names | #175 to #179 |
| The workout screen: one component per exercise, typed weight, last time and a target per set, compact cards, a swap for today, a summary | #180 to #186 |
| Start and end of a plan, own exercises, exercises done for time, the trend menu | #187 to #193 |
| Serbian formats, texts and errors, titles and contrast, explanations in place | #194 to #198 |
| The training model: measured first (#199), then isolations at 8-12 and at most 4 or 5 sets (#200), two compounds for the advanced lifter and the deadlift at four sets (#201), the lifter's own template followed by default (#202) | #199 to #202 |
| A flaky mail test | #203 |
| One percent off a load derived from a maximum for every set after the first | #205 |

The finding that shaped the training part: **a rule that patches a symptom is found wrong once per review.** Isolations at 8-12
began to take their load from the estimated maximum, and an 8 kg lateral raise became 10 kg without being earned. The first fix was
a special case for light loads, and three reviews in a row found a place it did not reach. The cause was one line: the load a
maximum allows was rounded to the *nearest* step, so half the time it was rounded past what the maximum allows. It is rounded down
now, for every exercise, and the special case is gone.

Decisions worth keeping:

- **A load derived from a maximum is rounded down; a load that was earned stands next to it.** Three loads survive
  the rounding (`NextWeekLoad.StandingLoad`): one lifted between two steps, while the maximum allows it; a step progression just
  gave, unless the next week asks for more reps or more reserve or the step came from a narrow range (5x5, 3-4); and a load
  waiting for a skipped workout, on the same condition, unless the lifter has typed a newer maximum.
- **A set limit is written on the plan, not read from the rule**, so a running block keeps the one it was made with. Null means
  no limit; the first version wrote six into old rows, and that is not the same thing.
- **A choice is remembered, not inferred.** Whether the lifter had chosen a set allocation was guessed from the value being equal
  to the suggestion, and the choice was lost on the way through a maintenance block. It now lives on the wizard block.
- **A suggestion depends on the goal.** Following the lifter's own template is the default, except for maintenance, which comes
  down to MEV only through balancing (96 sets a week against 66 on a copy of Upper/Lower).
- **Advanced lifters get two compounds in every block**, against the handbook. With one, Upper/Lower never rowed, and 418
  muscle-weeks of the built-in hypertrophy templates were short of MEV or empty; with two, 224.

Measurements and mistakes from this round worth remembering:

1. **Reverting each rule one at a time found rules no test held** in several of the training branches, and once a test that passed for the
   wrong reason: a workout finished without a single set counts as skipped, so the test never reached its code.
2. **A script that rewrote a test file deleted a neighbouring test** (the one that days of a template open with different lifts).
   Every test was green; a reviewer compared the list of test names with `main`. Do that after any scripted edit of tests.
3. **A failed build keeps the old binaries**, and `dotnet test --no-build` then reports on them. Read the build line first.
4. **The report's own remedy for a heavy first week did not survive measurement.** "One step lighter for four or more sets" changes
   nothing in a linear block and takes too much off a machine or a dumbbell. An allowance of 1% per set, wherever the load
   comes from a maximum, works on all of them and is what was built (#205, `docs/simulations/set_fatigue`); stepping up on the
   average of the sets instead of all of them changes almost nothing and was not.
5. **An allowance applied one way is a ratchet.** The first version took 1% per set off the load and read the maximum back from
   those sets as if each had been fresh, so a lifter who logged exactly what the form offers went from 95 to 72.5 kg in a year.
   The simulated lifter, who logs what they can really do, never showed it; review did. The first repair counted each set by its own
   number and was a ratchet twice more: down for whoever did a set fewer (balancing asks for that itself), up in a block that adds
   a set to the same load. Its test hid the second behind one maximum on one step. The next review found a third, older than the
   allowance: a load is rounded down, the loss was read back into the maximum, and a plan that alternates goals (the default) kept
   losing. Keeping the known maximum instead then kept one that was too high, until any later workout that says less was made to end
   it. The two directions are now exact inverses (`SetFatigue`, `PlanningMaximum`), the record keeps a planning value next to
   the shown one, and a test runs three years of blocks over goals, maxima, steps and habits. Simulate the lifter who
   confirms the defaults, not only the honest one, and simulate the plan the wizard proposes.

Deliberately **out of scope**: i18n, undulating periodization,
opening the app with no network (new sets wait on the phone and are sent later; installing to the home screen exists since round 19), changing an already-generated block's periodization model, and peaking (a
fourth goal after maintenance, which was the one chosen). Email was on this list until #138 added address confirmation and password reset over SMTP.
The dark theme that used to be on this list was built in round 19.
