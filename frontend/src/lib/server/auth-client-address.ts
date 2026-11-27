import type { RequestEvent } from '@sveltejs/kit'

export const authClientAddressHeader = 'x-platform-auth-client-ip'

export function withAuthClientAddress(event: RequestEvent): Request {
	const headers = new Headers(event.request.headers)
	headers.delete(authClientAddressHeader)

	try {
		const address = event.getClientAddress()
		if (address) headers.set(authClientAddressHeader, address)
	} catch {
		// Better Auth falls back to a shared bucket if the adapter cannot resolve the address.
	}

	return new Request(event.request, { headers })
}
