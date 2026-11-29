# AGENTS.md

> **Generated, not written by the maintainer.** Rebuilt from evidence in the tree after the
> original was removed. Check anything here against the code before relying on it.

## What d47 is

Directive 47 — a voice companion for Elite Dangerous on Windows 11. Reads the journal Elite
already writes, answers out loud, renders one panel to a desktop window and a SteamVR overlay.
MIT code; Frontier game data under their media-usage rules (`LICENSE`, `NOTICE`). Product docs:
`docs/index.md`.


## Writing style

Mannered prose substitutes metaphor and flourish for direct statement. Instead
of "a parameter worth varying," the mannered writer produces "a dial worth
turning." Instead of "this point still matters," they write "this point earns
its keep." The phrases exist to display the writer, not to convey the idea,
and readers can tell. That is why mannered prose irritates: it makes the
reader work harder so the writer can perform. It is also imprecise. Metaphors
drag in connotations the writer did not choose and cannot control. The fix is
to say what you mean. When a literal phrase is available, use it.

Apply this to comments, commit messages, docstrings, and any prose you write
— not to code identifiers or established technical terms.

## When to stop

Keep going when a step needs no input. Stop first before anything that leaves this checkout: a
push, a GitHub write, the installed app's `data\` folder, or files outside the repo.

## Build and test

```
dotnet build d47.slnx -c Debug      # clean: 0 warnings, 0 errors
dotnet test  d47.slnx -c Debug      # the whole suite; a release gate, not a working loop

dotnet test tests/D47.Core.Tests --filter "FullyQualifiedName~Ticking&Category!=Integration&Category!=Gate"   # the working loop
dotnet test tests/D47.App.Tests --filter "Category=Gate"               # App gates that read source
```

During issue work, run area-filtered unit tests (each under a second), the integration tests the
change affects, and the gate filters. An unfiltered `D47.App.Tests` run is part of the release gate.
A git pre-commit hook (`.githooks/pre-commit`) refuses a commit unless `python tools/check-commit.py` has found no conflict markers in the staged diff and passed the Debug build and both `Category=Gate` filters against the staged tree; the script records `git write-tree` in a per-worktree stamp and the hook compares it. Stage, run the script, then commit; staging anything more needs another run. A new clone sets `git config core.hooksPath .githooks`.
When fixing a failing test, never weaken it: deleting it, skipping it, loosening an assertion or widening a tolerance ships the defect. If the test makes a wrong claim, name the claim and say why it is wrong before changing it. A test that fails in a larger run and passes alone is shared state or ordering; report it, do not call it green. In issue work, a single failure outside the change that three reruns of the same command do not repeat is filed as a `bug` issue and does not block the commit or the merge (`/issue-worker`, **When a test fails once**). The release gate has no such exception.
A unit test does not cross a process boundary or touch the file system; an integration test does either. Integration tests carry `[Trait("Category", "Integration")]`; `Category=Gate` tests count as integration.

- Every project has a committed `packages.lock.json`. A `PackageReference` change also changes that
  project's lock file (restore rewrites it), and both are committed together. GitHub Actions restores
  in locked mode and fails on a mismatch; `nuget.config` allows nuget.org only.
- `global.json` pins the SDK exactly (`rollForward: disable`) because the suite runs partly here
  and partly on the runner and the two must agree on a toolchain.
- **`TreatWarningsAsErrors`** is on (`Directory.Build.props`). A warning is a build break. There is
  no `#pragma warning disable` or `SuppressMessage` in `src/`; adding the first one is a
  deliberate act.
- xunit v3. `D47.Core.Tests` also references `Microsoft.CodeAnalysis.CSharp`: one gate reads
  source with the compiler because grep under-reported it (#270).

`src/D47.Core/D47.Core.csproj:75` embeds `..\..\CHANGELOG.md` as `D47.Core.Changelog`, read by
the About dialog. The changelog is a changelog: nothing in the release chain parses it.

## The layering rule

- **`D47.Core` depends on nothing** but `Microsoft.Extensions.Logging.Abstractions` and
  `System.Security.Cryptography.ProtectedData`. No UI, no audio hardware, no vendor SDK.
- **Each spoke references only Core** — `D47.Audio`, `D47.Knowledge`, `D47.Llm`, `D47.Modules`,
  `D47.Stt`, `D47.Tts`, `D47.Vr`. No spoke references another spoke.
- **`D47.App` references all eight** and is the only place they meet.

Enforced by `tests/D47.Core.Tests/CoreDependencyTests.cs`, which reflects over referenced
assembly names and fails on `Avalonia`, `Vortice`, `NAudio`, `Whisper`, `MeCab`, `Anthropic`, `OpenAI`,
`ModelContextProtocol` or `Serilog.Sinks`. The rule is what makes the headless replay harness possible: break it and game
logic can no longer run against journal fixtures with no game, device or network.

## The tick discipline

`src/D47.Core/Ticking/TickLoop.cs` owns no thread and reads no clock — the caller supplies the
time. `src/D47.App/Ticking/TickDriver.cs` drives it at 100 ms on a dedicated background thread,
not the pool. `JournalReader` follows the same rule.

1. **A tick is synchronous and must not block.** All subscribers share one thread; one that waits
   on the network stalls push-to-talk and every callout behind it. Awaitable work goes to the
   thread pool through a queue.
2. **Registration order matters.** The journal is polled before anything reading game
   state.
3. **A throwing subscriber is caught, logged and skipped**, reporting throttled after the first.

## Trust levels

`Capabilities.ToolCaller` distinguishes `Commander` from `Model`. A protected tool is reachable
by the keyword router, the panel and a hotkey, and refused to the LLM. Trust is a property of the
caller, not the modality. `TurnLoop` tries `MatchSetting`, then
`MatchToolCommand`, then `Match` — all model-free — and reaches the LLM only if none match.

## Two properties worth knowing

**Egress is disclosed, not promised.** `Configuration/EgressDisclosure.cs` states what each setting
sends and where, computed from live settings; `get_data_egress` and the **Privacy and egress**
panel section answer from it rather than from documentation. A new destination means a new
disclosure entry.

**No elevation.** `installer/d47.iss` uses `PrivilegesRequired=lowest` and installs per-user to a
fixed unversioned `%LOCALAPPDATA%\Programs\d47`, because `data\` lives beside the exe.

Secrets are DPAPI-protected (`Configuration/SecretStore.cs`): `Names` exposes key names only,
`TryGet` is the sole read path, call sites read through lazy accessors rather than holding a key.
Provider error paths parse the structured `error.message` field rather than logging a raw
response body.

## House conventions

### Comments and doc comments are terse

State what the code does and any constraint a caller must respect. Nothing else.

- **No decision logs.** Do not record why an alternative was rejected, what the design used to be,
  or which comment this one replaces.
- **No historical commentary.** "This used to…", "no longer…", "the previous approach…" — cut it.
  The code describes the present.
- **Minimal doc comments.** One line on a public member where the name is not enough. Skip
  `<param>`/`<returns>` that only restate the signature.
- **Issue numbers only where they carry live information** — a gate, a workaround still in force.
  Not as provenance for every line.

The tree was converted to this style in one pass: doc comments reduced to a single statement,
rationale paragraphs and historical commentary removed, `.csproj` decision logs deleted. Some
rationale was lost with them. If a constraint is subtle enough that it needs explaining, prefer a
test that fails when it is broken over a paragraph saying not to.

### Generated data is generated

`tools/gen-*.py` produce `src/D47.Core/Knowledge/*.tsv` and
`src/D47.Core/Journal/MaterialGrades.g.cs`. Not part of the build, never run by CI; re-run by
hand when Frontier changes game data. Edit the generator, not the table.

### Documentation structure is part of the build

`D47.Core.csproj` embeds `docs/capabilities/*.md` and `docs/*.md` as resources;
`Core.Help.HelpLibrary` parses them into the in-app help panel, taking the first `d47-eli5` band.
`tests/D47.Core.Tests/DocumentationGateTests.cs` fails the build when a registered capability has
no page, when a page quotes no real code block, or when a page does not quote the capability's
current tool schema.

### The design comes from the design system

The source of truth for the look is the **Directive 47** design system artifact
(https://claude.ai/code/artifact/60936446-dcb6-48f4-81b0-b33dea16afa0). The app is built to match
it, and where the two disagree on look, the design system is right. Behaviour, strings and data
come from the code.

The design system is canonical the way a written specification is, and it changes when the design
changes, not after the code does. When a design is accepted, its card and rules go into the design
system at that point, before any of it is built. When implementation finds that something in the
design system does not work and changes the look, the design system is changed in the same piece of
work as the code.

`design/system/` is a read-only snapshot pulled on 2026-09-26 and older than the artifact. Do not edit
it. An agent without claude.ai access uses it as its nearest reference.

### Vendored code is not edited

`src/D47.Vr/vendor/openvr_api.cs` is vendored and pinned by a version-constant test.

## Release and deployment

- **The asset contract.** `src/D47.App/Updates/UpdateChecker.cs` hardcodes `d47.zip` and
  `d47.zip.sha256`. Every install in the field polls for those exact names; renaming either
  breaks updates silently, with no error anywhere.
