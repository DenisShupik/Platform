import { sequence, type Handle } from '@sveltejs/kit/hooks'
import { cookieMaxAge, cookieName, getTextDirection } from '$lib/paraglide/runtime'
import { paraglideMiddleware } from '$lib/paraglide/server'
import { parseUserId } from '$lib/utils/value-object'
import { getSessionCookie } from 'better-auth/cookies'
import { svelteKitHandler } from 'better-auth/svelte-kit'
import { building } from '$app/env'
import '@valibot/i18n/ru'
import { authErrorBridgePath, buildAuthErrorUrl } from '$lib/server/auth-error'
import { getAuth } from '$lib/server/auth'
import { withAuthClientAddress } from '$lib/server/auth-client-address'
import { isSupportedLocale } from '$lib/i18n'
import { addLocaleCookieToRequest, getAccessTokenLocale } from '$lib/server/identity-locale'

function isBetterAuthPath(pathname: string): boolean {
	return pathname === '/api/auth' || pathname.startsWith('/api/auth/')
}

const originalHandle: Handle = async ({ event, resolve }) => {
	if (event.url.pathname === authErrorBridgePath) {
		const target = buildAuthErrorUrl(event.url)
		return new Response(null, { status: 303, headers: { location: target.toString() } })
	}

	if (isBetterAuthPath(event.url.pathname)) {
		if (
			event.url.pathname === '/api/auth/get-session' &&
			getSessionCookie(event.request) === null
		) {
			return Response.json(null)
		}

		try {
			const auth = await getAuth()
			const request = withAuthClientAddress(event)
			const response = await svelteKitHandler({
				event: { ...event, request },
				resolve,
				auth,
				building
			})
			if (!event.locals.keycloakSessionExpired) return response

			// Better Auth keeps the endpoint's original status when an after hook replaces an error.
			return new Response(response.body, { status: 401, headers: response.headers })
		} catch {
			return Response.json(
				{
					code: 'IDENTITY_PROVIDER_UNAVAILABLE',
					message: 'Identity provider is temporarily unavailable'
				},
				{ status: 503 }
			)
		}
	}

	if (getSessionCookie(event.request) === null) return resolve(event)

	let request = event.request
	try {
		const auth = await getAuth()
		const session = await auth.api.getSession({ headers: event.request.headers })

		const accessToken = session
			? await auth.api.getAccessToken({
					body: { useAccountCookie: true },
					headers: event.request.headers
				})
			: undefined

		if (session && accessToken) {
			const userId = parseUserId(session.user.userId)
			if (userId !== undefined) event.locals.userId = userId
			event.locals.accessToken = accessToken.accessToken

			const explicitLocale = event.cookies.get(cookieName)
			const tokenLocale = getAccessTokenLocale(accessToken.accessToken)
			if (
				event.request.method === 'GET' &&
				!isSupportedLocale(explicitLocale) &&
				tokenLocale !== undefined
			) {
				event.cookies.set(cookieName, tokenLocale, {
					path: '/',
					maxAge: cookieMaxAge,
					httpOnly: false,
					sameSite: 'lax',
					secure: event.url.protocol === 'https:'
				})
				request = addLocaleCookieToRequest(request, tokenLocale)
			}
		}
	} catch {
		// Keep public routes available while the identity provider is unavailable.
	}

	return resolve({ ...event, request })
}

const handleParaglide: Handle = ({ event, resolve }) => {
	if (isBetterAuthPath(event.url.pathname)) return resolve(event)

	return paraglideMiddleware(event.request, async ({ request, locale }) => {
		const response = await resolve(
			{ ...event, request },
			{
				transformPageChunk: ({ html }) =>
					html
						.replace('%paraglide.lang%', locale)
						.replace('%paraglide.dir%', getTextDirection(locale))
			}
		)
		const headers = new Headers(response.headers)
		headers.set('Content-Language', locale)
		const vary = new Set(
			headers
				.get('Vary')
				?.split(',')
				.map((value) => value.trim())
				.filter(Boolean) ?? []
		)
		vary.add('Cookie')
		vary.add('Accept-Language')
		headers.set('Vary', [...vary].join(', '))
		return new Response(response.body, {
			status: response.status,
			statusText: response.statusText,
			headers
		})
	})
}

export const handle = sequence(originalHandle, handleParaglide)
