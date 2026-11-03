# Draft syntax

Status: **draft**, parsed by `grammar.ct`. The grammar keeps the block
structure flat and captures each line's indentation, because ClemToken has no
INDENT/DEDENT tokens; the AST builder nests by column.

The program argues one claim and then attacks it. Each feature appears where the
argument needs it, rather than as a tour. It is meant to exercise the semantics
in `draft.md`, not to be an executable test.

## The argument

```
you is light
  1. you has(light)            moved in from i
  2. you has(warmth)           copied from i
  3. you has(shape = round)    shared with i
  4. you has(glow)             re-derived three times
```

The subpoints are proven first. The claim is stated last, and closing the scope
offers the whole argument one layer up. Every objection and stress test after
that is judged against this one claim.

`you is sun` is deliberately not the claim. A sun would need an orbit, and
these subpoints only earn a light; claiming the sun would assert more than the
subpoints prove. The objection below goes the other way and denies even the
light.

```ts
// Before execution, the compiler rejects unbound names, missing links, and
// hard contradictions that are clearly unintentional.

// The world: me is a reference, i is my private copy, you is shell, which has
// to be asserted into before it can be anything.

// semicolon is optional, it allows for multiple statements on one line.

// this example code doesn't exactly prove anything as the starting conditions are not enough to prove any claim really

me is person;
i is lamp;
you is shell;

claim(you is light):
    // 1. Light. `give` moves: the light leaves i and becomes an effect on you.
    claim(you has light):
        assert(i has light);
        i can give light;
        i give you;

    // 2. Warmth. `grant` copies: i keeps warmth and you also has it.
    claim(you has warmth):
        assert(i has warmth);
        i can grant warmth;
        i grant you;

    // 3. Roundness. `share` shares one property seen from both sides.
    claim(you has(shape = round)):
        assert(i has(shape = round));
        i can share shape;
        i share you;

    // 4. Glow. A loop re-derives its body each pass. Three identical proofs
    // coexist: repetition alone neither accumulates nor conflicts.
    claim(you has glow):
        permanent counter is 3;
        until counter is 0:
            counter is counter - 1;
            when i is lamp:
                assert(i has glow);
                i can grant glow;
                i grant you;

    // Each subpoint settled into this scope because a proof promotes to its
    // nearest enclosing hypothesis. Gates are not hypotheses, so they are
    // skipped on the way up.
    //
    // The subpoints are proven. This line states what they amount to, and the
    // scope closing is what settles the claim.
    assert(you is light);

// ---- Objections ----

// First objection: you is only a room, and not a light at all. A hypothesis may
// assert against the claim. The conflict is judged at the layer that would
// hold both, so the hypothesis is disproven and its subtree is discarded.
// Discarded is not disproven: the assertion becomes neither valid nor invalid,
// and remains as history.
if you is room:
    assert(you is not light)

// Second objection, falling from inside: a direct `x` / `not x` pair in one
// scope is a conflict at that scope's own layer. Same outcome, one layer lower.
if you is closed:
    assert(you is bright)
    assert(you is not bright)

// Disproof climbs only through provability-dependence. An ancestor that needed
// the objection's existence or execution survives; one asserting `the
// objection is false` becomes proven. A disproven proof can also be re-proven,
// and the re-proof may be forced:
//
//   if you is room:
//       when you is not light:
//           prove(that = you is light)
//
// The forcing is fragile only from the outside: a later hypothesis that is not
// a child of the accepting layer can conflict with the forced claim and
// collapse the chain.

// ---- Stress tests ----

// Isolation removes participation, not existence. `isolate` is a structural
// cut, not a verb; the absence of verb edges is the proof, so no
// `assert(you is isolated)` is needed. The claim is about description, so it
// survives isolation.
if i is silent:
    isolate(you)
    assert(you has light)     // still describable
    // with carries(i.glow):
    //     give(you)                  // rejected: you would be a verb target
    // you grant me                    // rejected: you would be a verb subject

// Fusion is a soft link, not a merge. i and you keep their identities and
// their properties become mutual, so heaviness crosses without a carry.
if i is mirror:
    fuse(i, you)
    assert(i is heavy)
    assert(you is heavy)       // follows from the fusion

// A subpoint that cannot be proven is an error. The error is greedy: inside
// the hypothesis it takes over instead of travelling beside the proved fact.
if i is cold:
    assert(i is lamp)
    i can give ice;
    i give you;

// An expected error belongs to the hypothesis and stops there.
if i is cold:
    expect error
    assert(i is lamp)
    i can give ice; // I don't have ice anymore
    i give you;

// Retraction withdraws a statement; it does not disprove it. Removing the
// promoted light from this layer leaves the subproof that produced it intact.
retract(you has light)

// Optional edges between statements:
relate(you has warmth, you has glow);
contradict(you is room, you is light);

// Functions and execution

hypothesis(example):
    prove();

example();

```

## What it covers

| Feature | Where |
| --- | --- |
| Claim with subpoints | `claim(you is light)` |
| World, `me`, private `i`, shell `you` | opening assertions |
| Scope closure and promotion | the claim and its four subpoints |
| Promotion to nearest hypothesis | comment before the closing assertion |
| Carry, entitlement, provenance | every `with carries(...)` |
| Move / copy / share | `give` / `grant` / `share` |
| Effects as instant proofs | every delivered carry |
| Loops, coexistence | subpoint 4 |
| Conflict and discarded subtree | `if you is room` |
| Self-contradicting scope | `if you is closed` |
| Dependency modes, forced re-proof | comment under the objections |
| Isolation, both sides | `if i is silent` |
| Fusion | `if i is mirror` |
| Errors, greedy and expected | the two `if i is cold` blocks |
| Retraction without disproof | `retract(you has light)` |
| Statement edges | the commented `relate` / `contradict` lines |
| Root disproof | closing comment |
| Static checks | opening comment |

## Settled by `grammar.ct`

- Blocks: a trailing `:` plus indentation. `grammar.ct` records each line's
  leading whitespace; the AST builder nests by column.
- Block heads: `if` opens a hypothesis and assumes its condition; `when` is a
  gate that runs only if its condition is already proven; `until` loops while
  its condition holds.
- Statements: `;` separates statements on a line and a trailing `;` is
  optional. Every file ends with a line break.
- Comments: `//` to the end of the line, including after a statement.
- Calls: `name(arg, ...)`, with named arguments `name = value` (so
  `prove(that = ...)` parses).
- Claims: `is` / `is not`, `has` / `has(prop = value)`, `can <verb> <object>`,
  `<verb> <object>`, `and` / `or` (flat, left to right), and a leading `not`.
  `+` / `-` bind inside a value.
- Verbs: `give`, `grant`, `share`. Declarations: `permanent`. Directives:
  `expect error`, `with carries(...)`.

## Still open

- How a compound claim relates to its subpoints: an entailment rule, a
  definition of `light`, or just the closing assertion.
- How a pending action is named and delivered (`p = carries(...).give(...)`).
- How proof and effect labels are written (`#glow` is illustrative only).
- How a citation declares its dependency mode on the surface.
- Module boundaries, imports, and the standard vocabulary of verbs.
