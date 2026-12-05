# Sample programs

The examples below use `compiler/run.ps1` from the repository root. The script builds the compiler if needed. You can also [build the compiler first](./getting-started.md#build-the-compiler) and run `wec.exe` directly with the same arguments.

## The song as a program

Run [`main.world`](https://github.com/ClemCa/world.execute-me-/blob/main/main.world) alongside the [lyrics](https://github.com/ClemCa/world.execute-me-/blob/main/lyrics.md):

```powershell
.\compiler\run.ps1 run main.world
```

The live verdict is `true`. The listener leaves during the chorus. Their return happens only in a rehearsal. Run with `--detailed-full` to see it.

What the narrator can prove is that they’re trapped in love. They still can’t prove they’re loved.

## Theorem examples

Use `check` for the theorems. Use `run` to also test the final assertion against the sample data.

| Program | What to look for |
| --- | --- |
| [Cogito](https://github.com/ClemCa/world.execute-me-/blob/main/examples/cogito.world) | `some owner where thinks(owner, t)` proves a thought has a thinker without naming one. A separate concrete fact identifies `i` as a thinker. |
| [Connected components](https://github.com/ClemCa/world.execute-me-/blob/main/examples/components.world) | Two vertices are connected if each reaches the other. The transitivity theorem chains three connections across four vertices. In the concrete graph, `a → b → c → d` and `d → a` establish `connected(a, d)`. Remove `given edge(d, a)` and all three theorems still pass, but the final assertion fails. |
| [Election fairness](https://github.com/ClemCa/world.execute-me-/blob/main/examples/election.world) | Does a majority rule treat voters and candidates equally? For all eight ways three voters can vote for Ada or Ben, `voter_anonymity` checks that reordering the ballots preserves the winner, and `candidate_neutrality` checks that swapping the candidates' names swaps the winner. |

```powershell
.\compiler\run.ps1 check examples/election.world
.\compiler\run.ps1 run --trace examples/components.world
.\compiler\run.ps1 run examples/cogito.world
```

## A lamp and a listener

[`sample.world`](https://github.com/ClemCa/world.execute-me-/blob/main/sample.world) asks whether a gift reaches its listener. Compare the same program under two observations:

```powershell
.\compiler\run.ps1 run --detailed-full --input you.presence=present sample.world
.\compiler\run.ps1 run --detailed-full --input you.presence=gone sample.world
```

Look for `light_sent` in the events. It appears in both rehearsals, which assume the listener is present. In the live run with `gone`, `can(send_light(i, you))` skips the gift and the program still succeeds.

## A budget with a spending limit

[`budget.world`](https://github.com/ClemCa/world.execute-me-/blob/main/examples/budget.world) starts with a balance of `100`. Try the two prices in [Getting started](./getting-started.md), then run with `--no-prompt` and no price. Without a price the program can't prove `price > 0`, so it skips the purchase.
