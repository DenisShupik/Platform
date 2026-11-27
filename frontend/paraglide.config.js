/** @satisfies {Parameters<typeof import('@inlang/paraglide-js').compile>[0]} */
const config = {
	project: './project.inlang',
	outdir: './src/lib/paraglide',
	emitTsDeclarations: true,
	strategy: ['cookie', 'preferredLanguage', 'baseLocale'],
	routeStrategies: [{ match: '/api/auth/:path(.*)?', exclude: true }]
}

export default config
