# `world.execute(me);` syntax

New to `world.execute(me);`? Start with the [documentation site and local preview instructions](website/README.md) or read the [first-program tutorial](website/docs/getting-started.md).

The language is inspired by the song [*world.execute(me);*](lyrics.md).
The lyrics ask what would follow if the narrator were a circle, what the
narrator can give, and what changes when their current switches from AC to DC.
The language gives those questions different constructs.

A program describes what is known, what follows from it, and what can change.
`given` states a fact, `slot` declares mutable state, and `input` declares an
observation the caller can supply. A `rule` derives evidence from what
currently holds. Effects such as `switch` and action calls change the world.
A `claim` checks for evidence at the point where it runs; it cannot supply
its own evidence.

```world
given i is lamp
slot i.current: AC | DC = AC

rule warmth_of(x):
    x is lamp and x.current is AC => x has warmth

claim(i has warmth)
switch i.current from AC to DC
claim(i.current is DC and i.current is not AC)
```

The first claim succeeds because the lamp is on AC. The switch removes the
rule's support for warmth, and the last claim checks the new current. To
follow the lyrics through the full program, read [`main.world`](main.world)
alongside [`lyrics.md`](lyrics.md). In the smaller [`sample.world`](sample.world),
a lamp rehearses giving away its light and can make the gift live only if
the listener is observed to be present. Its theorem proves that a recorded
delivery establishes receipt for any sender and listener. See the
[compiler guide](compiler/README.md) to compare the runs.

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
- `slot` declares mutable state with a domain. The initializer chooses
  its starting value, or `= unknown` leaves it unassigned if `unknown` is
  outside the domain. An unassigned slot provides no evidence for either
  `is F` or `is not F`. If the domain explicitly includes `unknown`, it is
  an ordinary value.
- `input` declares a read-only observation supplied by the caller. An omitted
  input provides no evidence about its value. Supply it with
  `--input you.presence=present` or answer the
  [terminal prompt](compiler/README.md#interactive-inputs). In either case the
  value must be in the declared domain. Detailed output represents both an
  omitted input and an unassigned slot as `null`.
- A dotted name is a path: `i.current` and `i.vision` are different even though
  both belong to `i`. Ordinary descriptions such as `i is lamp` can coexist
  with other descriptions of `i` unless one explicitly negates another.

## Rules and claims

A rule is a named, read-only implication. It has one implication line; its
parameters stand for the first component of a subject path (`x` or `x.current`).
Each parameter must appear on the left. Left-hand facts are joined with `and`.
The right-hand side is a fact about the resulting subject, not an assignment to
a slot or input. Rules can use facts proved by other rules. They only support
their conclusions while the premises hold in the current world. Switching off
AC removes this rule's support for warmth, not every other possible support.

`assert(...)` checks a condition in the current timeline. `claim(...)` also
checks the condition, but in `suppose` it can pass a conditional proof to the
parent. An unproved assertion or claim stops its timeline with verdict `false`;
it does not establish the opposite. `when condition:` runs its body when the
condition can be proved and skips it otherwise. Conditions combine tests
with `and` and `or` (`and` binds more tightly).

For ordinary facts, `is not` and `has not` require evidence for the negated
fact. For a known slot or input, an established value proves `is not` for the
other values in its domain. Missing evidence proves neither side.

For a scalar slot or input, `is unknown` checks that it has no current
value, and `is not unknown` checks that it has one. These are condition
tests, not assignments. If `unknown` is explicitly in the domain, it
behaves like any other value instead.

## Effects and actions

`switch path from old to new` updates a mutable slot only if its current value
is `old` and `new` belongs to the slot's domain. For an unassigned slot, use
`from unknown` for the first assignment, as in
`switch i.gender from unknown to F`. Neither `switch` nor an action can
overwrite an input in the current world.

An `action` names a group of effects. `requires` lines go before effects and
must all hold for the call to succeed.

```world
action purr(actor, listener):
    requires actor is tabby_cat
    requires listener.presence is present
    emit purr_for(actor, listener)

when can(purr(i, you)):
    purr(i, you)
```

An action call commits its state changes and events together, including
those of nested calls. If it fails, none of those effects commit. `can(...)`
tests whether an action or transfer would succeed in the current world
without committing any changes or events. `emit` records an event such as
`purr_for(i, you)`; it does not establish that `you` enjoyed it.

### Arithmetic

Use `int` as the entire domain of a slot or input to accept signed whole
numbers of arbitrary size. An integer slot starts with a literal or `unknown`.
Negative integer literals can also appear in finite domains and as action
arguments.

```world
input price: int
slot balance: int = 100

action purchase():
    requires price > 0 and balance >= price
    set balance = balance - price

when can(purchase()):
    purchase()
    claim(balance + price == 100)
```

Numeric expressions read numeric cells and action parameters. `+` and `-`
have equal precedence and work left to right; parentheses change grouping.
Compare expressions with `==`, `!=`, `<`, `<=`, `>`, or `>=` in `claim`, `when`,
`requires`, and `raise ... when`. A comparison with a missing operand is
unproven, even `!=`. `set path = expression` writes a numeric slot, including
an unassigned one. Use `switch` when the update must also match a specific
outgoing value.

Use `float` for approximate quantities. Its literals use a decimal point or
an exponent, such as `12.5`, `-0.25`, or `1e-3`. Use that spelling for initial
values, input observations, `is` tests, and `switch` values on `float` cells.

```world
input offset: float
slot measured: float = 12.5
when offset >= -1.0 and offset <= 1.0:
    set measured = measured + offset
```

`float` uses finite IEEE 754 binary64 values. Mixed addition and subtraction
round the integer operand to binary64; integer-only calculations stay exact.
Comparisons use the represented values without rounding an integer operand
to float. For example, `1 == 1.0` holds, but `0.1 + 0.2 == 0.3` does not.
`set` can round an integer result into a `float` slot; storing a float in an
`int` slot fails. An overflowed expression fails a `set` and cannot establish
a comparison. NaN and infinity are not accepted.

Use approximate equality when rounding is expected:

```world
claim(0.1 + 0.2 == 0.3 +- 1e-10)
claim(0.1 + 0.2 ~= 0.3)
```

Both test whether the absolute difference is **at most** the tolerance.
`~=` uses binary64 machine epsilon: the gap between `1.0` and the next
representable float (`2^-52`, about `2.22e-16`). This is an absolute tolerance;
use `== … +- tolerance` when the units or scale call for a different tolerance.
The tolerance can be an expression, and a missing
or negative tolerance leaves the test unproven. Plain `==` is unchanged.
`+-` is one operator; to add a negative number, write `+ -2`.

Arithmetic expressions are runtime-only. Rules and theorems still use their
existing fact and relation syntax. See the runnable
[`examples/budget.world`](examples/budget.world).

### Lists and sets

Lists keep their order and duplicates. Sets keep one copy of each value,
including nested values: lists compare by their ordered items, and sets compare
by their members. Use `set` to replace a whole collection, `length(...)` to count
its items, and `in` to prove membership. An unknown collection has no known
length or members; `[]` and `{}` are known empty collections.

```world
slot currents: list<AC | DC> = [AC, DC, AC]
slot readings: list<list<int>> = [[18, 21], [25]]
slot modes: set<AC | DC> = {DC, AC, DC}
claim(length(currents) == 3 and length(modes) == 2 and DC in modes)
set currents = [DC]
```

An integer range `0..10` is shorthand for `[0, 1, 2, 3, 4, 5, 6, 7, 8, 9]`.
The start is included and the end is excluded. Negative bounds work; if the
end is at or below the start, the list is empty. A range can appear wherever
a list literal can and can contain up to 100,000 items.

Use `list<is fire>` or `set<is fire>` for subjects that are fire, and
`list<has fire>` or `set<has fire>` for subjects that have fire. A plain item
type such as `fire` accepts only the literal `fire`. A collection does not
establish evidence for its members. That evidence must already hold
when you store them, and it must still hold after each standalone effect or
committed action. A rehearsal checks the same requirement against its own
evidence, including its premise.

```world
slot torch.state: lit | out = lit
rule flame(x):
    x.state is lit => x has fire

slot fires: list<has fire> = [torch]

action put_out_torch():
    switch torch.state from lit to out
    set fires = []

put_out_torch()
claim(length(fires) == 0)
```

The action succeeds because it removes the torch from the list before it
commits. Switching the torch off on its own would raise `list_invalidated()`
and leave the last valid state intact. `can(...)` reports the action as
infeasible if it would raise that exception. Use `recover list_invalidated():`
to handle it in the affected timeline.

### Enumeration

```world
slot readings: list<int> = [18, 21, 18]
claim(all(value in readings: value > 0) and any(value in readings: value == 21))

for value in readings:
    emit measured(value)
```

`for` takes its items at entry and runs the body in the current timeline.
Lists visit items in order, including duplicates. Sets visit each member once
in a deterministic order; that order is not part of the set's value.
Replacing the collection in the body does not change the remaining visits.
Inside an action, loop effects commit with the rest of the action.

`all` and `any` test a condition with the item bound locally. They do not commit
effects. An empty collection proves `all` and does not prove `any`. An unknown
collection proves neither, and a `for` over it ends the current execution as
unproven. A nested collection bound to an item can itself be used with `for`,
`all`, `any`, `in`, and `length(...)`.

### Named records

```world
record Reading:
    amps: int
    mode: AC | DC
    source: has fire

given torch has fire
slot latest: record Reading = Reading{amps: 12, mode: AC, source: torch}
slot archive: set<record Reading> = {Reading{mode: DC, source: torch, amps: 8}}

claim(latest.amps == 12 and latest.mode is AC and latest.source has fire)
set latest = Reading{amps: 8, mode: DC, source: torch}
claim(Reading{source: torch, amps: 8, mode: DC} in archive)
```

Declare records at the top level or inside `world`. Fields can be scalar
domains, evidence types, lists, sets, or other named records. A literal must
name its type and provide each field exactly once. Field order does not affect
equality; records with different type names are distinct. A record slot can
start `unknown`. Assign a whole record with `set`; individual fields are
read-only.

Read fields using dotted paths, including on records bound by `for`, `all`, or
`any`. Use scalar fields in runtime claims and arithmetic, collection fields
in collection operations, and evidence fields as subjects in runtime claims.
An unknown field value does not prove either a positive or a negative claim.

Evidence fields must remain supported at every commit, including inside nested
values. Invalidation rolls back the effect and raises `record_invalidated()`
for a record slot or `list_invalidated()` for a list or set slot. Detailed
output represents records as JSON objects.

### Transfers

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

The lyric “If I'm a circle” is a premise to try. This example assumes both
that `i` is a circle and that `you` are present, then checks what follows
from granting the circumference.

```world
rule circumference_of(x):
    x is circle => x has circumference

input you.presence: present | gone

suppose i is circle:
    suppose you.presence is present:
        i grant you carrying circumference
        claim(you has circumference)
```

`suppose` runs a separate world based on the current one. A slot or input
premise must name a concrete value with `is`; it replaces the value locally.
An ordinary fact premise adds local evidence and can conflict with existing
evidence. The branch keeps its changes, events, and failures local. Use `when`
to run effects in the current timeline.

A successful rehearsal can pass a conditional proof back to its parent.
For each ordinary fact proved by a `claim`, the evaluator checks that it can
derive the same fact from the parent's entry evidence and the rehearsal
premises, without running any rehearsal effects. The circumference claim
above depends on a `grant`, so it stays local. A claim of `i has circumference`
would have a proof from the circle premise and the rule alone.

The conditional proof is available as soon as the rehearsal finishes. It
supports its conclusion whenever all its premises and other dependencies are
proven in the parent, including every enclosing premise for nested rehearsals.
If any dependency loses support, that proof stops contributing. Other proofs
remain in effect. If neither side has evidence, the fact is unknown: `when`
skips both the positive and the negative test. If a fact and its explicit
opposite both have support, the timeline ends with verdict `false`; a change
that triggered the conflict is not committed.

To claim what an action **would** do under the rehearsal's premises, give the
prediction its own fact and specify the action and the outcome to verify:

```world
slot earth.population: present | absent = unknown
slot greeting: unsent | sent = unsent
action say_hello():
    requires earth.population is present
    switch greeting from unsent to sent
    emit hello(earth)

suppose earth.population is present:
    claim(predicted_greeting is sent from say_hello() => greeting is sent)

assert(earth.population is present => predicted_greeting is sent)
assert(greeting is unsent)
```

The action probe verifies its outcome on a private copy and discards all
changes and events. `assert(premise => conclusion)` checks the recorded
conditional proof without establishing the premise; join nested premises
with `and`. When the premises hold live, the prediction also supports its
conclusion as an ordinary fact, as long as the probe still succeeds in the
current state. Probes are checked independently of other predictions so
predictions cannot prove themselves.

To carry a slot value you have already established in the rehearsal, use
`claim(slot_name is value)`. This form does not rerun an action. It records
the value that was proven at the claim. In a successful rehearsal the
parent uses that value while the premises hold; when they stop holding,
the slot returns to its stored value (which can be `unknown`). Other slot
changes and events stay in the rehearsal. A claim cannot project an input.

```world
slot earth.population: present | absent = unknown
slot receiver: on | off = on
slot predicted_greeting: unsent | sent = unsent

suppose earth.population is present:
    when receiver is on:
        switch predicted_greeting from unsent to sent
        claim(predicted_greeting is sent)

assert(earth.population is present and receiver is on => predicted_greeting is sent)
assert(predicted_greeting is unsent)
```

An enclosing `when` adds its guard to the proof. If the guard has alternatives,
the claim uses the first one that passed when the body ran. Guards such as
`can(...)` are checked again without keeping effects. If two active claims
project different values for one slot, the timeline ends with verdict `false`.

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

## World and entity declarations

A file may begin with one `world name:` block containing declarations. The
block describes the starting world; it creates neither a separate timeline
nor a namespace. Declarations at file scope and inside `world` are loaded
before live execution.

```world
world simulation:
    entity i:
        is private
        has light
        slot current: AC | DC = AC
    entity you:
        input presence: present | gone

claim(exists(i) and i has light)
```

An `entity` belongs inside `world`. Its predicates become starting facts,
its cells get qualified paths such as `i.current`, and the declaration itself
supplies `exists(i)`.

## Relations and theorems

### Evidence about multiple participants

A `relation` defines the number and order of a tuple's arguments. A `given`
tuple supplies direct evidence; declaring a relation or mentioning a name
does not itself establish a tuple. Every established tuple proves the built-in
`exists(...)` for each of its arguments.

```world
relation edge(start, end)
relation reaches(start, end)

given edge(a, b)
given edge(b, c)

rule single_edge(x, y):
    edge(x, y) => reaches(x, y)
rule concatenate(x, y, z):
    reaches(x, y) and reaches(y, z) => reaches(x, z)

claim(reaches(a, c) and exists(c))
```

A relational rule matches all its premises, binding every parameter on the
left, and derives the tuple on the right. Rules run until no new tuples
follow. Recursive rules can build on established tuples; a cycle with no
supporting evidence produces nothing.

`add edge(a, b)` inserts direct evidence and `remove edge(a, b)` removes it.
Removing an absent or solely derived tuple fails. Either effect recomputes
the derived relationships in the current world and obeys the same action
atomicity and rehearsal isolation as other effects. Detailed output lists
the resulting `relationships` separately from ordinary facts.

### Witnesses and proof goals

```world
relation thought(t)
relation thinks(thinker, t)

rule ownership(t):
    thought(t) => some owner where thinks(owner, t)

theorem a_thought_requires_a_thinker(t):
    given thought(t)
    prove some owner where thinks(owner, t)
```

The rule derives a tuple with an anonymous witness for `owner`. It establishes
that someone thinks `t` without identifying that person as a particular named
participant. `prove some owner where thinks(owner, t)` asks for any witness
that satisfies the goal.

A theorem has local relational `given` premises and ends with one `prove`
goal. The compiler checks it using the relational rules and those local
premises, independently of the world's starting facts. Parameters stand for
arbitrary participants unless restricted by `cases`, for example
`cases vote: ada | ben`. The goal must hold for every combination of the
listed cases. The proof mechanism checks positive relational implications;
it does not provide induction or counting.

See [existence and ownership](examples/cogito.world),
[mutual reachability](examples/components.world), and
[election properties](examples/election.world) for runnable examples.

## Termination checks

Relational rules that reuse existing participants reach a finite closure.
Rules that generate witnesses are checked conservatively: a rule's
conclusion must not feed back into one of its own premises, including through
an indirect dependency on `exists`.

The compiler can establish termination for two kinds of recursive actions:

- **Finite-slot actions.** A closed group of parameterless actions using only
  calls, `when` and `requires` tests on slots, `switch`, and `emit` can be
  checked as a finite state machine. The checker explores each possible
  entry valuation of the referenced slots. Re-entering an active call with
  the same valuation indicates a conditional loop. A failed requirement or
  switch stops that path; a false `when` skips its body. Numeric comparisons
  and updates are outside this finite-slot check. An action using them can
  still use tuple-consuming recursion if it satisfies that check.
- **Tuple-consuming actions.** Every recursive cycle must pass a successful
  `remove` before descending, and no reachable action may `add` a tuple.
  Each such step reduces the number of direct tuples, regardless of how
  many relationships remain derivable.

If a recursive group's effects, probes, or analysis limits prevent a proof,
the checker reports “termination not proved.”

## Source layout and scope

- A trailing `:` opens an indented block. Each statement fits on one physical
  line; `;` can separate statements and is optional at the end of a line.
  A block header must be the last statement on its line. Files end with a line
  break.
- `//` starts a comment. Names use ASCII letters, digits, and underscores and
  start with a letter or underscore. Keywords are reserved. Values are names or
   numeric literals (leading zeroes don't change the value).
   `repeat` takes a literal count from zero to
  2,147,483,647.
- Action and event arguments are positional. An action parameter can be used
  in an effect or as the first component of a path. Names such as `me`, `i`,
  and `you` are distinct.

[`grammar.ct`](grammar.ct) defines the parser grammar.
[`draft.md`](draft.md) is the design archive.
