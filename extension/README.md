# world.execute(me); for VS Code

Language support for the `world.execute(me);` language described in
[`../syntax.md`](../syntax.md) and executed by [`../compiler`](../compiler).

The language has a fixed grammar, so highlighting is declarative: a TextMate
grammar owns the colours and a small runtime adds the parts a grammar cannot
express — the outline, folding, and commands that call `wec`.

## Features

| Feature | Details |
| --- | --- |
| Highlighting | Line comments, declarations, block keywords, predicates, transfers, calls, numbers, and punctuation. |
| Snippets | `given`, `slot`, `input`, `rule`, `action`, `claim`, `when`, `suppose`, `repeat`, `switch`, and the three transfers. |
| Outline | Rules, actions, gates, rehearsals, repetitions, slots, and inputs. |
| Folding | Every indented block. |
| Check | Saves the file and runs `wec check`; `path:line:column:` lines become editor diagnostics. |
| Run | Saves the file and runs `wec run`. The output channel can show the verdict, the live world, or the live world and its rehearsals. |

## Colours

`is` and `has` share the `keyword.operator.predicate.world` scope and default
to teal (`#4EC9B0`). They are the connective tissue of a fact, so they
sit apart from the control keywords and the three verbs. Override the scope with
`editor.tokenColorCustomizations` if you want a different predicate colour.

## Build

```bash
cd extension
npm install
npm run compile        # type-check, then bundle to dist/
npx @vscode/vsce package --no-dependencies   # optional .vsix
```

The npm scripts call TypeScript through `node` rather than relying on
`node_modules/.bin` on `PATH`: this repository's folder name ends with `;`, and
a `;` in the path splits `PATH` on Windows.

Open `extension/` as the workspace and press **F5** to launch the extension
host. `sample.world` at the repository root is the canonical program to try.

## Compiler discovery

`world.check` and `world.run` look for `wec.exe` in the usual build locations
under each workspace folder:

```text
compiler/bin/Release/net10.0/wec.exe
compiler/bin/Debug/net10.0/wec.exe
../compiler/bin/Release/net10.0/wec.exe
../compiler/bin/Debug/net10.0/wec.exe
```

Set `world.compilerPath` to point at a specific binary. The extension resolves
the 8.3 short path on Windows before launching, because CoreCLR rejects an
application path containing `;` and this repository's folder name ends with one.
## Observations and rehearsals

Run leaves unspecified observations unknown. To try `sample.world` with a
present listener and see its rehearsals, add this to your VS Code settings:

```json
{
  "world.runInputs": { "you.presence": "present" },
  "world.runOutput": "detailed-full"
}
```

Change `present` to `gone` to compare the two runs. The `detailed` format
shows only the live world, and `verdict` is the default.

## Layout

| Path | Purpose |
| --- | --- |
| `package.json` | Manifest: language, grammar, snippets, commands, settings. |
| `language-configuration.json` | Comments, brackets, indentation, off-side folding. |
| `syntaxes/world.tmLanguage.json` | TextMate grammar for `source.world`. |
| `snippets/world.json` | Snippet definitions. |
| `src/extension.ts` | Activation; registers the two feature modules. |
| `src/outline.ts` | Document symbols and folding ranges. |
| `src/compiler.ts` | `check` / `run` commands and diagnostics. |
| `esbuild.js` | Bundles `src/extension.ts` to `dist/extension.js`. |
