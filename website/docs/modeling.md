# Modeling a world

## Facts and state

| If you need… | Write… | Meaning |
| --- | --- | --- |
| A starting fact | `given room is occupied` | Evidence loaded before execution. |
| Mutable state | `slot door.position: closed \| open = closed` | One current value from its domain. |
| An observation | `input badge: valid \| expired` | The caller supplies it; live effects cannot write it. |
| A fact with several participants | `relation delivered(sender, listener)` | Use `given delivered(i, you)` for a delivery that already happened, or `add delivered(i, you)` to record one during a run. |
| A quantity | `slot balance: int = 100` | Use `set balance = balance - price` to update it. `int` is exact; `float` uses finite binary64 values. |

An omitted `badge` proves neither `badge is valid` nor `badge is not valid`. An observed `expired` badge proves both `badge is expired` and `badge is not valid`. For ordinary facts, negation needs its own evidence.

## Derive a fact or change the state?

```text
given room is occupied
slot room.power: on | off = on
rule lighting(x):
    x is occupied and x.power is on => x has light

assert(room has light)
switch room.power from on to off
```

After the switch, `assert(room has light)` would fail because the rule requires power. `assert(room has not light)` would also fail: no rule or fact says the room lacks light.

Group effects that must succeed together in an `action`. Put `requires` before the effects. Use `can(...)` to test the action without committing its changes or events. `emit` records an event; `add` records a relationship that rules can use.

## Try an alternative without committing it

```text
input you.presence: present | gone
given i has light

suppose you.presence is present:
    i give you carrying light
    assert(you has light)

assert(i has light)
```

The gift happens only inside `suppose`, so `i` still has the light afterward. To give it away in the live run, use `when you.presence is present:` instead.

`give` moves a property. `grant` copies it. With `share`, the recipient has the property only while the source holds it. If either participant declares `presence`, it must be `present` for the transfer to succeed.

## Keep a proof from a rehearsal

```text
slot earth.population: absent | present = absent
rule hearing():
    earth.population is present => earth is able_to_hear

suppose earth.population is present:
    claim(earth is able_to_hear)

switch earth.population from absent to present
assert(earth is able_to_hear)
switch earth.population from present to absent
```

The rehearsal verifies a conditional proof. When the population becomes
present, the proof supports `earth is able_to_hear`. After the second switch,
that support disappears. An ordinary fact claim must follow without replaying
rehearsal effects. To predict an action's outcome, use
`claim(prediction is true from action_name() => outcome is true)`. To carry a
slot value already proven in the rehearsal, use `claim(slot_name is value)`.
The slot shows that value while the rehearsal premises and enclosing `when`
guards hold, then returns to its stored value. Neither form carries events
into the parent. Conflicting active conclusions stop the timeline with
verdict `false`.

## Lists and sets

```text
slot currents: list<AC | DC> = [AC, DC, AC]
slot modes: set<AC | DC> = {DC, AC, DC}
assert(length(currents) == 3 and length(modes) == 2)
assert(all(current in currents: current in modes))
for current in currents:
    emit measured(current)
```

A list keeps its order and duplicates. A set visits each distinct value once,
in a deterministic order. `for` uses the items present when the loop starts.
`all` and `any` check conditions without committing effects. An empty collection
satisfies `all` but not `any`; an unknown collection proves neither.

`slot steps: list<int> = 0..10` starts the list at `0` and stops before `10`.

Both `list<has fire>` and `set<has fire>` require evidence that each member has
fire. If an effect would invalidate that evidence, it raises
`list_invalidated()`. An action can remove a member and put out its fire together.

## Named records

```text
record Reading:
    amps: int
    mode: AC | DC

slot readings: set<record Reading> = {Reading{amps: 12, mode: AC}}
assert(any(reading in readings: reading.amps > 10 and reading.mode is AC))
```

Fields can hold scalars, other records, lists, sets, or subjects that must
satisfy an evidence type. Read fields with dot notation. Use `set` to replace
a record slot as a whole. An effect that breaks an evidence field in a record
slot raises `record_invalidated()`.

## Check a general property

```text
relation delivered(sender, listener)
relation received_light(listener)
rule receipt_of(s, l):
    delivered(s, l) => received_light(l)

theorem delivery_establishes_receipt(s, l):
    given delivered(s, l)
    prove received_light(l)
```

`check` verifies the theorem from its local premise. It creates no live delivery. Use `assert` during execution to test whether one particular listener actually received light.

The [full syntax guide](https://github.com/ClemCa/world.execute-me-/blob/main/syntax.md) covers numeric comparisons, existential witnesses, finite cases, repetition, recovery, scope, and termination checks.
