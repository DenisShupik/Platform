<script lang="ts">
	import { page } from '$app/state'
	import { PUBLIC_APP_NAME } from '$app/env/public'
	import { authClient } from '$lib/client'
	import { appNavigation } from '$lib/client/routes'
	import { cn } from '$lib/utils.js'
	import MessageCircleIcon from '@lucide/svelte/icons/message-circle'
	import * as m from '$lib/paraglide/messages'
	import { resolve } from '$app/paths'
	import type { AdministrationAllowedActionsDto } from '$lib/utils/client'

	const forumsHref = resolve('/')
	const session = authClient.useSession()
	let {
		administrationAllowedActions
	}: { administrationAllowedActions: AdministrationAllowedActionsDto } = $props()

	function isVisible(navItem: (typeof appNavigation.primary)[number]) {
		return (
			(!navItem.requiresAuth || Boolean($session.data)) &&
			(!navItem.requiresAdministrationAccess ||
				administrationAllowedActions.canManageAnyAuthorization ||
				administrationAllowedActions.canManageAnySanctions)
		)
	}
</script>

<div class="hidden items-center gap-6 md:flex">
	<a href={forumsHref} class="flex items-center gap-2" aria-label={PUBLIC_APP_NAME}>
		<MessageCircleIcon class="size-6" />
		<span class="hidden font-bold xl:inline-block">
			{PUBLIC_APP_NAME}
		</span>
	</a>
	{#if $session.data}
		<nav class="flex items-center gap-6 text-sm" aria-label={m.nav_primary()}>
			{#each appNavigation.primary as navItem (navItem.routeId)}
				{#if isVisible(navItem)}
					{@const active = page.route.id === navItem.routeId}
					<a
						href={resolve(navItem.routeId)}
						class={cn(
							'transition-colors hover:text-foreground/80',
							active ? 'text-foreground' : 'text-foreground/60'
						)}
						aria-current={active ? 'page' : undefined}
					>
						{navItem.title}
					</a>
				{/if}
			{/each}
		</nav>
	{/if}
</div>
