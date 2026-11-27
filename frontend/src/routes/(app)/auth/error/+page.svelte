<script lang="ts">
	import { page } from '$app/state'
	import { PUBLIC_APP_NAME } from '$app/env/public'
	import { ErrorState } from '$lib/components/app'
	import * as m from '$lib/paraglide/messages'

	const error = $derived(page.url.searchParams.get('error'))
	const cancelled = $derived(error === 'access_denied')
	const logoutFailed = $derived(error === 'logout_failed')
	const title = $derived(
		logoutFailed
			? m.auth_logout_error_title()
			: cancelled
				? m.auth_cancelled_title()
				: m.auth_error_title()
	)
	const description = $derived(
		logoutFailed
			? m.auth_logout_error_description()
			: cancelled
				? m.auth_cancelled_description()
				: m.auth_error_description()
	)
</script>

<svelte:head>
	<title>{title} — {PUBLIC_APP_NAME}</title>
</svelte:head>

<ErrorState {title} {description} />
