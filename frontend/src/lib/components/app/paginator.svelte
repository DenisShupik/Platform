<script lang="ts">
	import { goto } from '$app/navigation'
	import { page } from '$app/state'
	import * as Pagination from '$lib/components/ui/pagination'
	import IconChevronLeft from '~icons/tabler/chevron-left'
	import IconChevronRight from '~icons/tabler/chevron-right'
	import type { ClassValue } from 'svelte/elements'
	import { MediaQuery } from 'svelte/reactivity'
	import type { Count } from '$lib/utils/client'
	import * as m from '$lib/paraglide/messages'
	import { formatNumber } from '$lib/utils/format'

	let {
		class: className,
		currentPage,
		perPage,
		totalCount
	}: { class?: ClassValue; currentPage: number; perPage: number; totalCount: Count } = $props()

	const isDesktop = new MediaQuery('(min-width: 768px)')
	const siblingCount = $derived(isDesktop.current ? 1 : 0)
</script>

<Pagination.Root
	aria-label={m.pagination_label()}
	class={className}
	count={totalCount}
	{perPage}
	page={currentPage}
	{siblingCount}
	onPageChange={async (p) => {
		const url = new URL(page.url.href)
		url.searchParams.set('page', String(p))
		// The URL originates from SvelteKit's page state and therefore already includes the configured base.
		// eslint-disable-next-line svelte/no-navigation-without-resolve
		await goto(url)
	}}
>
	{#snippet children({ pages, currentPage })}
		<Pagination.Content>
			<Pagination.Item>
				<Pagination.PrevButton aria-label={m.pagination_previous_aria()}>
					<IconChevronLeft class="size-4" />
					<span class="hidden sm:block">{m.pagination_previous()}</span>
				</Pagination.PrevButton>
			</Pagination.Item>
			{#each pages as page (page.key)}
				{#if page.type === 'ellipsis'}
					<Pagination.Item>
						<Pagination.Ellipsis />
					</Pagination.Item>
				{:else}
					<Pagination.Item>
						<Pagination.Link {page} isActive={currentPage === page.value}>
							{formatNumber(page.value)}
						</Pagination.Link>
					</Pagination.Item>
				{/if}
			{/each}
			<Pagination.Item>
				<Pagination.NextButton aria-label={m.pagination_next_aria()}>
					<span class="hidden sm:block">{m.pagination_next()}</span>
					<IconChevronRight class="size-4" />
				</Pagination.NextButton>
			</Pagination.Item>
		</Pagination.Content>
	{/snippet}
</Pagination.Root>
