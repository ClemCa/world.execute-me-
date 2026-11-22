# World syntax

[`grammar.ct`](grammar.ct) is the source grammar. [`sample.world`](sample.world)
is the small language example; [`main.world`](main.world) applies the same
language to the song. [`draft.md`](draft.md) records earlier designs.

The language distinguishes what the world **supplies**, what **follows** from
it, and what an actor **does**. A claim checks the result; it cannot supply its
own evidence.

## Initial state

```world
given i is lamp
given i has light
given you is shell

slot i.current: AC | DC = AC
input you.presence: present | gone
```

- `given` loads a starting fact. `is` describes something; `has` names a
  property. Neither is a statement you can execute later.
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

`requires` lines go before effects. Effects are `switch`, `emit`, transfers, or
calls to other actions; action definitions cannot depend on themselves.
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

## Rehearsals and repetition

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
