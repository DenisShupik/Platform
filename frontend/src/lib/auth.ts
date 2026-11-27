import { getRequestEvent } from '$app/server'
import { AUTH_KEYCLOAK_ISSUER, BETTER_AUTH_SECRET, BETTER_AUTH_URL } from '$app/env/private'
import { PUBLIC_AVATAR_URL, PUBLIC_KEYCLOAK_CLIENT_ID } from '$app/env/public'
import { betterAuth } from 'better-auth'
import { genericOAuth, keycloak, type GenericOAuthUserInfo } from 'better-auth/plugins'
import { sveltekitCookies } from 'better-auth/svelte-kit'
import { parseUserId } from '$lib/utils/value-object'
import { authErrorBridgePath } from '$lib/auth-locale'
import { authClientAddressHeader } from '$lib/server/auth-client-address'
import { keycloakSession } from '$lib/server/keycloak-session'

export function createAuth() {
	if (!AUTH_KEYCLOAK_ISSUER || !BETTER_AUTH_URL || !BETTER_AUTH_SECRET) {
		throw new Error('AUTH_KEYCLOAK_ISSUER, BETTER_AUTH_URL and BETTER_AUTH_SECRET are required')
	}

	const kc = {
		...keycloak({
			clientId: PUBLIC_KEYCLOAK_CLIENT_ID,
			issuer: AUTH_KEYCLOAK_ISSUER.replace(/\/$/, ''),
			scopes: ['openid', 'profile', 'email'],
			clientSecret: '',
			pkce: true
		}),
		requireIdTokenVerification: true,
		mapProfileToUser(profile: GenericOAuthUserInfo) {
			const userId = parseUserId(profile.id)
			if (userId === undefined) throw new Error('Keycloak returned an invalid user ID')

			const name =
				typeof profile.preferred_username === 'string'
					? profile.preferred_username
					: typeof profile.name === 'string'
						? profile.name
						: userId

			return {
				name,
				email: profile.email,
				emailVerified: profile.emailVerified,
				image: profile.image,
				userId,
				avatarUrl: `${PUBLIC_AVATAR_URL}/${userId}`
			}
		}
	}

	return betterAuth({
		secret: BETTER_AUTH_SECRET,
		baseURL: BETTER_AUTH_URL,
		advanced: {
			ipAddress: { ipAddressHeaders: [authClientAddressHeader] }
		},
		onAPIError: {
			errorURL: new URL(authErrorBridgePath, BETTER_AUTH_URL).toString()
		},
		disabledPaths: ['/update-user'],
		account: {
			storeAccountCookie: true
		},
		user: {
			additionalFields: {
				userId: {
					type: 'string',
					returned: true,
					required: true
				},
				avatarUrl: {
					type: 'string',
					returned: true,
					required: false
				}
			}
		},
		plugins: [
			genericOAuth({
				config: [kc]
			}),
			keycloakSession(),
			sveltekitCookies(getRequestEvent)
		]
	})
}

export type Auth = ReturnType<typeof createAuth>
