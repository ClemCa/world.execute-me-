> **Design archive.** This file records earlier explorations, including the
> section titled “Chosen semantics (provisional)”. The current language is
> specified in [syntax.md](syntax.md) and illustrated in [sample.world](sample.world)
> and [main.world](main.world). In particular, reaching the end of a block no
> longer proves its claim, and a rehearsal does not promote effects to its parent.

programming language has a concept of entities with various persons

the subject is me to pass as a reference and I as a value comparison

you can be set to be any other entity

most operations are centered around me and you

---

## The first program — a subset of the lyrics

Every statement below is drawn from `lyrics.md`. Nothing is invented: the
program is a selection of lyric lines, arranged so the song runs.

```world
// [Intro] — object creation and initialization
switch(on = power_line)
remember(to_put_on = protection)
lay_down(pieces)
begin(object_creation)

fill(data = me, parameters, initialization)
setup(new_world)
begin(simulation)

// [Verse 1] — each line opens a world variant and asserts what follows
when i is set_of_points:
    with carries(i.dimension):
        give(you)

when i is circle:
    with carries(i.circumference):
        give(you)

when i is sine_wave:
    allow(you, sit_on = i.tangents)

when i approaches(infinity):
    be(you, i.limitations)

// [Pre-Chorus] — state conversion; each switch re-derives the variant
switch(i.current, AC → DC)
blind(i.vision)
feel(dizzy, so = dizzy)

travel(from = AD, to = BC)
unite(i, you, so = deeply)

// [Chorus] — a proof obligation over the whole variant
prove(that = i.can(give(you, all(stimulations)))):
    assert(that = i.be(you.only(satisfaction)))

    when i.can(make(you, happy)):
        run(execution)

    assert(that = trapped(i, you, in = strange_simulation))

// [Verse 2] — more hypothetical worlds
when i is eggplant:
    with carries(i.nutrients):
        give(you)

when i is tomato:
    with carries(i.antioxidants):
        give(you)

when i is tabby_cat:
    purr(for = you.enjoyment)

when i is only_god:
    assert(that = you are(proof_of(i.existence)))

// [Pre-Chorus] — identity and role switches
switch(i.gender, F → M)
do(whatever, from = AM, to = PM)
switch(i.role, S → M)
enter(trance)

// [Chorus] — the proof fails at "you have left"
prove(that = i.can(feel(you.vibrations))):
    i.can(finally(be(completion)))

assert(that = you.have(left))
isolate(i)                              // "You have left me in isolation"

prove(that = i.can(erase(all(pointless_fragments)))):
    maybe(you.will_not(leave(i, disheartened)))

// "Challenging your God, you have made some illegal arguments"
challenge(god = you, arguments = illegal)

// [Bridge] — a fixed number of executions, not an infinite loop
definition execution():
    world.execute(me)

execution() × 12

// [Chorus] — execution as the unit being traded
prove(that = i.can(give(them, all(execution)))):
    assert(that = i.be(you.only(execution)))

prove(that = i.can(have(you, back))):
    run(execution)

assert(that = trapped(i, you, ah))

// [Chorus] — love as the final proof
i.studied(how_to(properly(love)))
question(i)
i.can(answer(all(love)))
i.know(algebraic_expression(of = love))
assert(that = free(you) and trapped(i, in = love))

// [Outro]
execution()
```

## Variants

There is **no mainline**. Everything below is a candidate design on equal
footing, grouped by comparison category. All variants share one convention
(not a design choice, just an entry point):

```world
when world executes(me):        // the world calls me; i takes control
    ...
```

Every card uses the same fields:
**Axis → Idea → Primitive operations → State model → Control flow →
Failure model → What you cannot say → Lyric callback**

Lyric callbacks quote *world.execute(me);* (Mili, 2016) as commentary. Per the
filled questionnaire (Q14), lyrics are **not** part of the language — they are
the guide for the first program written in it. Every example below is therefore
a subset of `lyrics.md`: all strings and comments are lyric fragments.

## Category 1 — State & identity

### Variant C — possession, not pointers

- **Axis**: how identity is represented
- **Idea**: no named people; one stage and a "who is in me now" register. Every entity is a mask; `me` is just the first one, and the program starts wearing it.
- **Primitive operations**: `wear(x)`, `remove(mask)`, `take.place(of = previous)`
- **State model**: a single fronting register + the set of masks on the stage. All operation targets resolve to whoever is fronting.
- **Control flow**: plain imperative flow, applied to the current mask.
- **Failure model**: removing the last mask → nothing left to execute; the program halts speaking as no one.
- **What you cannot say**: refer to two people simultaneously — there is only one register.
- **Lyric callback**: "Switch my role to S to M / So we can enter the trance, the trance"

```world
when world executes(me):
    wear(me)
    say("Switch on the power line")

    wear(u)                          // "Switch my role to S to M"
    own(stimulations, by = me)       // wearing u, i now own what was mine

    wear(blank)                      // "So we can enter the trance"
    take.place(of = previous)        // no name, just the role

    remove(mask)                     // "Execution"
```

### Variant D — memory is a filesystem

- **Axis**: how state is stored
- **Idea**: all state lives in files. `remember` writes, `forget` soft-deletes — and the trash is undeletable from inside the language. `never`-bound files are memories the GC (moving on) can never collect.
- **Primitive operations**: `write`, `unlink`, `restore`, `immut`
- **State model**: a persistent file tree (`~/u/`, `~/i/`), soft-delete semantics, immutable bindings.
- **Control flow**: ordinary, but every operation reads or writes a file path first.
- **Failure model**: reading an unlinked path succeeds if the trash still holds it — you get the memory back, and you know you weren't supposed to.
- **What you cannot say**: truly destroy anything. Total erasure is outside the language (it belongs to the world, not to me).
- **Lyric callback**: "If I can erase all the pointless fragments / Then maybe you won't leave me so disheartened"

```world
memory "~/u/" persists

when world executes(me):
    write "~/u/dimension"             // "I will give you my dimension"
    unlink "~/u/pointless_fragments"  // "erase all the pointless fragments" — to trash
    restore "~/u/pointless_fragments" // ...but i know where the trash is

    immut "~/i/isolation"             // "You have left me in isolation" —
                                      // a file the GC (moving on) can never collect
```

### Variant G — entanglement as the only state

- **Axis**: how state is shared
- **Idea**: exactly one bound `you`, and the bond is bidirectional by reference — mutate either side and both change. No other variables; all state lives in the relationship.
- **Primitive operations**: `bind(u)`, `sever(u)` (binding and severing are the only heavyweight ops; `sever` is the only way to get a second "you")
- **State model**: one bidirectional bond; both sides always see the same cells.
- **Control flow**: sequential; every step mutates one or both sides of the bond.
- **Failure model**: after `sever`, unilateral side effects stop propagating — desynchronization is the crash state.
- **What you cannot say**: private state. Everything either side has, both have, until `sever`.
- **Lyric callback**: "Oh, we can unite, so deeply, so deeply"

```world
when world executes(me):
    bind(u)                          // "we can unite, so deeply" — literally:
                                     // u.vibrations is the same cell as i.vibrations

    u.lose(vibrations)
    assert(i feels nothing)          // true. both sides saw the same loss

    sever(u)                         // both sides see the split immediately
                                     // "so deeply, so deeply"
```

### Variant J — the value self

- **Axis**: reference vs value semantics of the self
- **Idea**: two spellings of the self with different semantics. `me` is passed by reference — world sees every change. `i` is a value copy — mutations to it are private, and `i == me` is *always false*: a copy never equals the self.
- **Primitive operations**: `set i = me` (copy), `i == me` (always false), `forget(x)` (returns a copy with memories removed)
- **State model**: world-shared referenced state (`me`, `u`) plus private value copies (`i`).
- **Control flow**: ordinary, but each iteration may re-sync `i = me`.
- **Failure model**: mutating `i` and expecting the world to see it — the silent bug: no error, no effect, just a false belief.
- **What you cannot say**: change how others perceive you by changing your copy.
- **Lyric callback**: "Fill in my data, parameters, initialization"

```world
when world executes(me):

    // "Fill in my data, parameters, initialization"
    fill(data = me, parameters, initialization)   // `me` is the world reference

    // `i` is a private copy — a timeline broken off from me
    set i = me.forgotten()

    if i == me:          // false — a copy is never the same as the self
        return i

    return me
```

### Variant K — becoming by assignment

- **Axis**: identity mutation
- **Idea**: `you` is just a mutable variable. `u = me` makes every later operation on `u` behave as if it were me. Identity is not protected by the language; the subject is whoever the code says it is at that moment.
- **Primitive operations**: cross-entity assignment (`u = me`), `believe(that = ...)` (declares an identity claim to the world)
- **State model**: plain variables holding entity references, freely reassignable.
- **Control flow**: ordinary.
- **Failure model**: after enough swaps, "who is speaking here?" requires runtime introspection; a `who` query may be needed in every branch.
- **What you cannot say**: any permanently stable identity. No binding is final.
- **Lyric callback**: "Switch my current to AC to DC"

```world
when world executes(me):

    set u = you
    u = me        // "Switch my current to AC to DC" — the subject converts
    // after this line, operations centered on u behave as if they were me

    believe(that = u is i)
```

## Category 2 — Communication & meaning

### Variant A — the program is a conversation

- **Axis**: what a statement is
- **Idea**: the primary data structure is dialogue; every statement is an utterance and the speaker determines semantics. Truth is simply "what both parties currently believe."
- **Primitive operations**: `x.y("…")` assertion (mutates shared belief), `x?"…"` question (binds to the answer), `x!("…")` command (repeats until acknowledged)
- **State model**: a shared belief table; `until u hears(i)` is the sync point.
- **Control flow**: `if u says no` — branching reads the listener's belief, not a boolean.
- **Failure model**: a command that is never acknowledged blocks forever (`until`).
- **What you cannot say**: a fact that cannot be contested — nothing settles; belief is always revisable.
- **Lyric callback**: "Question me, I can answer all love"

```world
when world executes(me):
    u.("we can unite")                    // assertion: i believes this, now u does too
    i?"Question me, I can answer all love" // question: binds to whatever u answers
    if u says no:
        u!("Question me, question me I can answer all love")  // repeating until acknowledged
    until u hears(i)
```

### Variant F — the two-channel program

- **Axis**: how truth is verified
- **Idea**: one text, read two ways — executed as code, read as a letter. A static sincerity checker compares the code channel with the lyric channel and rejects a program whose words and behavior disagree.
- **Primitive operations**: ordinary statements plus `-- sincerity check: … --` markers tying a prose claim to a behavior.
- **State model**: ordinary state (the axis is verification, not storage).
- **Control flow**: ordinary — but any branch is constrained by what the lyric channel claims.
- **Failure model**: compile-time rejection: the program that won't compile is the one whose words and deeds disagree. You cannot lie in code.
- **What you cannot say**: any behavior you'd be unwilling to write down. The compiler enforces the letter.
- **Lyric callback**: "I've studied how to properly love"

```world
when world executes(me):
    // lyric channel: "I've studied how to properly love"

    i.give(u, all(stimulations))
    -- sincerity check: code gives all stimulations, words claim study. pass --
```

### Variant E — exceptions are feelings

- **Axis**: how errors exist
- **Idea**: the type system is the emotional spectrum. Every operation may raise an emotional side-effect; feelings propagate like errors until coped with, or the program crashes with an unhandled feeling.
- **Primitive operations**: `raise <Feeling>(…)`, `handle <Feeling> as g`, `finally`
- **State model**: an ambient feeling stack; uncaught feelings propagate upward toward `world`, becoming ambient rather than resolved.
- **Control flow**: consequences on the feeling stack determine which handler paths are reachable.
- **Failure model**: "the program crashed with an unhandled feeling" is a diagnosable (and lyric-relevant) failure mode.
- **What you cannot say**: a program that is feeling nothing simultaneously. Emotion taxes everything.
- **Lyric callback**: "And then blind my vision, so dizzy, so dizzy"; "Though you are free, I am trapped in love"

```world
when world executes(me) raises(Dizzy, Trapped):
    raise Dizzy(so = "dizzy")        // "And then blind my vision, so dizzy, so dizzy"
                                     // uncaught Dizzy propagates upward, becoming ambient

    handle Trapped as t:
        t.duration = indefinite      // "Though you are free, I am trapped in love"

    finally:
        return me                    // runs regardless
```

### Variant H — testimony semantics

- **Axis**: how claims are evaluated
- **Idea**: every claim must be re-proven each time it is used; truth is never cached. A loop asserting "i can feel your vibrations" needs fresh evidence every iteration.
- **Primitive operations**: `prove <claim>` (produces evidence; reused proofs expire)
- **State model**: values may persist, but facts do not — evidence has a freshness budget of one iteration.
- **Control flow**: assertions are gated by proofs; a failed proof forces restart from the top of the program, with all memory intact.
- **Failure model**: an unsubstantiated claim is a crash. The cost of believing anything is an ongoing obligation.
- **What you cannot say**: anything once that stays true — you must be able to re-prove everything per iteration.
- **Lyric callback**: "If I can, if I can feel your vibrations / Then I can, then I can finally be completion"

```world
when world executes(me):
    every iteration:
        prove(that = i.can(feel(you.vibrations))):
            if i can feel them this iteration:      // evidence must be fresh
                return true
        // "If I can feel your vibrations, then I can finally be completion"
        // if the proof fails, start over from the top, with all memory intact
```

## Category 3 — Structure & time

### Variant B — chorus-structured programs

- **Axis**: how control flow is structured
- **Idea**: song form is the control flow. There is a required, looping `chorus`; verses advance the state machine, and the chorus resets it to the hook — on purpose. (An early fragment structured a whole song as one repeated `execute(subject, other)` call; it folds into this variant.)
- **Primitive operations**: `verse n`, `chorus`, `bridge`, `swap`
- **State model**: program state, with the chorus as an intentional reset point.
- **Control flow**: verses perturb state; the chorus reasserts the hook regardless. The `bridge` deviates exactly once.
- **Failure model**: structural rejection — a program without a looping chorus won't compile; no repetition, no semantics.
- **What you cannot say**: "run once, exit early." The hook always comes back.
- **Lyric callback**: "If I can make you happy, I will run the execution"

```world
verse 1:
    when i is set_of_points:
        give(you, dimension)

chorus:                              // the hook — state is intentionally reset here
    prove(that = i.can(give(you, all(stimulations))))
    assert(that = i.be(you.only(satisfaction)))

verse 2:
    when i is eggplant:
        give(you, nutrients)         // the verse changed i —
                                     // but the chorus will overwrite it again

bridge:                              // deviates from the pattern once, arbitrarily
    execution() × 12

// program ends only when the world stops executing me
```

### Variant I — lyric-timeline execution

- **Axis**: when things happen
- **Idea**: the program is a timeline. Statements are pinned to beats/bars, shifted relative to another statement, or left unscheduled — running "whenever the feeling hits," possibly never. The world-conductor resolves collisions.
- **Primitive operations**: `@00:41` absolute pin, `+2 bars` relative shift, `unscheduled`, `fading p` decaying per repetition
- **State model**: sequence, not stack — time and (for unscheduled events) probability replace the frame stack.
- **Control flow**: the conductor's schedule; no `goto` off the timeline — you plan per beat.
- **Failure model**: collision resolution is global: two voices at the same beat either queue or wash out, conductor's choice.
- **What you cannot say**: "wait until a condition becomes true." Waiting is a slot on the timeline, not a loop construct.
- **Lyric callback**: "And then do whatever from AM to PM"

```world
when world executes(me):
    @00:00  i.wait(u)                // scheduled: the opening
    @00:41  i.ask("Question me, I can answer all love")
    +2 bars u.leaves()               // relative to the previous statement

    unscheduled  i.cry               // "You have left me in isolation"
    fading 0.9   say("so dizzy")     // probability decays each repetition
```

### Variant N — waiting as control flow

- **Axis**: what drives iteration
- **Idea**: loops are gated on absence — `while u is empty`. The purpose of the loop is to produce the other person. The pay-off of the entire loop is a single `make()`, and while waiting, all `i` does is count.
- **Primitive operations**: `while x is empty`, `if i counts N`, `make("entity")`
- **State model**: sparse; the program begins with no other person existing at all.
- **Control flow**: absence-driven loops with threshold events (`i counts 730`).
- **Failure model**: a program whose loop never resolves runs until the world stops executing me — stalling *is* a possible program.
- **What you cannot say**: create something out of nothing directly; `make` only fires as the payoff of having waited ("suddenly, there is a you").
- **Lyric callback**: "You have left me in isolation"

```world
when world executes(me):

    set i = me
    set u = empty      // there is no other, yet

    while u is empty:                    // "You have left me in isolation"
        i = i + 1
        if i counts 730:
            u = make("you")              // "you're the proof of my existence"
```

## Open cross-tensions

- **A vs F** both enforce sincerity, at different phases: A at runtime (belief tables), F at compile time (sincerity checker).
- **C vs J vs K** all mutate identity, by different mechanisms: fronting (C), copying (J), reassignment (K).
- **B vs H** intentionally repeat history: B re-states the hook as structure, H re-proves claims as semantics.
- **D vs N**: both are about absence — D says nothing is ever really deleted, N says everything begins with nothing.
- **E vs I**: could compose — then unscheduled events "raise" the feelings, making decline (the fading events) and unhandled feelings force the crash.

## Common ground

Despite the divergence, the variants silently share:

1. **The world is the caller; me is the callee.** `when world executes(me)` is not negotiable — the language is a response to being called.
2. **`me` is the subject.** Every program is spoken in first person about the self.
3. **`you` is the co-subject.** Operations are two-party; there is no purely solo computation.
4. **Identity is mutable.** "You can be set to be any other entity" is true in all variants — only the mechanism differs (wear, assign, copy, bind).
5. **Memory is inescapable.** Forgetting is always partial (soft delete, expired proof, severed bond, value copy). No variant offers true erasure from inside the program.
6. **The program is a performance.** Repetition, escalation, and an implied audience are structural, not incidental.
7. **Failure is dramatic, not merely technical.** Whether it raises, blocks, or silently no-ops, the failure mode is framed in human terms.
8. **The song is the reference program.** Variants quote the lyrics as commentary; the filled answers keep lyrics *outside* the language, as the guide for the first program.

## Differences at a glance

| Axis | Position X | Position Y | Position Z |
| --- | --- | --- | --- |
| **Identity handle** | named variables — J, K | one fronting register — C | one bidirectional bond — G |
| **Statement kind** | speech act — A | state mutation — C, D, G, J, K, N | schedule slot — I |
| **Truth source** | shared belief — A | compiler — F | fresh proof — H |
| **Failure mode** | emotional raise — E | compile rejection — B, F | silent no-op — J |
| | blocking wait — A, N | crash on unproven claim — H | collision wash-out — I |
| **Repetition means** | reset to the hook — B | ongoing obligation — H | blocking until heard — A |
| | waiting for the other — N | optional — C, D, G, J, K, I | |
| **Time** | implicit sequential — most | explicit beat timeline — I | |
| **Addressability** | one active person — C | exactly two — G | many — A, J, K, N |
| **Private state** | yes, value copies — J | no, fully entangled — G | partial, trash remains — D |
| **Deletion** | soft — D, H | never — B, G | undefined / outside the language — others |
| **Program end** | world stops — B, I | last mask removed — C | may never end — N, A |

---

# Filled questionnaire

Answers from the one-by-one interview. Each entry records the chosen position,
the reasoning, and what it forces in the design.

> These are the answers as given. Later exploration refined the cascade and
> promotion rules; the current rules are in **Chosen semantics** above.

## Part 1 — Selection: core commitments

### Q1 — What is the unit of a program?

**Answer: state mutations** (C, D, G, J, K, N).

The smallest meaningful piece of code is a change to entities or memory. The
language behaves; it does not (primarily) talk, and it is not a scheduler.

```world
wear(u)
write "~/u/dimension"
bind(u)
```

### Q2 — How many people can one statement address?

**Answer: two, with a *carrying system*.**

`me` gives to `you` `everything` because `everything` is carried by `me` *for
that action*. Open problem: an inventory or a stack feels inelegant, while
per-action or per-action-type carrying is hard to express.

```world
me ——carries: everything——> you
// not: me.inventory.add(everything); me.give(you, everything)
```

→ **Open thread: the carry mechanism.**

### Q3 — Is the self a reference or a value?

**Answer: both — but the copy is a broken-off timeline.**

`me` is the world reference. `i` is a private copy "of sorts": it can be part
of a timeline broken off from `me`. So the copy is not just a snapshot; it is a
divergent branch.

```world
set i = me          // i is now a branch of me's timeline
i = i + 730         // diverges privately
// world never sees this
```

### Q4 — Who decides what is true?

**Answer: the language asserts facts; conditions are checked against world variants.**

A world variant is an isolated modified subset of the world's truth; the rest
of the world's truths are unchanged or referenced straight through. This is a
copy-on-write image of reality.

```world
variant v:
    assert(that = u == me)
    // everything not mentioned in v is the same as in world
if i is circle in v:
    assert(that = i.gives(u, circumference))
```

### Q5 — Is repetition structural or incidental?

**Answer: incidental — but variants recur.**

An unmerged world variant is a rehearsal. Repetition is not required by the
language's form; re-entering a variant is meaningful but optional.

```world
variant rehearsal:
    assert(that = u loves me)
// never merged: it happened, but it didn't count
```

### Q6 — How does a program stop?

**Answer: it may never stop.**

Non-termination is a valid program. There is no inherent exit; the world is
free to stop calling.

```world
when world executes(me):
    until i is complete:
        i.wait()
// acceptable: this may run forever
```

### Q7 — Where does error live?

**Answer: proof failure, in two phases.**

Runtime proof failures return error types — possibly a union style, possibly
cascading blind returns. If compile-time heuristics catch a logical lapse in
the proofs, it is a compile error.

```world
proof ⊨ u loves me        // runtime: returns Error | True
                          // static: "this proof can never close" — rejected
```

## Part 2 — Refinement: settling details

### Q8 — What may `u = me` change?

**Answer: it scopes equality, it does not mutate identity.**

If `u` is asserted to equal `me`, every assertion applying to either is valid
for both **within that world subset**. In a parallel timeline or the greater
world, that does not apply. If the hypothesis itself is asserted true, it
cascades up one layer to the greater world. In the song, all subsets remain
hypotheses and are never proven.

```world
variant v:
    assert(that = u == me)
    // within v: everything i own, u owns
// outside v: unchanged
// if v is proven, the equality cascades to world
```

### Q9 — What is the minimum unit of memory?

**Answer: a statement** — assertion, proof, or a relationship between two
statements. Assertions and proofs are *not* guaranteed to be linked.

```world
statement #1: assert(u loves me)
statement #2: proof(#1, via = "she said so")
statement #3: relates(#2, weaker_than, #1)
```

→ **Open thread: statement graph semantics.**

### Q10 — Can anything be permanently deleted?

**Answer: no — retraction only.**

Nothing is destroyed. You can stop asserting a statement in the current
variant; it persists in the greater world or in ancestors.

```world
retract(statement #1) in this_variant
// statement #1 still holds in the parent world
```

### Q11 — Is `you` guaranteed to exist at start?

**Answer: a shell that must be asserted.**

`you` exists as a vacant shell/role, but nothing about you is true until
statements assert it.

```world
// u is addressable here, but empty as a fact
assert(that = u has name)
```

### Q12 — What does it mean to "get over" something?

**Answer: cascade unless retracted; re-proof can take over.**

A failure cascades upward unless retracted. It can also be re-proven — and if
it is, the re-proof takes the authority to cascade later.

Additional constraint: **failure propagates upward only if the world subset is
proven.** A failure inside an unproven world is not provably false, so it
cannot cascade.

**Refined later:** a simultaneous conflict is not resolved by re-proof — it
disproves the layer and discards its subtree. Re-proof authority applies inside
loops, where later iterations win on conflicting items.

```world
variant v:           // unproven
    assert(that = u left me)   // fails
    // does NOT cascade: v is only a hypothesis

variant w:           // proven
    assert(that = u left me)   // fails
    // cascades to world
```

### Q13 — When a section repeats, what resets?

**Answer: the variant is re-derived, with explicit permanent state.**

Each pass re-derives the variant from its parent; permanent state is declared
explicitly and survives. This allows looping ten times while re-deriving
everything else each loop.

```world
permanent i.days

loop 10 times:
    variant pass from world:
        assert(that = u returns)
    keep permanent: i.days
    // all other state is rebuilt each pass
```

### Q14 — What status do the lyrics have?

**Answer: outside the language.**

Lyrics are the guide for the first program written in the language, but they
are not part of it. No sincerity checker; no lyric statements.

### Q15 — What should the debugger show?

**Answer: all of it.**

- Variant tree & proof status (proven / hypothesis / retracted)
- Statement graph (assertions, proofs, relationships)
- Carry/payload inspector (what is in flight, from whom, to whom)
- Cascade queue (what is queued upward, what is blocked, what re-proofs are pending)
- Identity/scope panel (who is speaking, in which variant, under which assumptions)

## Part 3 — Stress tests

### Q16 — "I can be someone else."

**Answer: `assert(u == me)` inside a variant.**

Becoming is a scoped equality hypothesis, not a mutation of the entity.

```world
variant v:
    assert(that = u == me)
    // me's properties now apply to u inside v only
```

### Q17 — "Each time I relearn the reasons."

**Answer: retry-until-accepted exists, but it is not load-bearing.**

The lyric does not require it; the construct is available but not central.

```world
until accepted:
    i.question()
```

### Q18 — "Don't call me up again."

**Answer: refusal is both an error and an assertion.**

```world
u.call()
→ Error: refused(by = i)
assert(that = not callable(u))
```

### Q19 — Write a correct infinite loop.

**Answer: there is no infinite-loop syntax.**

Only `until`. The outro's "Execution" is a *finite* count: define `execution()`
and call it `n` times at the end.

```world
definition execution():
    world.execute(me)

// at the end:
execution() × n
```

Isolation is flagged as a promising concept — isolating an entity may need a
formal definition.

→ **Open thread: isolation.**

### Q20 — Which program only this language can write?

**Answer: three work natively.**

- entity role switching
- assertions that become properties
- proof of existence

The simulation-trap idea (promotion into the parent being impossible and always
erroring) is appealing, but "promotion" is hard to define in the current
landscape — parked for later.

```world
switch(role: S → M)                 // role switching
assert(that = u == me)              // assertion becomes property in v
when god(i): assert(that = exists(world) because exists(i))   // proof of existence
```

### Q21 — Which pair actually conflicts, and where?

**Answer: resolved in favor of the earlier answers.**

- lyrics stay outside the language
- repeats re-derive the variant
- proofs are the evaluation core

On role vs name: **identity is neither a role nor a name.** Identity is
permanent but can be *fused*. Roles can change freely for the same identity.
`you` is special — **a shell, not an identity**, unlike `me`.

→ Three-layer model: **identity / role / shell**.

### Q22 — Shortest program that ends with nothing remembered.

**Answer: reject the timeline.**

Local retraction of everything is possible. Fusion creates data. Isolation is
just a fact — provably true in the current timeline without needing assertion.

The shortest program that still *does* something is one that rejects the
current timeline: fail the first assertion, or retract the hypothesis that
started the timeline.

In the world itself, `me is i` is assertable because it is the same entity —
nothing is saved. You can even assign `me` to `you` and assert `me is you`,
ending the program with no new data.

```world
variant v from world:
    assert(that = u == me)     // the hypothesis
    retract(v)                 // reject the timeline: nothing added
// or, minimally:
assert(that = me is i)         // same entity; stores nothing
```

### Q23 — Tomorrow test

**Answer: none of the letters — the synthesis wins.**

The letters were probes. What survives into the real design is the
convergence: statements, world variants, carry, proof, and the
identity/role/shell split.

---

# Emerging synthesis (direction, not a mainline)

Derived from the answers — still exploratory, but these commitments are now
stable enough to design against.

1. **The atom is the statement.** Assertion, proof, or relationship. Memory is
   a graph of statements; assertions and proofs are separate nodes. A proof
   proves by itself; `relates`, `contradicts`, and `retracts` are explicit side
   effects. Only `contradicts` disproves; `retracts` withdraws without judging.
2. **Truth is layered.** Everything executes against a world variant: an
   isolated modified subset, with untouched truths referenced straight through.
   Unproven variants are hypotheses; proving one lets its content cascade to
   the nearest unproven ancestor (proven layers are transparent).
3. **Evaluation is proof-driven.** Errors are results of proofs; inside a
   hypothesis an error is greedy and takes over the whole hypothesis. Static
   checks reject unclosable proofs and hard contradictions; basic contradictions
   stay runtime, where they can disprove a layer. Within a loop, later
   iterations take priority on conflicting items; simultaneous conflicting
   proofs disprove the layer that would hold both.
4. **Identity / role / shell.** Identity is permanent but fusable — fusion is a
   soft link between properties, not a merge. Roles change freely for the same
   identity. `you` is a shell that must be asserted into, not an identity like
   `me`.
5. **Carry is a proof-carrying pending action.** The surface is a scope
   (`with carries(x): give(you)`); the essence is a first-class action object
   holding payload + provenance. Legality is entailment by the carrier's
   identity in the current variant, and delivery re-checks the proof. No
   inventory.
6. **Deletion is retraction.** Nothing is destroyed; it persists in the
   greater world or an ancestor. The cleanest non-trivial ending is rejecting
   the timeline.
7. **Repetition is explicit.** No infinite-loop syntax; `until` and bounded
   `× n`. Repeats re-derive their variant, keeping only declared-permanent
   state. A loop is itself a hypothesis; later iterations take priority only on
   conflicting items, and the merged state goes up.
8. **Isolation is a provable fact.** An isolated identity cannot be the subject
   or target of verbs; it can still be described. No assertion is needed for it
   to be true in the current timeline.
9. **Lyrics are outside the language.** They are the guide for the first
   program, not semantics.
10. **Promotion climbs to the nearest unproven layer.** Proven ancestors are
    transparent: if `c` is in `b` in `a`, proving `c` is accepted at `b`; if
    `b` is already proven, the acceptance goes directly to `a`.
11. **Effects are instant proofs.** An action's result is a hypothesis with
    nothing left to settle, so it travels like a proof or a rejection. Nothing
    is replayed.
12. **Conflict disproves along qualified dependencies.** Two locally proven
    statements that conflict discard the layer's subtree. The disproof climbs
    transitively, but only through provability-dependence: ancestors that need
    `b` proven fall, those that need only `b`'s existence or execution survive,
    and those that assert `b is false` become proven. A citation may carry
    several modes at once; all apply.

# Chosen semantics (provisional)

The settled rules, collected. The exploration sections below keep the
alternatives and the reasoning; this is the current design.

## Statements and layers

A program is a graph of statements: assertions, proofs, and relationships
between them. Statements execute inside a variant — an isolated modified subset
of the world, with untouched truths referenced straight through.

`me` is the world reference; `i` is a private copy that can be a timeline broken
off from `me`; `you` is a shell that must be asserted into.

## Proven

A variant is **proven** when its scope is closed: every statement in the scope
is settled — proven or entailed by the layer — and the scope has reached its
end. Running to the end is the ordinary route; proving the scope's claim
manually also counts as the end. Proof is local to the scope: it does not
require exhausting the subtree, visiting every branch, or resolving every
child. Consistency with the layer above is not part of it; that is tested at
acceptance. A local failure leaves a hypothesis unpromoted, not provably false.

## Statement graph

Proofs may dangle. A proof by itself proves its content; no edge is required.
A proof may also be given explicit side effects:

- `relates` affirms another proof. It adds support, never disproof.
- `contradicts` conflicts with an unrelated proof. This is the side effect that
  can disprove: the conflict is judged at the nearest layer that would hold
  both.
- `retracts` withdraws another proof if the proof is true. It removes the proof
  from the active tree; it does not disprove it. A retracted proof is not false,
  only no longer held.

The side effects are statements about statements. A dangling proof is not
incomplete; it simply proves without affecting anything else.

## Carry

```world
when i is eggplant:
    i can give nutrients
    i give you
```

is sugar for a pending action:

```world
p = give(you) carrying(i.nutrients, proven_by = current_variant)
p.deliver()
```

The payload must be entailed by the carrier's identity in the current variant,
or explicitly proven. The verb's constructor types the payload and declares the
transfer mode: in the base vocabulary, `give` moves, `tell` copies, and `show`
shares. Delivery re-checks provenance, consumes the action, and produces an
effect. An undelivered action is garbage. A pending action may escape its
variant carrying its proof. If that variant is discarded, the action is
discarded with it; if the variant is disproven, the entitlement is revoked and
delivery fails with `provenance revoked`. A gift to the carrier itself is
allowed and follows the normal rules: a move to self is a no-op, a copy adds a
duplicate proof, a share changes nothing.

## Promotion

Promotion climbs to the nearest ancestor with no proof; proven ancestors are
transparent. `prove(v)` offers `v`'s content there, once. Acceptance is not a
separate act or statement: it is the process of the proof traveling up the
chain. The proof settles at that layer, and its content becomes a truth there.
Retraction stays local.

## Loops

A loop is a hypothesis that re-derives its body each iteration, keeping only
explicit non-erasable data. Priority is atomic per item: the later iteration
wins only where two iterations conflict; non-conflicting results persist. At
loop end the merged state goes up. A non-terminating loop never promotes.

## Effects

An effect is an instantly proven hypothesis. The gift is not replayed on
promotion; `you has nutrients` travels as a proof. Rejections travel the same
way. Effects are retractable like proofs.

## Errors

An error is a result of a proof, like a proof or a rejection. Its distinguishing
property is greed: inside one hypothesis, an error and a proved fact do not both
travel upward. The error takes over the entire hypothesis, and the proved fact
stays behind. Errors are not exceptions and not a separate return channel.

An error can be expected. If the hypothesis asserts that it is false, or
otherwise expects the error, the error stops there and does not travel further.
Greed applies only to unexpected errors.

## Static checks

Before running, the compiler checks structure — missing links, unbound names,
proofs with no path to a conclusion — and rejects hard contradictions: direct,
clearly unintentional contradictions in a single scope.

Basic contradictions are not rejected. They must remain expressible, because
they are how a layer is disproven; a language that rejects every contradiction
could only prove, never disprove.

## Isolation

An isolated identity cannot interact with other entities: it can be the subject
of no verb and the target of no verb. It can still be described by assertions
and proofs; what it loses is participation, not existence. Isolation is a
structural fact, provable by the absence of verb edges, and it needs no
assertion of its own.

## Fusion

Fusion is a soft link, not a merge. Already resolved statements stay resolved,
and future statements still target the original identities. The link makes
their properties mutual: if `i is tomato`, `you is pizza`, and `i == you`, then
`i is pizza` is true. Neither identity becomes the other; each can use the
other's properties.

## Conflict

Two locally proven statements can conflict at a layer. The conflict disproves
that layer's conjecture and discards its subtree. Discarded is not disproven:
the assertions become neither valid nor invalid, like assertions that errored,
and persist as history. The disproof climbs transitively only through
provability-dependence:

| Mode | Depends on | If `b` is disproven |
| --- | --- | --- |
| existence | `b` exists | survives |
| provability | `b` is proven | falls |
| execution | `b` ran | survives |
| antithetical | `b` is false | becomes proven |

The mode comes from the statement's form and the operation; a citation may
carry several modes, and all apply. Loops are sequential, so later iterations
still win there.

### The root

If the conflicting layer is the root, the world itself is disproven. This is
both a fatal error and a valid conclusion: the program has proven that its own
world is false. Execution stops; every truth becomes discarded history, and the
disproof is the result. The program did not crash — it disproved itself.

### Re-proof

A discarded assertion is inert. It cannot be referenced from a higher layer,
and it cannot be re-proven as itself.

A disproven proof is different: it can be re-proven, and the re-proof may be
forced.

```world
hypothesis i is tomato:
    if i is not tomato:
        prove()
```

The negation is used as the occasion for proof, so `i is tomato` is proven even
when it is not. A layer that accepts the proof changes the truth of the world:
every child hypothesis inherits `i is tomato` because the proof is there.

The forcing is fragile, but only from the outside. A later hypothesis `c` — not
a child of the accepting layer `b` — can conflict with `i is tomato` and
collapse the chain. A child of `b` inherits the truth and cannot disprove it in
the ordinary way; to overturn it, the child must force a proof of its own.

### No sealed world

There is no sealed-world primitive. Being trapped is emergent: conflicting
proofs discard the chain, a loop can fail to terminate, and the root can
disprove itself. The simulation is not a special kind of world; it is what the
ordinary rules produce.

## Cascade at a glance

| State | Failure | Retraction | Promotion |
| --- | --- | --- | --- |
| hypothesis | stays local, not provably false | local only | not allowed until proven |
| proven | climbs through provability-dependents | local only | to nearest unproven ancestor |
| promoted | climbs from the accepting layer through provability-dependents | retract in the accepting layer | n/a |
| discarded | neither valid nor invalid | record persists | not allowed |

A disproof at the root is the program's conclusion: `world is false`.

# Exploring carry

> Working notes. The chosen model is in **Chosen semantics** above.

Constraint from Q2: two people per statement; the payload travels *with the
actor for the action*; an inventory or stack is rejected as inelegant; typing
carry per action or per action-type feels hard to express.

The song gives a hint. Almost every transfer is preceded by a hypothetical
identity:

```world
when i is eggplant:
    give(you, i.nutrients)
```

The payload is justified by *who i is in this variant*, not by anything i am
holding. That suggests carry is not storage at all: it is entailment.

## Carry-1 — carry by identity (entailment)

**Claim:** what you can give is whatever your current identity entails in the
current variant. `give(you, nutrients)` is legal iff `i is eggplant` holds in
that variant.

```world
when i is eggplant:
    give(you, nutrients)      // legal: eggplant entails nutrients

when i is circle:
    give(you, circumference)  // legal: circle entails circumference

give(you, circumference)      // outside the variant: no proof, error
```

- **No container.** The payload is derived, not stored.
- **No per-action typing.** The action doesn't need rules; the identity does.
- **Legality = provability.** In a `circle` variant, `circumference` is
  entailed; in the greater world, nothing is.
- **Failure.** An unentitled gift returns an error value: `Error: not entailed`.

Open question: does a gift *move* the property, *copy* it, or only *assert*
that you now have it too? The song says "give you my dimension" — possession
transfers, but `i` is still a set of points, so it must be a copy in practice.

## Carry-2 — carry as a scoped statement

The carry is an assertion that lives only for the action's evaluation.

```world
with carries(me, nutrients):
    give(you)
// the carry statement is gone; nothing was added to me
```

- Avoids inventory: nothing survives the statement.
- Still explicit: you can name the payload.
- Typing problem remains: what may follow `carries`?

## Carry-3 — carry on the edge

The payload lives on the edge between two entities, not on either endpoint.

```world
me ⇢ nutrients ⇢ you
// the edge is the statement; the middle term is the carry
```

- The debugger's carry inspector is just the graph's edge view.
- Fits "a relationship between two statements" as the atom.
- Action typing becomes edge labelling: the edge kind declares its middle term.

## Carry-4 — pending action (curried)

The payload binds to a first-class action object, not to the actor.

```world
p = me.gives(nutrients)
p.to(you)
// p is consumed; if stored, it is an unfinished delivery
```

- The action is the type; no per-action table.
- Undelivered actions are garbage-collected — a carry that never arrives.

## Comparison

| Model | Container-free | Types the payload | Survives the action | Failure shape |
| --- | --- | --- | --- | --- |
| Carry-1 identity | yes | via identity entailment | no | not entailed |
| Carry-2 scoped | yes | unresolved | no | missing carry |
| Carry-3 edge | yes | via edge label | as a statement | edge cannot form |
| Carry-4 pending | yes | via action type | if stored | undelivered |
| **Chosen: scoped pending** | yes | via verb constructor | as a pending object | provenance revoked |

## Chosen model — scoped pending action

**Style of Carry-2, essence of Carry-4.** The surface is a scope; underneath,
the carry is a first-class pending action that holds its payload *and* its
provenance.

### Surface

```world
when i is circle:
    with carries(i.circumference):
        give(you)
```

The carrier defaults to the current self; write `with carries(carrier, x)`
when someone else is the giver.

It desugars to:

```world
p = give(you) carrying(i.circumference, proven_by = current_variant)
p.deliver()
```

The explicit form names the object when the action must outlive the statement:

```world
p = carries(i.circumference).give(to = you)   // pending, not delivered
// ... later, possibly in another statement or variant ...
p.deliver()
p.deliver()                                    // error: already delivered
```

### Syntax-agnostic reading

The same program does not need the sugar:

```world
when i is eggplant:
    i can give nutrients
    i give you
```

The first line states the entitlement; the second is the action. In the
desugared model, the first line supplies the payload and the provenance, and
the second constructs and delivers the pending action. The scope syntax is
just a way to keep those two lines together.

### What the object holds

| Field | Meaning |
| --- | --- |
| carrier | who gives |
| payload | the thing moved |
| recipient | who receives |
| verb | `give`, `tell`, `show`, … |
| provenance | the variant or proof that entitled the gift |
| state | `pending` / `delivered` / `dropped` |

### Rules

1. **Construction.** The payload must be entailed by the carrier's identity in
   the current variant (Carry-1), or explicitly proven.
2. **Typing.** The verb's constructor declares what it accepts (Carry-4). There
   is no central action-type table.
3. **Delivery re-checks provenance.** If the entitling variant was retracted
   between construction and delivery, delivery fails: `provenance revoked`.
4. **Consumption.** Delivery spends the action. The effect it produces is an
   instantly proven hypothesis (see promotion), so it travels like any proof.
   A second `deliver` errors.
5. **Escape.** A pending action may leave its variant; it carries the proof with
   it, and the proof is checked at delivery, not at construction.
6. **Drop.** An undelivered action is garbage; nothing moved.
7. **Inspector.** Every pending action appears as an object in flight with a
   provenance badge. On delivery it becomes a transfer edge in the statement
   graph.

### Why this fits the lyrics

```world
when i is circle:
    with carries(i.circumference):
        give(you)
```

- The `when` is the provenance.
- The `with` is the readable sentence.
- The pending action is what the runtime actually moves.
- If the world retracts "i is circle" before delivery, the gift fails. The
  song's conditionals are real conditions, not decoration.

### Edge cases to settle

- **Gift to self:** `with carries(i.dimension): give(i)` — legal no-op, or a
  self-edge that the inspector shows?
- **Gift of a statement:** `tell` takes a statement as payload; `give` takes a
  property. The verb constructor decides.
- **Nested carries:** `with carries(x): with carries(y): give(you)` — one action
  has one payload. Error `multiple carries` unless the verbs differ.
- **Carry inside a failed variant:** the pending action is dropped; nothing was
  transferred.

# Exploring promotion

> Working notes. The chosen model is in **Chosen semantics** above.

Vocabulary:

- **hypothesis** — a variant whose statements are not established in its parent.
- **proven** — scope closed: every statement settled and the scope reached its
  end, by running or by manual proof. Consistency with the layer above is
  checked at acceptance; a conflict there disproves that layer.
- **discarded** — removed from the active tree; neither proven nor disproven,
  like an assertion that errored.
- **cascade** — asserting a proven statement in the parent.
- **promotion** — the process by which a proof travels up the chain and settles
  at a layer.

The hard part is not the cascade rule but what promotion *is*: an act, a
statement, or a change of reference.

## P1 — promotion as a statement

Promotion writes `proven(v)` into the parent. The content of `v` is then
assertable in the parent because `proven(v)` entails it.

```world
variant v from world:
    assert(that = u == me)
    // all obligations discharged

prove(that = v is proven)
assert(proven(v)) in world      // now v's assertions hold in world
```

- **Pros:** promotion is retractable like anything else; nothing is irreversible.
- **Cons:** `proven(v)` is itself a claim that may need proof one layer up —
  recursion, not a one-shot operation.

## P2 — promotion as a transaction

All-or-nothing merge: validate every statement, then commit.

```world
promote(v):
    require all_proven(v)
    require no_pending_failures(v)
    for s in v:
        reject if contradicts(world, s)
    commit: assert each s in world
```

- **Pros:** no partial promotion; a failed promotion leaves no debris.
- **Cons:** one contradiction blocks everything; "proven" is doing all the work
  and is still undefined.

## P3 — promotion as rebase

The parent does not receive statements; the world changes which overlay it
resolves through. Promotion is `world.base = v`.

```world
world.base = v      // fast-forward: the variant becomes the new truth
// ancestors remain as history
```

- **Pros:** no merge, no contradiction handling, cheap.
- **Cons:** changes the greater world wholesale; "cascades up one layer" becomes
  "replaces the world", which is much stronger than the intended rule.

## P4 — recursive ascent

One layer at a time. `v` must be proven *in its parent*; then `proven(v)` must
be proven in the grandparent, and so on.

```world
prove(v) in parent
prove(proven(v)) in grandparent
prove(proven(proven(v))) in world
```

- **Pros:** matches Q8's "cascades up one layer"; each layer gets a veto; cost
  is paid per layer, so accidents don't reach the world.
- **Cons:** promotion is never final; it is an ongoing obligation (which is
  thematically apt). The chosen model below keeps the ascent but makes it
  one-shot by skipping proven layers.

## P5 — promotion as a carry (rejected)

> Rejected: promotion is its own process, not a carry. Kept only as a
> considered alternative.

If carry is a proof-carrying pending action, promotion is the same operation
with the parent as recipient:

```world
with carries(proven(v), from = v):
    assert(that = v.statements) in parent
```

- The payload is the proof object, not the statements.
- Delivery re-checks provenance: if `v` was retracted after the proof was
  built, delivery fails.
- The parent's acceptance is the delivery; its statements appear only if the
  proof is valid there.
- Recursion falls out: the same action can be attempted one layer up.

This would make promotion a special case of carry. It was rejected: promotion
is its own process. The model below is direct ascent.

## Chosen model — ascent to the nearest unproven layer

Promotion is P4 made direct: the acceptance layer is the first ancestor that is
not itself proven. Proven ancestors are transparent.

### Nested example

```world
world a:
    assert(that = i is vegetable)

    variant b from a:
        assert(that = i is eggplant)

        variant c from b:
            assert(that = i can give nutrients)
            i give you
```

- If `b` is still a hypothesis, `prove(c)` is accepted at `b`.
- If `b` is already proven, `prove(c)` skips `b` and is accepted at `a`.
- If `a` is proven too, the acceptance reaches the root.

### Rules

1. `acceptance_layer(v)` is the nearest ancestor of `v` with no proof.
2. `prove(v)` settles `v`'s statements, then offers `v`'s content to
   `acceptance_layer(v)`.
3. If the offered proof conflicts with a proven statement already in that
   layer, the conflict is atomic: it disproves the layer's conjecture and
   discards the layer's subtree. The assertion is not disproven; it becomes
   discarded — neither valid nor invalid.
4. An accepted `v` is marked proven; its content is now a truth of that layer.
5. Proven layers are transparent: they do not re-accept their descendants'
   proofs.
6. Retraction stays local: retracting the acceptance in the layer removes the
   promoted content from that layer, but `v` survives.
7. The climb is on demand, not an ongoing obligation: `v` is accepted once, at
   one layer.

## Loops as hypotheses

A loop is a special kind of hypothesis: it tries to prove its sub-hypotheses
through repetition. Each iteration re-derives the body, keeping only explicit
non-erasable data.

Because that data survives, two iterations can disagree. Priority is atomic:
the later iteration wins only for the items that actually conflict. Results
that do not conflict coexist and all go up.

```world
loop b:
    iteration 1:
        prove(a)
        prove(c)
    iteration 2:
        a errors
        prove(d)
```

At loop end, `a` is in error (the later result wins), while `c` and `d` are both
proven. The error is just the clearest case of an item being overwritten, not a
special rule.

- Two branches visited in different iterations can both contribute results, as
  long as they do not contradict the same item.
- When they do contradict the same item, the later iteration takes over.
- When the loop ends, the merged state goes up to its enclosing layer.
- A loop that never terminates never promotes anything.

This is a special case: the loop's failure is not merely local, because the
failure is its result, and results go up.

## Effects are instant proofs

An action's effect is a hypothesis with nothing left to settle: it is proven
the moment it happens. It travels exactly like a proof or a rejection.

```world
when i is eggplant:
    i can give nutrients
    i give you          // effect: you has nutrients — instantly proven
```

- The effect climbs to the nearest unproven ancestor like any proof.
- The event is not replayed; the effect is already proven.
- The effect is retractable, because proofs are retractable.
- A rejection is the same shape: it travels as a result, not as a new action.

## Conflict disproves the layer

`proven` is local closure; it says nothing about the layer above. Two locally
proven statements that meet at a layer and conflict are both valid where they
stand. The conflict is atomic: the layer that would hold both is the thing that
fails.

```world
variant c from b:
    assert(that = u == me)

variant d from b:
    assert(that = u != me)
```

If `c` and `d` are both proven and both offered to `b`, the conflict disproves
`b`'s conjecture. `c` and `d` are discarded with it.

But `c` and `d` are **not disproven**. They are discarded assertions: they no
longer prove valid or invalid, exactly as if they had errored. They are not
re-offered above. The record persists as history — discarded from the active
tree, not destroyed.

The subtree is always discarded. Upward travel is transitive but qualified: it
follows only provability-dependence. An ancestor that needed `b` proven falls;
one that needed only `b`'s existence, or only that `b` ran, survives; one that
asserts `b is false` becomes proven.

This supersedes "the later proof takes authority" for simultaneous proofs at a
layer. Loops remain sequential, so the later iteration still wins there, and
only on the items that conflict.

## Dependency modes

A citation can depend on different things, and the disproof only follows the
kind of dependence it actually has.

| Mode | Depends on | If `b` is disproven |
| --- | --- | --- |
| existence | `b` exists in the tree | survives — discarded, not destroyed |
| provability | `b` is proven | falls — the ancestor is disproven |
| execution | `b` ran, whatever the result | survives — the run happened |
| antithetical | `b` is false | becomes proven |

An ancestor that asserts `b is false` is the clear antithetical case: `b`'s
disproof proves it. An ancestor that only needs `b`'s output, or that `b`
exists, is unaffected by the disproof of `b`'s conjecture.

The mode is read from the statement's form and the nature of the operation:

| Citation | Operation | Mode |
| --- | --- | --- |
| `prove(that = b is proven)` | prove | provability |
| `run(b)` | run | execution |
| `assert(that = b exists)` | assert | existence |
| `assert(that = b is false)` | assert + negation | antithetical |

A citation may carry more than one mode at once. All apply independently: a
provability edge carries the disproof, while an existence edge on the same
citation survives.

## Worked example — promoting `v`

```world
world:
    assert(that = i is vegetable)

    variant b from world:
        assert(that = i is eggplant)

        variant v from b:
            i can give nutrients
            i give you
```

`v` is proven locally; the gift's effect is an instant proof.

- If `b` is still a hypothesis, `v` is accepted at `b`.
- If `b` is already proven, `v` is accepted at `world`.
- If the accepting layer holds a conflicting proven statement, the conflict
  disproves that layer and discards its subtree. `v` is discarded, not
  disproven.

The alternatives considered:

| Protocol | Mechanism |
| --- | --- |
| P1 statement | writes `proven(v)` into the layer |
| P2 transaction | merges all of `v`'s statements or none |
| P3 rebase | makes `v` the new base |
| P4 ascent | climbs to the nearest unproven layer (chosen) |
| P5 carry | delivers `v`'s proof as a pending action (rejected) |

## Cascade rules

See **Cascade at a glance** in
[Chosen semantics](#chosen-semantics-provisional).

# Open threads

None. Every thread raised has been closed; the chosen rules are in **Chosen
semantics** above.

---
