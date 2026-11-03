# Draft syntax

Status: **draft**. This is pseudocode for discussion; there is no grammar yet.
It uses indentation for blocks because that is how the design notes read, not
because indentation has been chosen.

The program argues one claim and then attacks it. Each feature appears where the
argument needs it, rather than as a tour. It is meant to exercise the semantics
in `draft.md`, not to be an executable test.

## The argument

```
you is a light
  1. you has(light)            moved in from i
  2. you has(warmth)           copied from i
  3. you has(shape = round)    shared with i
  4. you has(glow)             re-derived three times
```

The subpoints are proven first. The claim is stated last, and closing the scope
offers the whole argument one layer up. Every objection and stress test after
that is judged against this one claim.

`you is a sun` is deliberately not the claim. A sun would need an orbit, and
these subpoints only earn a light; claiming the sun would assert more than the
subpoints prove. The objection below goes the other way and denies even the
light.

```world
// Before execution, the compiler rejects unbound names, missing links, and
// hard contradictions that are clearly unintentional.

// The world: me is a reference, i is my private copy, you is a shell that has
// to be asserted into before it can be anything.
assert(that = me is person)
assert(that = i is lamp)
assert(that = you is shell)

prove(that = you is a light):

    // 1. Light. `give` moves: the light leaves i and becomes an effect on you.
    prove(that = you has(light)):
        assert(that = i has(light))
        with carries(i.light):
            give(you)

    // 2. Warmth. `tell` copies: i keeps warmth and you also has it.
    prove(that = you has(warmth)):
        assert(that = i has(warmth))
        with carries(i.warmth):
            tell(you)

    // 3. Roundness. `show` shares one property seen from both sides.
    prove(that = you has(shape = round)):
        assert(that = i has(shape = round))
        with carries(i.shape):
            show(you)

    // 4. Glow. A loop re-derives its body each pass. Three identical proofs
    // coexist: repetition alone neither accumulates nor conflicts.
    prove(that = you has(glow)):
        repeat 3:
            when i is lamp:
                assert(that = i has(glow))
                with carries(i.glow):
                    tell(you)

    // Each subpoint settled into this scope because this scope is still
    // unproven: promotion climbs to the nearest unproven ancestor, and proven
    // ancestors are transparent.
    //
    // The subpoints are proven. This line states what they amount to, and the
    // scope closing is what settles the claim.
    assert(that = you is a light)

// ---- Objections ----

// First objection: you is only a room, and not a light at all. A hypothesis may
// assert against the claim. The conflict is judged at the layer that would
// hold both, so the hypothesis is disproven and its subtree is discarded.
// Discarded is not disproven: the assertion becomes neither valid nor invalid,
// and remains as history.
when you is a room:
    assert(that = you is not a light)

// Second objection, falling from inside: a direct `x` / `not x` pair in one
// scope is a conflict at that scope's own layer. Same outcome, one layer lower.
when you is closed:
    assert(that = you is bright)
    assert(that = you is not bright)

// Disproof climbs only through provability-dependence. An ancestor that needed
// the objection's existence or execution survives; one asserting `the
// objection is false` becomes proven. A disproven proof can also be re-proven,
// and the re-proof may be forced:
//
//   when you is a room:
//       if you is not a light:
//           prove(that = you is a light)
//
// The forcing is fragile only from the outside: a later hypothesis that is not
// a child of the accepting layer can conflict with the forced claim and
// collapse the chain.

// ---- Stress tests ----

// Isolation removes participation, not existence. `isolate` is a structural
// cut, not a verb; the absence of verb edges is the proof, so no
// `assert(you is isolated)` is needed. The claim is about description, so it
// survives isolation.
when i is silent:
    isolate(you)
    assert(that = you has(light))     // still describable
    // with carries(i.glow):
    //     give(you)                  // rejected: you would be a verb target
    // you tell me                    // rejected: you would be a verb subject

// Fusion is a soft link, not a merge. i and you keep their identities and
// their properties become mutual, so heaviness crosses without a carry.
when i is mirror:
    fuse(i, you)
    assert(that = i is heavy)
    assert(that = you is heavy)       // follows from the fusion

// A subpoint that cannot be proven is an error. The error is greedy: inside
// the hypothesis it takes over instead of travelling beside the proved fact.
when i is cold:
    assert(that = i is lamp)
    with carries(i.ice):              // error: i has no ice to carry
        give(you)

// An expected error belongs to the hypothesis and stops there.
when i is cold:
    expect error
    assert(that = i is lamp)
    with carries(i.ice):              // expected: goes no further
        give(you)

// Retraction withdraws a statement; it does not disprove it. Removing the
// promoted light from this layer leaves the subproof that produced it intact.
retract(that = you has(light))

// Optional edges between statements:
//   relate(proof(you has(warmth)), effect(you has(glow)))
//   contradict(hypothesis(you is a room), proof(you is a light))
//
// `relate` only supports. `contradict` is the edge that can disprove a layer.

// If two proven statements conflict in world itself, the conclusion is
// `world is false`. That is the ending the argument reached, not a crash.
```

## What it covers

| Feature | Where |
| --- | --- |
| Claim with subpoints | `prove(that = you is a light)` |
| World, `me`, private `i`, shell `you` | opening assertions |
| Scope closure and promotion | the claim and its four subpoints |
| Nearest unproven ancestor | comment before the closing assertion |
| Carry, entitlement, provenance | every `with carries(...)` |
| Move / copy / share | `give` / `tell` / `show` |
| Effects as instant proofs | every delivered carry |
| Loops, coexistence | subpoint 4 |
| Conflict and discarded subtree | `when you is a room` |
| Self-contradicting scope | `when you is closed` |
| Dependency modes, forced re-proof | comment under the objections |
| Isolation, both sides | `when i is silent` |
| Fusion | `when i is mirror` |
| Errors, greedy and expected | the two `when i is cold` blocks |
| Retraction without disproof | `retract(that = you has(light))` |
| Statement edges | the commented `relate` / `contradict` lines |
| Root disproof | closing comment |
| Static checks | opening comment |

## Deliberately left open

- Block delimiters: indentation, braces, or `end`.
- Whether `that =` stays, and how `assert` / `prove` / `when` differ in shape.
- How a compound claim relates to its subpoints: an entailment rule, a
  definition of `light`, or just the closing assertion.
- How a pending action is named and delivered (`p = carries(...).give(...)`).
- How proof and effect labels are written (`#glow` is illustrative only).
- Operator precedence for `is`, `is not`, `and`, `or`, and property access.
- How a citation declares its dependency mode on the surface.
- Module boundaries, imports, and the standard vocabulary of verbs.
