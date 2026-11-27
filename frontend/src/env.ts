import { building } from '$app/env'
import { defineEnvVars } from '@sveltejs/kit/env'
import { optional, string } from 'valibot'

const runtimeString = building ? optional(string()) : string()

export const variables = defineEnvVars({
	AUTH_KEYCLOAK_ISSUER: { schema: runtimeString },
	BETTER_AUTH_SECRET: { schema: runtimeString },
	BETTER_AUTH_URL: { schema: runtimeString },
	PUBLIC_APP_NAME: { public: true, static: true },
	PUBLIC_AVATAR_URL: { public: true, static: true },
	PUBLIC_CSR_API_URL: { public: true, static: true },
	PUBLIC_KEYCLOAK_CLIENT_ID: { public: true, static: true },
	PUBLIC_KEYCLOAK_REALM: { public: true, static: true },
	PUBLIC_KEYCLOAK_URL: { public: true, static: true },
	PUBLIC_SSR_API_URL: { schema: runtimeString }
})
