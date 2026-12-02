# `world.execute(me);` compiler

`wec` checks and runs [`world.execute(me);` programs](../syntax.md). Start with
[`sample.world`](../sample.world) to see how observations affect a run, or
follow the [song lyrics](../lyrics.md) through [`main.world`](../main.world).

## Run a program

From the repository root, with the .NET 10 SDK:

```powershell
dotnet build compiler\WorldCompiler.csproj -c Release
.\compiler\run.ps1 check sample.world
.\compiler\run.ps1 run --detailed-full --trace --input you.presence=present sample.world
```

The compiler bundles `compiler/lib/ClemToken.dll`. If you have security
concerns about using the bundled binary, you can rebuild it from the
[ClemToken source](https://github.com/ClemCa/ClemToken) and replace the DLL
before building the compiler.

Change the observation to `you.presence=gone`, or replace `--input ...` with
`--no-prompt` to leave it unknown. The rehearsal
assumes the listener is present and delivers the light in all three runs.
Only `present` lets the live action deliver the light. `check` proves the
sample's theorem that delivery implies receipt for any sender and listener.
During `run`, that same rule derives `received_light(you)` only in timelines
where a delivery actually occurs.

## Commands

| Command | Result |
| --- | --- |
| `check <file>` | Checks declarations, scopes, cell values, calls, and theorem goals without running the program. |
| `run <file>` | Checks the program and executes it against its starting evidence. Prints the live verdict and any separate recovery verdict. |
| `run --input path=value <file>` | Supplies a declared observation; repeat for additional inputs. |
| `run --no-prompt <file>` | Runs without asking for missing observations. |
| `run --detailed <file>` | JSON: verdict, state, facts, relationships, events, and any recovery. Lists and sets appear as arrays, records as objects, and scalar values (including numbers) as strings. An unassigned slot or omitted input appears as `null`. |
| `run --detailed-full <file>` | Detailed JSON plus separate results for rehearsals, including failed ones. |
| `run --trace <file>` | Writes an execution trace and evidence for checks to stderr. |
| `ast <file>` | Prints the parsed program for debugging. |

### Interactive inputs

With terminal input, `run` asks for each declared observation missing from
`--input` before execution. It shows the finite choices, `int` for a signed
whole number, or `float` for a finite decimal or exponent literal. It retries
after an invalid answer. Press Enter on an empty line to skip an observation.
End of input leaves all remaining observations unknown. Prompts go to stderr.

With redirected stdin or `--no-prompt`, `run` leaves missing observations
unknown. In either mode, an invalid explicit `--input` value exits with
a usage error.

## Read the verdict

A run that finishes without a live failure returns `true` (exit 0). An
unproved claim or contradictory evidence yields `false`, an execution failure
such as an invalid switch yields `error`, and a domain exception yields
`unproven` (all exit 1).
A failed rehearsal is reported locally and does not change the live verdict.
Invalid input options are usage errors (exit 2).

In `main.world`, the illegal argument stops a rehearsal. The song continues
on the live timeline and ends `true`. Use `--detailed-full` to see the
challenge and its recovery, or `--detailed` for the live events.

## Check a theorem

Use `check` to verify goals from their local premises without executing the
program. Use `run` to also test the concrete starting data.

- [`examples/cogito.world`](../examples/cogito.world): existence from ownership.
- [`examples/components.world`](../examples/components.world): mutual reachability.
- [`examples/election.world`](../examples/election.world): fairness properties
  for a three-ballot majority and a two-ballot tie.

## Compiler development

Run `.\compiler\tests.ps1` from the repository root after building.
`run.ps1` builds if the executable is missing. Rebuild explicitly after
changing the compiler or grammar. The script uses the Windows 8.3 short path
because CoreCLR rejects application paths containing `;`, and the
repository's folder name ends with one.

1. `Syntax.cs` parses physical lines with ClemToken and [`grammar.ct`](../grammar.ct).
2. `AstBuilder.cs` builds the AST and nests blocks by indentation.
3. `Checker.cs` validates declarations and actions and lowers named rules.
4. `World.cs` tracks held facts, cells, share links and verified conditional
    proofs, and recomputes derived evidence when the state changes.
5. `Evaluator.cs` stages actions on a scratch world, commits successful changes
    together, and verifies rehearsal claims against the parent's entry evidence
    and the rehearsal assumptions before publishing conditional proofs.
