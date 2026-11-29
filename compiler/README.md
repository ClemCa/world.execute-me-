# World compiler

`wec` parses, checks, and runs programs in the language described in
[`syntax.md`](../syntax.md). [`sample.world`](../sample.world) is the small
working example; [`main.world`](../main.world) is the song interpretation.

[`examples/cogito.world`](../examples/cogito.world) checks existence from
ownership, [`examples/components.world`](../examples/components.world) checks
mutual reachability, and [`examples/election.world`](../examples/election.world)
checks fairness properties for three-ballot majority and a two-ballot tie. `check`
discharges the theorem goals. `run` also tests the concrete starting data.

## Build and run

From the repository root, with the .NET 10 SDK:

```powershell
dotnet build compiler\WorldCompiler.csproj -c Release
.\compiler\run.ps1 check main.world
.\compiler\run.ps1 run --detailed-full --trace --input you.presence=present sample.world
.\compiler\tests.ps1
```

`run.ps1` resolves the 8.3 short path on Windows: CoreCLR rejects application
paths containing `;`, and this repository's folder name ends with one. It builds
if the executable is missing; rebuild explicitly after changing the compiler or
grammar.

## Commands

| Command | Result |
| --- | --- |
| `check <file>` | Parses and checks declarations, scopes, types of slot values, and calls. |
| `ast <file>` | Prints the parsed program for debugging. |
| `run <file>` | Prints the live verdict (`true`, `false`, `error`, or `unproven`) and, when present, a separate recovery verdict. |
| `run --input path=value <file>` | Supplies a declared observation; repeat for additional inputs. |
| `run --detailed <file>` | JSON: verdict, current slot and input values (`null` for an unassigned slot or an omitted input), ordinary facts, and live events. |
| `run --detailed-full <file>` | Detailed JSON plus separate results for rehearsals, including failed ones. |
| `run --trace <file>` | Writes an execution trace and evidence for checks to stderr. |

A failed live `claim` yields `false`; a failed live action yields `error`. Both
return a nonzero exit status. A failed rehearsal is reported locally and does
not change the live verdict. Invalid input options are usage errors.

A live `raise` yields `unproven` and exit code 1 even if its recovery succeeds.
This is intentional in `main.world`: inspect `recovery.events` for the Bridge
and Outro. Detailed output keeps the original and recovery histories separate.

## Implementation

1. `Syntax.cs` parses physical lines with ClemToken and [`grammar.ct`](../grammar.ct).
2. `AstBuilder.cs` builds the AST and nests blocks by indentation.
3. `Checker.cs` validates declarations and actions and lowers named rules.
4. `World.cs` tracks held facts, cells and share links, and recomputes derived
   evidence when the state changes.
5. `Evaluator.cs` stages actions on a scratch world, commits successful changes
   together, and keeps each rehearsal's world and events separate from its parent.
