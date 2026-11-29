const repository = 'https://github.com/ClemCa/world.execute-me-';

// GitHub Pages serves the site under the repository name; Vercel serves it at
// the root. DOCS_URL and DOCS_BASE_URL override both for any other host.
const onVercel = Boolean(process.env.VERCEL);
const vercelUrl = process.env.VERCEL_PROJECT_PRODUCTION_URL ?? process.env.VERCEL_URL;

/** @type {import('@docusaurus/types').Config} */
module.exports = {
  title: 'world.execute(me);',
  tagline: 'Model what is known, what follows, and what can change.',
  url: process.env.DOCS_URL ?? (onVercel && vercelUrl ? `https://${vercelUrl}` : 'https://clemca.github.io'),
  baseUrl: process.env.DOCS_BASE_URL ?? (onVercel ? '/' : '/world.execute-me-/'),
  favicon: 'img/world-icon.svg',
  onBrokenLinks: 'throw',
  presets: [
    ['classic', {
      docs: {routeBasePath: '/', sidebarPath: require.resolve('./sidebars.js')},
      blog: false,
      theme: {customCss: require.resolve('./src/css/world.css')},
    }],
  ],
  themeConfig: {
    colorMode: {respectPrefersColorScheme: true},
    navbar: {
      title: 'world.execute(me);',
      logo: {alt: 'world.execute(me);', src: 'img/world-icon.svg'},
      items: [
        {type: 'doc', docId: 'getting-started', label: 'Getting started', position: 'left'},
        {type: 'doc', docId: 'samples', label: 'Samples', position: 'left'},
        {href: repository, label: 'Source', position: 'right'},
      ],
    },
  },
};
