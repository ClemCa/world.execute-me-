# `world.execute(me);` documentation

With Node.js 20 or newer and npm, run these commands from `website/`:

```sh
npm ci
npm start
```

Open the local URL printed by Docusaurus. `npm run build` writes the static site to `build/`; `npm run serve` previews that build. The base path is `/world.execute-me-/` on GitHub Pages and `/` on Vercel; `DOCS_URL` and `DOCS_BASE_URL` override the site URL and base path for any other host. Pages live in `docs/`; `sidebars.js` sets their reading order.

## Deploy

`vercel.json` in this folder sets the install command, build command, and output directory. In Vercel, set the project's Root Directory to `website` and leave the framework preset as Other: the build runs `npm ci`, then `npm run build`, and serves `build/`. When `VERCEL` is set, the site uses `/` as its base path and the deployment URL as its canonical URL.