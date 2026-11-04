# Compiler bootstrap

`wec` parses, checks, and runs programs written in the language drafted in
`../syntax.md` against the semantics in `../draft.md`.

## Layout

| Path | Purpose |
| --- | --- |
| `WorldCompiler.csproj` | `net10.0` console project, binary name `wec`. |
| `Program.cs` | CLI: `check`, `ast`, `run`. |
| `Syntax.cs` | Per-line ClemToken parsing; collects syntax diagnostics. |
| `Ast.cs` | Token-free AST records. |
| `AstBuilder.cs` | Parse tree to AST; nests blocks by captured indentation. |
| `AstDump.cs` | `ast` printer. |
| `Checker.cs` | Static names, links, and call-shape checks. |
| `ClaimKey.cs` | Canonical claim spelling and negation. |
| `World.cs` | Layers, truths, removals, isolation, fusion, permanents, promotion. |
| `Evaluator.cs` | Tree-walking runtime and verdict. |
| `Diagnostics.cs` | Collected line/column problems. |
| `lib/ClemToken.dll` | Vendored ClemToken **1.8.3** managed library. |

## Build and run

```powershell
dotnet build compiler\WorldCompiler.csproj
.\compiler\run.ps1 --version
.\compiler\run.ps1 check path\to\program.world
.\compiler\run.ps1 run --detailed path\to\program.world
```

Do not use `dotnet run` here: CoreCLR rejects an application path containing `;`,
and the repository folder name ends with one. `run.ps1` resolves the 8.3 short
path before launching.

## Commands

| Command | Result |
| --- | --- |
| `check <file>` | Parses and statically checks; prints the top-level statement count. |
| `ast <file>` | Prints the AST for shape debugging. |
| `run <file>` | Prints `world is true`, `world is false`, or `world is error`. |
| `run --detailed <file>` | Verdict plus top-level truths as JSON. |
| `run --detailed-full <file>` | Verdict plus every layer, status, premise, removal, isolation, fusion, and own truth. |
| `run --trace <file>` | Execution trace to stderr. |

## Pipeline

1. `SyntaxFile.Read` parses each physical line with `grammar.ct` and keeps the
   captured `indent` field.
2. `AstBuilder` nests statements by indentation column.
3. `Checker` rejects unbound names, missing link targets, and malformed calls.
4. `Evaluator` executes the module against `World` and returns a verdict.

## Runtime model

A layer is a scope with a parent, its own truths, local removals, premises,
isolation, fusions, and permanents. Lookup walks upward; a removal in a child
shadows a parent truth without mutating the parent.

- `claim(C):` runs its body, settles `C` when the body reaches its end, and
  promotes the layer's proofs to the nearest open ancestor.
- `if C:` assumes `C` locally, runs the body, and promotes everything except the
  assumption. A contradiction disproves the hypothesis and discards its subtree.
- `when C:` is a gate: it runs only if `C` is already proven, and never asserts
  `C`.
- `until C:` runs the body first, then tests `C`. Each pass is a fresh scope;
  truths and permanents carry forward, and a later pass wins where two passes
  conflict. A loop that does not terminate never promotes.
- `permanent name is value` declares state that survives loop passes. A bare
  claim `name is expression` on a declared permanent rebinds it; a claim about a
  permanent is judged against its current value, so asserting a different value
  contradicts the layer.
- `i give you`, `i grant you`, and `i share you` use the payload named by
  `i can <verb> <payload>` and the property `i has(<payload>)`.
- `assert`/bare claims assert; `retract` removes locally; `relate` records
  support; `contradict` disproves the scope only when both claims are held.
- A positive `and` claim asserts each part; an `or` claim is held as one fact.
  Negation is never inferred from absence: `not C` is true only when asserted.
- An unexpected error takes over its hypothesis; `expect error` absorbs it.
- Fusion makes properties mutual by lookup without merging identities.

`../sample.world` is the canonical sample: it runs to `world is true` and covers
claims and promotion, the three verbs, loops, both objections, isolation, fusion,
errors, retraction, statement edges, and functions. `../syntax.md` remains the
draft syntax manual; its first `ts` block is the same argument in sketch form.
