# `world.execute(me);` documentation

With Node.js 20 or newer and npm, run these commands from `website/`:

```sh
npm ci
npm start
```

Open the local URL printed by Docusaurus. `npm run build` writes the static site to `build/`; `npm run serve` previews that build. The configured base path is `/world.execute-me-/`. Pages live in `docs/`; `sidebars.js` sets their reading order.

## Improvement noted while documenting

The supported quick start uses `compiler/run.ps1`, which resolves the executable with Windows COM. A verified macOS/Linux launch recipe would give those readers a first run too. Check a clean checkout with .NET 10 on each platform, including grammar discovery and a run with `--input`, before publishing the commands.
