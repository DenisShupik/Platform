import { getRequestEvent } from '$app/server'
import type { BetterAuthPlugin } from 'better-auth'
import { APIError, createAuthMiddleware } from 'better-auth/api'
import { deleteSessionCookie } from 'better-auth/cookies'

const endedSessionReasons = new Set([
	'Session not active',
	'Client session not active',
	"Session doesn't have required client",
	'User disabled',
	'Token is not active'
])

function isEndedSession(error: unknown): boolean {
	return (
		typeof error === 'object' &&
		error !== null &&
		'status' in error &&
		error.status === 400 &&
		'error' in error &&
		error.error === 'invalid_grant' &&
		'error_description' in error &&
		typeof error.error_description === 'string' &&
		endedSessionReasons.has(error.error_description)
	)
}

function isTokenEndpoint({ path }: { path?: string }): boolean {
	return path === '/get-access-token' || path === '/refresh-token' || path === '/account-info'
}

export function keycloakSession(): BetterAuthPlugin {
	const wrappedProviders = new WeakSet<object>()

	return {
		id: 'platform-keycloak-session',
		hooks: {
			before: [
				{
					matcher: isTokenEndpoint,
					handler: createAuthMiddleware(async ({ context }) => {
						const provider = context.socialProviders.find(({ id }) => id === 'keycloak')
						if (!provider?.refreshAccessToken || wrappedProviders.has(provider)) return

						const refreshAccessToken = provider.refreshAccessToken.bind(provider)
						provider.refreshAccessToken = async (token, request) => {
							try {
								return await refreshAccessToken(token, request)
							} catch (error) {
								// Keep the provider result before Better Auth wraps the error.
								if (isEndedSession(error)) {
									getRequestEvent().locals.keycloakSessionExpired = true
								}
								throw error
							}
						}
						wrappedProviders.add(provider)
					})
				}
			],
			after: [
				{
					matcher: (ctx) =>
						isTokenEndpoint(ctx) && getRequestEvent().locals.keycloakSessionExpired === true,
					handler: createAuthMiddleware(async (ctx) => {
						deleteSessionCookie(ctx)
						throw APIError.from('UNAUTHORIZED', {
							code: 'KEYCLOAK_SESSION_EXPIRED',
							message: 'The Keycloak session has expired'
						})
					})
				}
			]
		}
	}
}
