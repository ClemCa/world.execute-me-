---
slug: /
title: 'world.execute(me);'
---

`world.execute(me);` is a general-purpose language for describing facts, deriving evidence, and trying changes. You can ask whether a voting rule treats voters and candidates equally, which vertices in a graph can reach each other, or whether a thought implies the existence of a thinker.

```text
given i is circle
rule circumference_of(x):
    x is circle => x has circumference

assert(i has circumference)
```

The rule applies to any circle. Remove `given i is circle` and the claim fails: the rule alone doesn't prove that `i` is a circle.

## Inspiration

Mili's song *world.execute(me);* inspired the language. I wanted to design a language that could run code mapping to its lyrics while being able to prove anything. That meant a language that could handle even the most abstract logic and still have rules precise enough to run logic anchored in reality.

[Run your first program](./getting-started.md) or [browse the samples](./samples.md).
