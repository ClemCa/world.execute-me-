# Change Log

## [0.5.0]

- Added syntax highlighting, hover help, and a snippet for `assert`. The
  recovery snippet now uses `assert(raised(...))`.
- Added the `claim-prediction` snippet for checking an action's outcome in a
  `suppose` block. Updated `claim` help to explain how a rehearsal can pass
  a conditional proof back to its parent timeline.
- Added completion for `unknown` in scalar slot and input conditions, and
  hover help for checking whether a value is known.

## [0.4.2]

- Updated the description to remove the WIP.
- Updated README to add a short introduction to the language and its purpose.

## [0.4.1]

- Added missing changelog entry for 0.4.0.

## [0.4.0]

- Added syntax support for lists, sets, ranges, named records, enumeration,
  collection membership, and collection brackets.
- Highlight `for`, `in`, `all`, `any`, `length`, `record`, and range operators.
- Added bracket matching and indentation support for collection and record
  literals.

## [0.3.1]

- Added an extension icon.

## [0.3.0]

- Highlight numeric cells, arithmetic operators and comparisons, and offer help for `int`, `float`, and `set`.
- Highlight approximate equality (`~=`) and explicit tolerance (`+-`).
- Complete `unknown` in slot initializers and first assignments.

- Navigate, inspect, highlight and find references to declarations within the active program.
- Complete names, finite cell values and calls; show action and relation signatures as you type.
- Rename action, relation, rule and theorem declarations and their references.
- Recognize world definitions and relational proofs in highlighting, snippets, indentation, outline and folding.
- Highlight `raise`, `raised`, and `recover`; indent, fold and navigate recovery
  clauses, and insert a guarded exception or terminal recovery with snippets.

## [0.2.0]

- Updated highlighting, snippets, indentation, and outline for rules, actions,
  inputs, slots, explicit transfers, and rehearsals.
- Run can supply observations and display live state and rehearsals.

## [0.1.1] - 2026-11-05

- Added `/* ... */` block comments to the grammar and language configuration.

## [0.1.0] - 2026-11-05

- First release.
- TextMate highlighting for comments, block keywords, predicates, verbs, built-in
  calls, numbers, and punctuation.
- Snippets for claims, blocks, declarations, verbs, edges, and functions.
- Outline and folding driven by the language's indentation-scoped blocks.
- `Check File` and `Run File` commands around `wec`, with diagnostics parsed
  from the compiler's `path:line:column:` output.
