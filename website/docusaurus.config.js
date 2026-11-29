const repository = 'https://github.com/ClemCa/world.execute-me-';

/** @type {import('@docusaurus/types').Config} */
module.exports = {
  title: 'world.execute(me);',
  tagline: 'Model what is known, what follows, and what can change.',
  url: 'https://clemca.github.io',
  baseUrl: '/world.execute-me-/',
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
      items: [
        {type: 'doc', docId: 'getting-started', label: 'Getting started', position: 'left'},
        {type: 'doc', docId: 'samples', label: 'Samples', position: 'left'},
        {href: repository, label: 'Source', position: 'right'},
      ],
    },
  },
};
