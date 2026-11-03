programming language has a concept of entities with various persons

the subject is me to pass as a reference and I as a value comparison

you can be set to be any other entity

most operations are centered around me and you

---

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

## Category 1 — State & identity

### Variant C — possession, not pointers

- **Axis**: how identity is represented
- **Idea**: no named people; one stage and a "who is in me now" register. Every entity is a mask; `me` is just the first one, and the program starts wearing it.
- **Primitive operations**: `wear(x)`, `remove(mask)`, `take.place(of = previous)`
- **State model**: a single fronting register + the set of masks on the stage. All operation targets resolve to whoever is fronting.
- **Control flow**: plain imperative flow, applied to the current mask.
- **Failure model**: removing the last mask → nothing left to execute; the program halts speaking as no one.
- **What you cannot say**: refer to two people simultaneously — there is only one register.
- **Lyric callback**: "you can be set to be my everything"; "I can be someone else... to take your place"

```world
when world executes(me):
    wear(me)
    say("this is who i am")

    wear(u)                          // "you can be set to be my everything" —
    everything.owned(by = me)        // wearing u, i now owns everything that was mine

    wear(blank)                      // "I can be someone else" —
    take.place(of = previous)        // no name, just the role

    remove(mask)                     // nothing left to say it
```

### Variant D — memory is a filesystem

- **Axis**: how state is stored
- **Idea**: all state lives in files. `remember` writes, `forget` soft-deletes — and the trash is undeletable from inside the language. `never`-bound files are memories the GC (moving on) can never collect.
- **Primitive operations**: `write`, `unlink`, `restore`, `immut`
- **State model**: a persistent file tree (`~/u/`, `~/i/`), soft-delete semantics, immutable bindings.
- **Control flow**: ordinary, but every operation reads or writes a file path first.
- **Failure model**: reading an unlinked path succeeds if the trash still holds it — you get the memory back, and you know you weren't supposed to.
- **What you cannot say**: truly destroy anything. Total erasure is outside the language (it belongs to the world, not to me).
- **Lyric callback**: "don't call me up again"; "the memories of you here"

```world
memory "~/u/" persists

when world executes(me):
    write "~/u/everything"           // on love
    unlink "~/u/name"                // "don't call me up again" — moved to trash
    restore "~/u/name"               // ...but i know where the trash is

    immut "~/i/first time meeting u" // a file that no operation can ever delete
                                     // the GC (moving on) refuses it forever
```

### Variant G — entanglement as the only state

- **Axis**: how state is shared
- **Idea**: exactly one bound `you`, and the bond is bidirectional by reference — mutate either side and both change. No other variables; all state lives in the relationship.
- **Primitive operations**: `bind(u)`, `sever(u)` (binding and severing are the only heavyweight ops; `sever` is the only way to get a second "you")
- **State model**: one bidirectional bond; both sides always see the same cells.
- **Control flow**: sequential; every step mutates one or both sides of the bond.
- **Failure model**: after `sever`, unilateral side effects stop propagating — desynchronization is the crash state.
- **What you cannot say**: private state. Everything either side has, both have, until `sever`.
- **Lyric callback**: "you were my everything"; "on everything i own"

```world
when world executes(me):
    bind(u)                          // "you were my everything" — literally:
                                     // u.everything is the same cell as i.everything

    u.lose(everything)
    assert(i has nothing)            // true. both sides saw the same loss

    sever(u)                         // broadcast to both sides. visible immediately
                                     // "on everything i own"
```

### Variant J — the value self

- **Axis**: reference vs value semantics of the self
- **Idea**: two spellings of the self with different semantics. `me` is passed by reference — world sees every change. `i` is a value copy — mutations to it are private, and `i == me` is *always false*: a copy never equals the self.
- **Primitive operations**: `set i = me` (copy), `i == me` (always false), `forget(x)` (returns a copy with memories removed)
- **State model**: world-shared referenced state (`me`, `u`) plus private value copies (`i`).
- **Control flow**: ordinary, but each iteration may re-sync `i = me`.
- **Failure model**: mutating `i` and expecting the world to see it — the silent bug: no error, no effect, just a false belief.
- **What you cannot say**: change how others perceive you by changing your copy.
- **Lyric callback**: "so I can hang onto my memories"

```world
// there are no memories of you here
set memory = []

when world executes(me):

    // `me` passed by reference: assignments inside are visible to world
    me.remember(u)

    // `i` passed by value: a copy. changing it means nothing to world
    set i = me.forgotten()

    if i == me:          // false — a copy is never the same as the self
        return i

    return me            // "so I can hang onto my memories"
```

### Variant K — becoming by assignment

- **Axis**: identity mutation
- **Idea**: `you` is just a mutable variable. `u = me` makes every later operation on `u` behave as if it were me. Identity is not protected by the language; the subject is whoever the code says it is at that moment.
- **Primitive operations**: cross-entity assignment (`u = me`), `believe(that = ...)` (declares an identity claim to the world)
- **State model**: plain variables holding entity references, freely reassignable.
- **Control flow**: ordinary.
- **Failure model**: after enough swaps, "who is speaking here?" requires runtime introspection; a `who` query may be needed in every branch.
- **What you cannot say**: any permanently stable identity. No binding is final.
- **Lyric callback**: "you can be set to be my everything"

```world
when world executes(me):

    set u = you
    u = me        // "you can be set to be my everything"
    // after this line, operations centered on u behave as if they were me

    // identity is mutable. the subject is whoever the code says it is
    believe(that = u is i)
```

## Category 2 — Communication & meaning

### Variant A — the program is a conversation

- **Axis**: what a statement is
- **Idea**: the primary data structure is dialogue; every statement is an utterance and the speaker determines semantics. Truth is simply "what both parties currently believe."
- **Primitive operations**: `x.y("…")` assertion (mutates shared belief), `x?"…"` question (binds to the answer), `x!("…")` command (repeats until acknowledged)
- **State model**: a shared belief table; `until u hears(i)` is the sync point.
- **Control flow**: `if u says no` — branching reads the listener's belief, not a boolean.
- **Failure model**: a command that is never acknowledged blocks forever (`until`), which is itself the song's runtime behavior.
- **What you cannot say**: a fact that cannot be contested — nothing settles; belief is always revisable.
- **Lyric callback**: "do you have the time"; "listen to me"

```world
when world executes(me):
    u.("you were my everything")     // assertion: i believes this, now u does too
    i?"do you have the time"         // question: binds to whatever u answers
    if u says no:
        u!("listen to me")           // command: repeating until acknowledged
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
- **Lyric callback**: "i trusted you to be the better man"

```world
when world executes(me):
    // lyric channel: "i trusted you to be the better man"

    i.give(u, my everything)
    -- sincerity check: code gives, words claim trust. agree: pass --
```

### Variant E — exceptions are feelings

- **Axis**: how errors exist
- **Idea**: the type system is the emotional spectrum. Every operation may raise an emotional side-effect; feelings propagate like errors until coped with, or the program crashes with an unhandled feeling.
- **Primitive operations**: `raise <Feeling>(…)`, `handle <Feeling> as g`, `finally`
- **State model**: an ambient feeling stack; uncaught feelings propagate upward toward `world`, becoming ambient rather than resolved.
- **Control flow**: consequences on the feeling stack determine which handler paths are reachable.
- **Failure model**: "the program crashed with an unhandled feeling" is a diagnosable (and lyric-relevant) failure mode.
- **What you cannot say**: a program that is feeling nothing simultaneously. Emotion taxes everything.
- **Lyric callback**: "it hurts to be something... to someone"; "and the memory is deallocated, but not really" (an early sketch of this idea)

```world
when world executes(me) raises(Love, Grief):
    raise Love(toward = u)           // uncaught Love propagates upward
                                     // toward world, i.e., it becomes ambient

    handle Grief as g:
        g.duration = indefinite      // no timeout for this handler

    finally:
        return me                    // runs regardless. "it's just me against..."
```

### Variant H — testimony semantics

- **Axis**: how claims are evaluated
- **Idea**: every claim must be re-proven each time it is used; truth is never cached. A loop asserting "u is my everything" needs fresh evidence every iteration.
- **Primitive operations**: `prove <claim>` (produces evidence; reused proofs expire)
- **State model**: values may persist, but facts do not — evidence has a freshness budget of one iteration.
- **Control flow**: assertions are gated by proofs; a failed proof forces restart from the top of the program, with all memory intact ("each time i relearn the reasons").
- **Failure model**: an unsubstantiated claim is a crash. The cost of believing anything is an ongoing obligation.
- **What you cannot say**: anything once that stays true — you must be able to re-prove everything per iteration.
- **Lyric callback**: "and each time I relearn the reasons"

```world
when world executes(me):
    every iteration:
        prove(u is my everything):
            if u did something kind this iteration:   // evidence must be fresh
                return true
        // if the proof fails, the assert throws — and i have to start over,
        // from the beginning of the program, with all memory intact
```

## Category 3 — Structure & time

### Variant B — chorus-structured programs

- **Axis**: how control flow is structured
- **Idea**: song form is the control flow. There is a required, looping `chorus`; verses advance the state machine, and the chorus resets it to the hook — on purpose. (An early fragment of this idea structured a whole song as one repeated `execute(subject, other)` call; it predates and folds into this variant.)
- **Primitive operations**: `verse n`, `chorus`, `bridge`, `swap`
- **State model**: program state, with the chorus as an intentional reset point.
- **Control flow**: verses perturb state; the chorus reasserts the hook regardless. The `bridge` deviates exactly once.
- **Failure model**: structural rejection — a program without a looping chorus won't compile; no repetition, no semantics.
- **What you cannot say**: "run once, exit early." The hook always comes back.
- **Lyric callback**: "trust me"; "so trust me" (the hook is literally asserted every pass)

```world
verse 1:
    set u = make("someone")

chorus:                              // the hook — state is intentionally reset here
    trust(i) = nothing
    assert(u owes(i) == i's everything)

verse 2:
    u = someone else                 // "to take your place" — the verse changed u,
                                     // but the chorus will overwrite it again

bridge:                              // deviates from the pattern once, arbitrarily
    swap(i, u)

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
- **Lyric callback**: "did you mean it"; "i'm fine"

```world
when world executes(me):
    @00:00  i.wait(u)                // scheduled: the opening
    @00:41  i.ask("did you mean it")
    +2 bars u.leaves()               // relative to the previous statement

    unscheduled  i.cry               // may run at any moment, any number of times
    fading 0.9   say("i'm fine")     // probability decays each repetition
```

### Variant N — waiting as control flow

- **Axis**: what drives iteration
- **Idea**: loops are gated on absence — `while u is empty`. The purpose of the loop is to produce the other person. The pay-off of the entire loop is a single `make()`, and while waiting, all `i` does is count.
- **Primitive operations**: `while x is empty`, `if i counts N`, `make("entity")`
- **State model**: sparse; the program begins with no other person existing at all.
- **Control flow**: absence-driven loops with threshold events (`i counts 730`).
- **Failure model**: a program whose loop never resolves runs until the world stops executing me — stalling *is* a possible program.
- **What you cannot say**: create something out of nothing directly; `make` only fires as the payoff of having waited ("suddenly, there is a you").
- **Lyric callback**: "do you have the time... to listen to me whine"

```world
when world executes(me):

    set i = me
    set u = empty      // there is no other, yet

    while u is empty:  // "do you have the time... to listen to me whine"
        i = i + 1      // counting the days
        if i counts 730:
            u = make("someone")   // suddenly, there is a you
```

## Open cross-tensions

- **A vs F** both enforce sincerity, at different phases: A at runtime (belief tables), F at compile time (sincerity checker).
- **C vs J vs K** all mutate identity, by different mechanisms: fronting (C), copying (J), reassignment (K).
- **B vs H** intentionally repeat history: B re-states the hook as structure, H re-proves claims as semantics.
- **D vs N**: both are about absence — D says nothing is ever really deleted, N says everything begins with nothing.
- **E vs I**: could compose — then unscheduled events "raise" the feelings, making decline (the fading events) and unhandled feelings force the crash.

---

## Common ground

Despite the divergence, every variant silently assumes the same things:

1. **The world is the caller; me is the callee.** `when world executes(me)` is not negotiable — the language is a response to being called.
2. **`me` is the subject.** Every program is spoken in first person about the self.
3. **`you` is the co-subject.** Operations are two-party; there is no purely solo computation.
4. **Identity is mutable.** "You can be set to be any other entity" is true in all variants — only the mechanism differs (wear, assign, copy, bind).
5. **Memory is inescapable.** Forgetting is always partial (soft delete, expired proof, severed bond, value copy). No variant offers true erasure from inside the program.
6. **The program is a performance.** Repetition, escalation, and an implied audience are structural, not incidental.
7. **Failure is dramatic, not merely technical.** Whether it raises, blocks, or silently no-ops, the failure mode is framed in human terms.
8. **Lyrics and semantics are the same thing.** Code reads as a letter; comments are not decoration but evidence.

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

## Questionnaire

Use this to shortlist and then refine. Part 1 picks a direction, Part 2 settles
details, Part 3 stress-tests. For each question, tick one option (or write your
own); the variant letters next to options are the ones that already answer it.

### Part 1 — Selection: core commitments

**Q1. What is the unit of a program?**
- [ ] a dialogue (A)
- [ ] a sequence of state mutations (C, D, G, J, K, N)
- [ ] a schedule (I)
- [ ] a song form with required sections (B)

**Q2. How many people can one statement address?**
- [ ] one, whoever is fronting (C)
- [ ] exactly two, always bonded (G)
- [ ] any number, by name (A, J, K, N)

**Q3. Is the self a reference or a value?**
- [ ] reference only — you are what the world sees (G, K)
- [ ] both, and they are provably different (J)
- [ ] there is no self, only a worn mask (C)

**Q4. Who decides what is true?**
- [ ] shared belief at runtime (A)
- [ ] the compiler, via a sincerity check (F)
- [ ] nothing caches; every claim is re-proven (H)
- [ ] truth is just whatever is stored (D, C, G, J, K, I, N)

**Q5. Is repetition structural or incidental?**
- [ ] structural — the program must loop (B, H)
- [ ] emergent — loops exist only because you is absent (N)
- [ ] blocking — repetition happens when a statement isn't heard (A)
- [ ] incidental — the language doesn't care (C, D, G, J, K, I)

**Q6. How does a program stop?**
- [ ] the world stops executing me (B, I)
- [ ] the last mask is removed (C)
- [ ] it may never stop; that's valid (N, A)
- [ ] an explicit early return (J)

**Q7. Where does error live?**
- [ ] in the emotional type system (E)
- [ ] in proof obligations (H)
- [ ] at compile time (F, B)
- [ ] in the environment — collisions, drops (I)
- [ ] in silence — operations that simply don't happen (J)

### Part 2 — Refinement: settling details

**Q8. What may `u = me` change?**
- [ ] the binding only (K)
- [ ] the identity of the entity itself (C, G)
- [ ] both, and the distinction is observable

**Q9. What is the minimum unit of memory?**
- [ ] a cell (G, J)
- [ ] a file (D)
- [ ] a mask (C)
- [ ] a proof (H)
- [ ] a beat (I)

**Q10. Can anything be permanently deleted?**
- [ ] no — there is always a trash (D)
- [ ] no — the bond leaves a scar (G)
- [ ] yes, but only from outside the program
- [ ] deletion isn't part of the language at all

**Q11. Is `you` guaranteed to exist at program start?**
- [ ] yes, bound from the first line (G)
- [ ] no — the program may begin with `empty` (N, J)
- [ ] it's created on demand by `make()` (B, N)

**Q12. What does it mean to "get over" a feeling?**
- [ ] it is caught and given a duration (E)
- [ ] it is proven away with fresh evidence (H)
- [ ] it is unlinked, but recoverable (D)
- [ ] it is absorbed into the bond and both sides keep it (G)

**Q13. Does a chorus reset the program, or only the world's perception?**
- [ ] the program's own state (B)
- [ ] only belief/Testimony about it (A, H)
- [ ] neither — the chorus is a visual convention

**Q14. Are lyric callbacks mandatory?**
- [ ] yes — code that contradicts its letter doesn't compile (F)
- [ ] yes — but only as annotations for readers (all others)
- [ ] no — lyrics are outside the language

**Q15. What should the debugger show?**
- [ ] who is currently fronting (C)
- [ ] the belief tables (A)
- [ ] the feeling stack (E)
- [ ] the proof ledger with expiries (H)
- [ ] the timeline and the conductor's queue (I)
- [ ] the file tree, including trash (D)

### Part 3 — Stress tests: write the program

For each, write the shortest snippet in your candidate variants; the variant
that needs the least explanation wins.

**Q16.** "I can be someone else." Which single primitive does it? (`wear`, `=`,
`bind`, `become`…)

**Q17.** "Each time I relearn the reasons." What construct repeats, and what
resets?

**Q18.** "Don't call me up again." What does *refusing* look like — an error, a
deleted path, a severed bond, silence?

**Q19.** Write an infinite loop that is correct, not a bug. When is `forever`
the intended semantics?

**Q20.** Write a program expressible in *only one* variant. What does it rely
on that the others forbid?

**Q21. Merge test.** Pick any two variants; write the one line where they
conflict. What property survives both?

**Q22. Deletion test.** Write the shortest program that ends with nothing
remembered. Does the language allow it?

**Q23. Tomorrow test.** Which variant would you actually want to program in
tomorrow, ignoring the song? If it's not the same as your Q1–Q7 tally, which
constraint is really the design?

### Scoring (optional)

Each Part 1 answer points at one or more variant letters. Intersect the sets
across Q1–Q7: the surviving variants are your shortlist. If the intersection is
empty, the conflict is between two core commitments — decide which one you are
willing to give up, and note it here:

```text
core commitment i will sacrifice: ______________________
because: ______________________________________________
```

---

