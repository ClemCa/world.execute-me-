# World syntax

[`grammar.ct`](grammar.ct) is the source grammar. [`sample.world`](sample.world)
is the small language example; [`main.world`](main.world) applies the same
language to the song. [`draft.md`](draft.md) records earlier designs.

The language distinguishes what the world **supplies**, what **follows** from
it, and what an actor **does**. A claim checks the result; it cannot supply its
own evidence.

## World definitions and proofs

A file may start with one `world name:` block. It describes the starting
world; it is not a timeline. A `relation` declares positional roles. A
`given` tuple supplies evidence; merely declaring a role or naming a
participant does not prove existence. `exists(x)` is built in: an established
tuple witnesses each of its participants.

```world
world mind:
    relation thinks(thinker, thought)
    given thinks(i, doubt)

    theorem cogito(person, t):
        given thinks(person, t)
        prove exists(person)

claim(thinks(i, doubt) and exists(i))
```

Inside a world, `rule` also accepts a conjunction of relation applications
implying a relation application. Its parameters are variables, all bound by
premises. Positive rules add tuples until no new tuple follows. A cycle
without a base does not prove itself. With no value-generating operations,
even mutually recursive relations have finite closure. Action cycles are
checked separately. A closed group of parameterless actions using only calls,
`when`/`requires` tests on slots, `switch`, and `emit` can be checked as a
finite state machine. The checker explores each possible entry valuation
of its referenced slots. Re-entering an active call with the same valuation
indicates a conditional loop; a failed requirement or switch stops that path,
while a false `when` skips its body. Unsupported effects, probes or analysis limits in a recursive
group produce “termination not proved”, not a claim that the program loops.
The checker also accepts recursive action groups that strictly consume direct
relationship evidence: no reachable action adds a tuple, and every recursive
cycle must pass a successful `remove` before descending. This proof uses
the number of direct tuples, not the number of derived paths.

`wec check` checks each relational theorem **without the world's example
givens**: its parameters stand for arbitrary participants, and its local
`given` lines supply the premises. `prove some x where thinks(x, t)` asks
for a witness rather than a specific name. A successful symbolic derivation
is valid under substitution, not just for the participants in the example.
This is a positive implication fragment, not an induction or counting prover.
An optional `cases vote: ada | ben` inside a theorem restricts that parameter
to a finite domain. The checker must discharge the goal for **every**
combination of the listed cases. Parameters without `cases` remain arbitrary.

A rule may require an unnamed participant, e.g.
`thought(t) => some owner where thinks(owner, t)`. The compiler uses an
anonymous witness; this does not identify the owner as `i`. Recursive
relations may reuse existing participants but must not feed newly generated
witnesses back around a dependency cycle. The build rejects such cycles
conservatively, including indirect paths through `exists`.

Inside `world`, an `entity i:` record can contain `is private`, `has light`,
`slot current: AC | DC = AC`, or `input presence: present | gone`. These lower
to ordinary starting facts and qualified cell paths. Declaring the entity
explicitly supplies `exists(i)`.

`add edge(a, b)` inserts a direct relationship; `remove edge(a, b)` removes
direct evidence only. Removing an absent or solely derived tuple fails.
Both recompute relation closure in the current world and obey ordinary action
atomicity and rehearsal isolation. Detailed output lists the resulting
`relationships` separately from unary facts.

## Starting facts and cells

```world
given i is lamp
given i has light
given you is shell

slot i.current: AC | DC = AC
slot i.gender: F | M = unknown
input you.presence: present | gone
```

- `given` loads a starting fact. `is` describes something; `has` names a
  property. Neither is a statement you can execute later.
- `= unknown` leaves a slot without an initial value. It reports `null` and
  proves neither `is F` nor `is not F` until assigned. Use
  `switch i.gender from unknown to F` for the first assignment. Subsequent
  switches must match the current value. If `unknown` is explicitly listed
  in the domain, it remains an ordinary value instead.
- `slot` declares one mutable value in a finite set. `input` declares a
  read-only observation supplied by the caller. Until supplied, its value is
  unknown, not false or `gone`. Pass observations to `wec run` with
  `--input you.presence=present` (one `--input` per observation).
- A dotted name is a path: `i.current` and `i.vision` are different even though
  both belong to `i`. Ordinary descriptions such as `i is lamp` are not slots:
  several descriptions can coexist unless one explicitly negates another.
- Rules, actions, and initial state declarations belong at the top level and
  are loaded before the first live statement. `me`, `i`, and `you` are distinct
  names; writing about `i` does not change `me`.

## Rules and claims

```world
rule warmth_of(x):
    x is lamp and x.current is AC => x has warmth

claim(i has warmth)
switch i.current from AC to DC
claim(i.current is DC and i.current is not AC)
```

A rule is a named, read-only implication. It has one implication line; its
parameters stand for the first component of a subject path (`x` or `x.current`).
Each parameter must appear on the left. Left-hand facts are joined with `and`.
The right-hand side is a fact about the resulting subject, not an assignment to
a slot or input. Rules can use facts proved by other rules. They only support
their conclusions while the premises hold in the current world. Switching off
AC removes this rule's support for warmth, not every other possible support.

`claim(...)` checks a condition where it appears. An unproved claim fails; it
stops the current run or rehearsal without asserting the opposite or editing
the world. `when condition:` runs its
body in the current world only when the condition is proved. Conditions combine
facts and `can(...)` tests with `and` and `or` (`and` binds more tightly).
`is not` and `has not` test explicit negation; for a known slot or input, a
different value also proves `is not`. Missing evidence is not negation.

## Actions

```world
action purr(actor, listener):
    requires actor is tabby_cat
    requires listener.presence is present
    emit purr_for(actor, listener)

when can(purr(i, you)):
    purr(i, you)
```

`requires` lines go before effects. Effects include `switch`, `emit`, transfers,
action calls, and effects guarded by `when`.
`can(...)` checks the same proposed change as an actual call, without committing
any state changes or events. An action call either commits its whole change or
fails, including changes made by nested calls. `emit` records an event, not a
fact. `purr_for(i, you)` is something `i` did; it does not establish that `you`
enjoyed it.

`switch path from old to new` updates a mutable slot only if its current value
is `old` and `new` belongs to the slot's domain. The outgoing value can appear
in the trace but is no longer current. Neither `switch` nor an action can
overwrite an input.

Built-in transfers name their payload at the point of use:

```world
when can(i grant you carrying circumference):
    i grant you carrying circumference
```

The source must have the named property. If either participant has a declared
`presence` path, it must be known to be `present`. Other participants are
available by default. The verbs differ:

| Verb | Effect |
| --- | --- |
| `give` | Move a held property. It must be removable from the source; a property the source would still derive cannot be given away. |
| `grant` | Copy a property as a new independent fact, retaining the source's evidence. |
| `share` | Let the recipient see the source's property while the source has it, without creating an independent copy. |

A share can become active again if the source regains the property. A transfer
to oneself still checks presence and possession but makes no change.

## Timelines, rehearsals, and repetition

A **world** is the current state and its evidence. A **timeline** is an
execution with its own world, event history, and verdict. The program starts
on the live timeline. Each `suppose` starts an anonymous child timeline,
called a **hypothetical** or **rehearsal**. Its premise is an assumption in
that child, not a conclusion established in its parent.

Indentation alone does not start a timeline. `when` tests existing evidence:
if its body runs, its changes, events, and any failure belong to the enclosing
timeline. A skipped `when` produces no alternative history. `repeat` and
ordinary action calls also stay on the enclosing timeline. An action's
atomic changes and a `can(...)` probe do not produce a rehearsal verdict.

```world
suppose i is circle:
    suppose you.presence is present:
        i grant you carrying circumference
        claim(you has circumference)
```

`suppose` runs a separate world based on the current one. A slot or input
premise must name a concrete value with `is`; it replaces the value locally.
An ordinary fact premise adds local evidence
and can conflict with existing evidence. The branch keeps its outcomes in its
own trace, even if it fails. No facts, changes, or events become live at the end
of the rehearsal. Use `when` instead when the condition needs to hold live.

`repeat 4:` runs a body four times against the same current world (or the same
rehearsal, if nested there). Changes remain for the next pass. Emitting the
same event four times records four occurrences, not four proofs of a fact.

## Collapse and recovery

A terminal `recover reason(args):` belongs directly inside `suppose` or at
file scope for the live timeline. For example:

```world
action challenge(sender, listener, argument):
    raise illegal_argument(sender, listener, argument) when argument is command
    emit challenged(sender, listener, argument)

suppose instruction is command:
    challenge(you, i, instruction)
    recover illegal_argument(you, i, instruction):
        claim(raised(illegal_argument(you, i, instruction)))
```

`raise` is a domain exception, unconditional unless guarded by `when`.
The resolved name and positional values must match the clause exactly.
An exception stops that timeline as **unproven**. Recovery runs separately
from the timeline's entry state (before a hypothetical premise), with the
exception as evidence for `raised(...)`. It inherits neither the abandoned
changes nor the events; the original history remains inspectable. Its verdict
does not replace the original. A child exception never triggers a parent's
recovery. Ordinary check errors, failed claims, and `can` probes do not
trigger recovery. A recovery cannot recover its own failure.

## Source layout and scope

- A trailing `:` opens an indented block. Each statement fits on one physical
  line; `;` can separate statements and is optional at the end of a line.
  A block header must be the last statement on its line. Files end with a line
  break.
- `//` starts a comment. Names use ASCII letters, digits, and underscores and
  start with a letter or underscore. Keywords are reserved. Values are names or
  non-negative integers (leading zeroes don't change the value). `repeat` counts
  range from zero to 2,147,483,647.
- Action and event arguments are positional. An action parameter can be used
  in an effect or as the first component of a path. Rules do not call actions.
- The old `assert`, `if`, claim blocks, implicit carry, and `permanent` syntax
  are not part of this grammar. Proof labels, forcing and retracting proofs,
  delayed delivery, and implicit promotion between worlds remain design
  questions, not hidden behavior of the new constructs.
